using Microsoft.EntityFrameworkCore;
using PisPortal.Data;
using PisPortal.Models;
using PisPortal.Repositories;

namespace PisPortal.Services;

public class ApplicationService(
    AppDbContext db, IApplicationRepository applications, IOrganizationRepository organizations,
    IDocumentRepository documents, ApplicationValidator validator, DeadlineService deadlines,
    StatusHistoryService history, PortalRules rules)
{
    private IQueryable<Application> Visible(Actor actor)
    {
        if (actor.Employee is not Employee employee)
            return applications.FindByApplicant(actor.User.Id);

        // Проверяем активное назначение и при чтении, и внутри транзакции обработки.
        if (!db.Employees.Any(e => e.Id == employee.Id && e.UserId == actor.User.Id && e.IsActive &&
            e.OrganizationId == employee.OrganizationId && e.Organization.OrgType == employee.Organization.OrgType))
            throw new PortalError("Выбранное место работы недоступно.", 403);
        return applications.FindByOrganization(employee.OrganizationId)
            .Where(a => a.AppType == employee.Organization.OrgType);
    }

    public ApplicationList ListApplications(Actor actor, ApplicationStatus? status)
    {
        var query = Visible(actor);
        if (status.HasValue) query = query.Where(a => a.CurrentStatus == status);
        return new(query.Include(a => a.Applicant).Include(a => a.Organization)
            .OrderByDescending(a => a.Id).AsNoTracking().ToList(), status);
    }

    public Application GetApplication(Actor actor, int id) =>
        applications.FindById(Visible(actor), id) ?? throw new PortalError("Заявление не найдено.", 404);

    public List<string> ListServiceAreas(Actor actor)
    {
        RequireApplicant(actor);
        return organizations.ServiceAreas(ServiceType.Insurance);
    }

    public List<Organization> ListOrganizations(Actor actor, ServiceType type, string? place)
    {
        RequireApplicant(actor);
        if (type == ServiceType.Insurance && string.IsNullOrWhiteSpace(place))
            throw new PortalError("Сначала выберите место пребывания.");
        return organizations.FindAvailable(type, place);
    }

    public IReadOnlyList<StatusHistoryEntry> GetHistory(Actor actor, int id) =>
        StatusHistoryService.ListByApplication(GetApplication(actor, id)).ToList();

    public byte[] ReadDocument(Actor actor, int id, string fileUrl)
    {
        var document = GetApplication(actor, id).Documents.SingleOrDefault(d => d.FileUrl == fileUrl)
            ?? throw new PortalError("Документ не найден.", 404);
        return documents.Read(document);
    }

    private static void RequireApplicant(Actor actor)
    {
        if (actor.IsStaff) throw new PortalError("Требуется профиль заявителя.", 403);
    }

    private static bool CheckOrgTypeMatchesAppType(ServiceType orgType, ServiceType appType) => orgType == appType;

    public void CheckOrganization(Actor actor, ApplicationForm form)
    {
        RequireApplicant(actor);
        var org = organizations.FindById(form.OrgId);
        if (org == null || !CheckOrgTypeMatchesAppType(org.OrgType, form.AppType))
            throw new PortalError("Выберите организацию, которая оказывает эту услугу.", 422);
        if (form.AppType == ServiceType.Insurance && !org.Serves(form.PlaceOfStay))
            throw new PortalError($"{org.Name} не обслуживает город {form.PlaceOfStay}. " +
                "Подайте новое заявление страховщику, который работает в этом городе.", 422);
    }

    private void CheckExistingPolicy(Application application, DateTime now)
    {
        if (application.AppType == ServiceType.Insurance &&
            applications.HasActivePolicy(application.UserId, DateOnly.FromDateTime(now)))
            throw new PortalError("У заявителя уже есть действующий полис, оформленный на портале.");
    }

    public CreationResult CreateApplication(Actor actor, ApplicationForm form)
    {
        try
        {
            return CreateValidated(actor, form);
        }
        catch (PortalError error) when (error.Status == 422)
        {
            return CreationResult.RejectedOrgType(form.OrgId, form.AppType, error.Message);
        }
        catch (PortalError error)
        {
            return CreationResult.Rejected(error.Errors, error.Status);
        }
    }

    private CreationResult CreateValidated(Actor actor, ApplicationForm form)
    {
        RequireApplicant(actor);
        var now = PortalClock.Now;
        validator.Validate(form, actor.User, now).RequireValid();
        var application = new Application
        {
            UserId = actor.User.Id, AppType = form.AppType, OrganizationId = form.OrgId,
            CreatedAt = now, SubmissionKey = form.SubmissionKey
        };
        form.CopyTo(application);
        var deadline = MedicalDeadline(application, now);
        using var transaction = db.Database.BeginTransaction();
        CheckOrganization(actor, form);
        if (applications.FindByApplicant(actor.User.Id).Any(a => a.SubmissionKey == form.SubmissionKey))
            throw new PortalError("Эта форма уже отправлена. Проверьте список заявлений.", 409);
        CheckExistingPolicy(application, now);
        applications.Save(application);
        documents.SaveAll(application, form.Documents, null, now);
        history.Record(application, actor, deadline?.Summary ?? "Заявление передано страховщику.", now);
        applications.Save(application);
        transaction.Commit();
        return CreationResult.Created(application.Id, deadline);
    }

    private DeadlineInfo? MedicalDeadline(Application application, DateTime now) =>
        application.AppType == ServiceType.Medical
            ? deadlines.ForApplication(application, DateOnly.FromDateTime(now)) : null;

    public void SubmitCorrection(Actor actor, int id, int requestId, ApplicationForm form)
    {
        RequireApplicant(actor);
        using var transaction = db.Database.BeginTransaction();
        var application = GetApplication(actor, id);
        if (!application.BelongsTo(actor.User.Id))
            throw new PortalError("Заявление недоступно.", 403);
        var request = application.Requests.SingleOrDefault(r => r.Id == requestId && !r.IsResolved);
        if (request == null || application.CurrentStatus != ApplicationStatus.NeedsCorrection)
            throw new PortalError("Запрос закрыт или относится к другой заявке.", 409);
        var now = PortalClock.Now;
        validator.Validate(form, actor.User, now, request).RequireValid();
        validator.ValidateCorrection(application, form).RequireValid();
        CheckOrganization(actor, form);
        CheckExistingPolicy(application, now);
        form.CopyTo(application);
        application.ApplyCorrection(request);
        documents.SaveAll(application, form.Documents, request.Id, now);
        var deadline = MedicalDeadline(application, now);
        history.Record(application, actor, $"Исправления отправлены. {deadline?.Summary}", now);
        applications.Save(application);
        transaction.Commit();
    }

    // SQLite начинает пишущую транзакцию до чтения состояния. Номер последнего события
    // также защищает от отправки старой формы после очередного цикла доработки.
    private void Process(Actor actor, int id, int eventId, Func<Application, Employee, DateTime, string> transition)
    {
        var employee = actor.Employee ?? throw new PortalError("Требуется профиль сотрудника.", 403);
        using var transaction = db.Database.BeginTransaction();
        var application = GetApplication(actor, id);
        if (!employee.CanHandle(application))
            throw new PortalError("Заявление недоступно.", 403);
        if (application.CurrentStatus != ApplicationStatus.Submitted ||
            StatusHistoryService.ListByApplication(application).First().Id != eventId)
            throw new PortalError("Состояние заявления изменилось. Обновите страницу.", 409);
        var now = PortalClock.Now;
        var comment = transition(application, employee, now);
        history.Record(application, actor, comment, now);
        applications.Save(application);
        transaction.Commit();
    }

    public void RequestCorrection(Actor actor, int id, int eventId, string? reason,
        string? requiredDocType = null) =>
        Process(actor, id, eventId, (application, employee, now) =>
        {
            if (string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
                throw new PortalError("Укажите причину доработки длиной до 1000 символов.");
            if (requiredDocType != null && !rules.DocumentTypes.Contains(requiredDocType))
                throw new PortalError("Неизвестный вид документа.");
            application.RequestCorrection(new RequestForDocs
            {
                ApplicationId = id, EmployeeId = employee.Id, CreatedAt = now,
                Reason = reason.Trim(), RequiredDocType = requiredDocType
            });
            return requiredDocType == null ? reason.Trim() : $"{reason.Trim()} Требуется документ «{requiredDocType}».";
        });

    public void PublishMedicalResult(Actor actor, int id, int eventId, MedicalForm form) =>
        Process(actor, id, eventId, (application, employee, now) =>
        {
            if (application.AppType != ServiceType.Medical) throw new PortalError("Требуется медицинская заявка.", 422);
            if (!form.NoDrugAddiction.HasValue || !form.NoInfectiousDiseasesDangerousToOthers.HasValue ||
                !form.NoHiv.HasValue || form.Comments?.Length > 1000)
                throw new PortalError("Заполните три результата проверок. Комментарий — до 1000 символов.");
            var result = new MedicalResult
            {
                EmployeeId = employee.Id, IssueDate = DateOnly.FromDateTime(now),
                NoDrugAddiction = form.NoDrugAddiction.Value,
                NoInfectiousDiseasesDangerousToOthers = form.NoInfectiousDiseasesDangerousToOthers.Value,
                NoHiv = form.NoHiv.Value, Comments = form.Comments?.Trim()
            };
            application.PublishMedicalResult(result);
            var deadline = deadlines.ForApplication(application, DateOnly.FromDateTime(application.CreatedAt));
            return deadlines.IsMedicalResultLate(result.IssueDate, deadline)
                ? "Заключение выдано после контрольного срока." : "Медицинское заключение выдано.";
        });

    public void IssuePolicy(Actor actor, int id, int eventId, PolicyForm form) =>
        Process(actor, id, eventId, (application, employee, now) =>
        {
            if (application.AppType != ServiceType.Insurance) throw new PortalError("Требуется страховая заявка.", 422);
            CheckExistingPolicy(application, now);
            if (string.IsNullOrWhiteSpace(form.PolicyNumber) || form.PolicyNumber.Length > 50 ||
                form.PolicyType is not PolicyType type || !Enum.IsDefined(type) ||
                form.ValidFrom is not DateOnly from || form.ValidTo is not DateOnly to || from > to)
                throw new PortalError("Проверьте номер, тип и период действия полиса.");
            var policy = new InsurancePolicy
            {
                EmployeeId = employee.Id, PolicyNumber = form.PolicyNumber.Trim().ToUpperInvariant(),
                PolicyType = type, IssuedAt = now, ValidFrom = from, ValidTo = to
            };
            var start = application.PlannedWorkStartAt!.Value;
            if (!deadlines.IsPolicyIssuedBeforeWork(policy.IssuedAt, start))
                throw new PortalError("Начало работы уже наступило. Уточните данные у заявителя.");
            if (!policy.CoversOn(DateOnly.FromDateTime(start)))
                throw new PortalError("Полис должен действовать в день начала работы.");
            if (applications.PolicyNumberExists(policy.PolicyNumber))
                throw new PortalError("Такой номер полиса уже зарегистрирован.");
            application.IssuePolicy(policy);
            return $"Оформлен полис № {policy.PolicyNumber}.";
        });
}
