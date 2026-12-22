using Microsoft.EntityFrameworkCore;
using PisPortal.Data;
using PisPortal.Models;
using PisPortal.Repositories;

namespace PisPortal.Services;

public class ApplicationService(
    AppDbContext db, IApplicationRepository applications, IOrganizationRepository organizations,
    IDocumentRepository documents, ApplicationValidator validator, DeadlineService deadlines,
    StatusHistoryService history)
{
    private IQueryable<Application> Visible(Actor actor) => actor.Employee is Employee employee
        ? applications.FindByOrganization(employee.OrganizationId).Where(a => a.AppType == employee.Organization.OrgType)
        : applications.FindByApplicant(actor.User.Id);

    public ApplicationList ListApplications(Actor actor, ApplicationStatus? status)
    {
        var query = Visible(actor);
        if (status.HasValue) query = query.Where(a => a.CurrentStatus == status);
        return new(query.Include(a => a.Applicant).Include(a => a.Organization)
            .OrderByDescending(a => a.Id).AsNoTracking().ToList(), status);
    }

    public Application GetApplication(Actor actor, int id) =>
        applications.FindById(Visible(actor), id) ?? throw new PortalError("Заявление не найдено.", 404);

    public ApplicationView Form(Actor actor, ServiceType type, int? id = null)
    {
        RequireApplicant(actor);
        if (!Enum.IsDefined(type)) throw new PortalError("Услуга не найдена.", 404);
        var original = id.HasValue ? GetApplication(actor, id.Value) : null;
        if (original != null && original.CurrentStatus != ApplicationStatus.NeedsCorrection)
            throw new PortalError("Для этого заявления нет запроса на доработку.", 409);
        var form = original == null
            ? new ApplicationForm { AppType = type, SubmissionKey = Guid.NewGuid() }
            : ApplicationForm.From(original);
        return new(form, organizations.FindAvailable(form.AppType), original);
    }

    private static void RequireApplicant(Actor actor)
    {
        if (actor.IsStaff) throw new PortalError("Требуется профиль заявителя.", 403);
    }

    private static bool CheckOrgTypeMatchesAppType(ServiceType orgType, ServiceType appType) => orgType == appType;

    private void CheckOrganization(ApplicationForm form)
    {
        var org = organizations.FindById(form.OrgId);
        if (org == null || !CheckOrgTypeMatchesAppType(org.OrgType, form.AppType))
            throw new PortalError("Выберите организацию, которая оказывает эту услугу.", 422);
        if (form.AppType == ServiceType.Insurance && !org.Serves(form.PlaceOfStay))
            throw new PortalError("Выбранный страховщик не обслуживает этот город.", 422);
    }

    private void ValidateForm(ApplicationForm form, User user, DateTime now)
    {
        var errors = validator.Validate(form, user, now);
        if (errors.Count > 0) throw new PortalError(errors);
    }

    private void CheckExistingPolicy(Application application, DateTime now)
    {
        if (application.AppType == ServiceType.Insurance &&
            applications.HasActivePolicy(application.UserId, DateOnly.FromDateTime(now)))
            throw new PortalError("У заявителя уже есть действующий полис, оформленный на портале.");
    }

    public CreationResult CreateApplication(Actor actor, ApplicationForm form)
    {
        RequireApplicant(actor);
        var now = PortalClock.Now;
        ValidateForm(form, actor.User, now);
        var application = new Application
        {
            UserId = actor.User.Id, AppType = form.AppType, OrganizationId = form.OrgId,
            CreatedAt = now, SubmissionKey = form.SubmissionKey
        };
        form.CopyTo(application);
        var deadline = MedicalDeadline(application, now);
        using var transaction = db.Database.BeginTransaction();
        CheckOrganization(form);
        if (applications.FindByApplicant(actor.User.Id).Any(a => a.SubmissionKey == form.SubmissionKey))
            throw new PortalError("Эта форма уже отправлена. Проверьте список заявлений.", 409);
        CheckExistingPolicy(application, now);
        applications.Save(application);
        documents.SaveAll(application, form.Documents, null, now);
        history.Record(application, actor, deadline?.Summary ?? "Заявление передано страховщику.", now);
        applications.Save(application);
        transaction.Commit();
        return new(application.Id, deadline);
    }

    private DeadlineInfo? MedicalDeadline(Application application, DateTime now) =>
        application.AppType == ServiceType.Medical
            ? deadlines.ForApplication(application, DateOnly.FromDateTime(now)) : null;

    public void SubmitCorrection(Actor actor, int id, int requestId, ApplicationForm form)
    {
        RequireApplicant(actor);
        using var transaction = db.Database.BeginTransaction();
        var application = GetApplication(actor, id);
        var request = application.Requests.SingleOrDefault(r => r.Id == requestId && !r.IsResolved);
        if (request == null || application.CurrentStatus != ApplicationStatus.NeedsCorrection)
            throw new PortalError("Запрос закрыт или относится к другой заявке.", 409);
        var now = PortalClock.Now;
        ValidateForm(form, actor.User, now);
        validator.ValidateCorrection(application, form);
        CheckOrganization(form);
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

    public void RequestCorrection(Actor actor, int id, int eventId, string? reason) =>
        Process(actor, id, eventId, (application, employee, now) =>
        {
            if (string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
                throw new PortalError("Укажите причину доработки длиной до 1000 символов.");
            application.RequestCorrection(new RequestForDocs
            {
                ApplicationId = id, EmployeeId = employee.Id, CreatedAt = now, Reason = reason.Trim()
            });
            return reason.Trim();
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
