using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.Sqlite;
using PisPortal.Controllers;
using PisPortal.Views;
using Microsoft.EntityFrameworkCore;
using PisPortal.Data;
using PisPortal.Models;
using PisPortal.Repositories;
using PisPortal.Services;
using Xunit;

namespace PisPortal.Tests;

// Каждая проверка начинает с пустой SQLite и тех же миграций, что и приложение.
public sealed class PortalTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=True");
    private readonly AppDbContext db;
    private readonly AuthService auth;
    private readonly ApplicationService service;
    private readonly Actor applicant;
    private readonly Actor doctor;
    private readonly Actor insurer;

    public PortalTests()
    {
        connection.Open();
        db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        db.Database.Migrate();
        var rules = PortalRules.Current;
        db.ChangeTracker.Clear();
        auth = new AuthService(new UserRepository(db));
        service = new ApplicationService(db, new ApplicationRepository(db), new OrganizationRepository(db),
            new DocumentRepository(db), new ApplicationValidator(rules), new DeadlineService(rules),
            new StatusHistoryService(), rules);
        applicant = new Actor(auth.Register("+79990011001", "123456", "Алексей Ким", "Казахстан"), null);
        doctor = Login("+79000000001");
        insurer = Login("+79000000002");
    }

    private Actor Login(string phone)
    {
        var user = auth.Login(phone, "123456");
        return auth.Current(user.Id);
    }

    private ApplicationForm Medical() => new()
    {
        AppType = ServiceType.Medical, OrgId = doctor.Employee!.OrganizationId,
        SubmissionKey = Guid.NewGuid(), EntryPurpose = EntryPurpose.Work,
        EntryDate = PortalClock.Today.AddDays(-40), StayDurationDays = 120
    };

    private ApplicationForm Insurance() => new()
    {
        AppType = ServiceType.Insurance, OrgId = insurer.Employee!.OrganizationId,
        SubmissionKey = Guid.NewGuid(), PlaceOfStay = "Екатеринбург",
        HasExistingPolicy = false, PlannedWorkStartAt = PortalClock.Now.AddDays(2)
    };

    private static Attachment Attachment(string name = "scan.pdf") =>
        new("Паспорт", name, "%PDF-1.7\n%%EOF"u8.ToArray());

    private Application Load(int id)
    {
        db.ChangeTracker.Clear();
        return service.GetApplication(applicant, id);
    }

    private static void ExpectError(int status, Action action) =>
        Assert.Equal(status, Assert.Throws<PortalError>(action).Status);

    [Fact]
    public void LoginChecksCodeAndUsesOneAccountForDifferentPhoneFormats()
    {
        ExpectError(400, () => auth.Login(applicant.User.Phone, "654321"));
        ExpectError(400, () => auth.Register("8 (999) 001-10-01", "123456", "Тест", "Армения"));
        var current = Login("7 999 001 10 01");
        Assert.False(current.IsStaff);
        Assert.Equal(applicant.User.Id, current.User.Id);
    }

    [Fact]
    public void ApplicantAndStaffCanOnlySeeTheirOwnCases()
    {
        var id = service.CreateApplication(applicant, Medical()).AppId;
        var other = new Actor(auth.Register("+79990011002", "123456", "Инна Ким", "Казахстан"), null);
        var otherDoctor = Login("+79000000003");
        foreach (var actor in new[] { other, otherDoctor, insurer })
        {
            Assert.Empty(service.ListApplications(actor, null).Items);
            ExpectError(404, () => service.GetApplication(actor, id));
        }
        Assert.Single(service.ListApplications(doctor, ApplicationStatus.Submitted).Items);
        var eventId = Load(id).History.Single().Id;
        ExpectError(404, () => service.RequestCorrection(otherDoctor, id, eventId, "Причина"));
        ExpectError(403, () => service.RequestCorrection(applicant, id, eventId, "Причина"));
        Assert.Equal(403, service.CreateApplication(doctor, Medical()).Status);
    }

    [Fact]
    public void InvalidInputsDoNotCreateAnApplication()
    {
        var form = Medical();
        form.EntryDate = PortalClock.Today.AddDays(2);
        Assert.Equal(400, service.CreateApplication(applicant, form).Status);
        form = Medical();
        form.Documents.Add(Attachment("scan.jpg"));
        Assert.Equal(400, service.CreateApplication(applicant, form).Status);
        form = Medical();
        form.OrgId = insurer.Employee!.OrganizationId;
        Assert.Equal(422, service.CreateApplication(applicant, form).Status);
        form = Insurance();
        form.PlaceOfStay = "Челябинск";
        Assert.Equal(422, service.CreateApplication(applicant, form).Status);
        form = Insurance();
        form.HasExistingPolicy = true;
        Assert.Equal(400, service.CreateApplication(applicant, form).Status);
        Assert.Empty(db.Applications);
    }

    [Fact]
    public void AllFormErrorsAreReportedTogether()
    {
        var form = Medical();
        form.EntryDate = null;
        form.StayDurationDays = 0;
        form.Documents.Add(Attachment("wrong.png"));
        var error = service.CreateApplication(applicant, form);
        Assert.Equal(400, error.Status);
        Assert.Equal(3, error.Errors.Count);
        Assert.Contains("wrong.png", error.Errors.Last());
        Assert.Empty(db.Applications);
    }

    [Fact]
    public void FailureToRecordHistoryRollsBackApplicationAndAttachments()
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TRIGGER fail_history BEFORE INSERT ON StatusHistory
            BEGIN SELECT RAISE(ABORT, 'history unavailable'); END;
            """);
        var form = Medical();
        form.Documents.Add(Attachment());
        Assert.Throws<DbUpdateException>(() => service.CreateApplication(applicant, form));
        db.ChangeTracker.Clear();
        Assert.Empty(db.Applications);
        Assert.Empty(db.Documents);
        Assert.Empty(db.Contents);
        Assert.Empty(db.StatusHistory);
    }

    [Fact]
    public void MedicalCorrectionKeepsHistoryAndRejectsDuplicateAndStaleSubmissions()
    {
        var form = Medical();
        var created = service.CreateApplication(applicant, form);
        var id = created.AppId;
        Assert.True(created.Deadline!.Overdue);
        Assert.Equal(409, service.CreateApplication(applicant, form).Status);
        var first = Load(id).History.Single().Id;
        service.RequestCorrection(doctor, id, first, "Уточните срок и добавьте скан.");
        var request = Load(id).Requests.Single();
        ExpectError(400, () => service.SubmitCorrection(applicant, id, request.Id, form));
        form.StayDurationDays = 180;
        form.Documents.Add(Attachment());
        ExpectError(409, () => service.SubmitCorrection(applicant, id, request.Id + 1, form));
        service.SubmitCorrection(applicant, id, request.Id, form);
        var corrected = Load(id);
        Assert.True(corrected.Requests.Single().IsResolved);
        Assert.Equal(180, corrected.StayDurationDays);
        var document = Assert.Single(corrected.Documents);
        Assert.Equal(request.Id, document.RequestId);
        Assert.Equal("%PDF-1.7\n%%EOF"u8.ToArray(), new DocumentRepository(db).Read(document));

        var current = StatusHistoryService.ListByApplication(corrected).First().Id;
        var result = new MedicalForm
        {
            NoDrugAddiction = true, NoHiv = true, NoInfectiousDiseasesDangerousToOthers = false
        };
        ExpectError(409, () => service.PublishMedicalResult(doctor, id, first, result));
        service.PublishMedicalResult(doctor, id, current, result);
        ExpectError(409, () => service.PublishMedicalResult(doctor, id, current, result));
        var completed = Load(id);
        Assert.False(completed.MedicalResult!.IsValid);
        Assert.Null(completed.InsurancePolicy);
        var history = StatusHistoryService.ListByApplication(completed).Reverse().ToList();
        Assert.Equal(new[] { ApplicationStatus.Submitted, ApplicationStatus.NeedsCorrection,
            ApplicationStatus.Submitted, ApplicationStatus.Completed }, history.Select(h => h.Status));
        Assert.Equal(completed.CurrentStatus, history.Last().Status);
        Assert.Contains("после контрольного срока", history.Last().Comment);
        Assert.Single(db.MedicalResults);
    }

    [Theory]
    [InlineData(PolicyType.Oms)]
    [InlineData(PolicyType.Dms)]
    public void PolicyRequiresCoverageOfWorkStartAndUniqueNumber(PolicyType type)
    {
        var form = Insurance();
        var id = service.CreateApplication(applicant, form).AppId;
        var first = Load(id).History.Single().Id;
        var start = DateOnly.FromDateTime(form.PlannedWorkStartAt!.Value);
        var policy = new PolicyForm
        {
            PolicyNumber = "test-001", PolicyType = type, ValidFrom = start.AddDays(1), ValidTo = start.AddYears(1)
        };
        ExpectError(400, () => service.IssuePolicy(insurer, id, first, policy));
        Assert.Equal(ApplicationStatus.Submitted, Load(id).CurrentStatus);
        policy.ValidFrom = start;
        service.IssuePolicy(insurer, id, first, policy);
        var completed = Load(id);
        Assert.Equal(ApplicationStatus.Completed, completed.CurrentStatus);
        Assert.Equal(type, completed.InsurancePolicy!.PolicyType);
        Assert.Null(completed.MedicalResult);
        var second = service.CreateApplication(applicant, Insurance()).AppId;
        var secondEvent = Load(second).History.Single().Id;
        policy.PolicyNumber = "TEST-001";
        ExpectError(400, () => service.IssuePolicy(insurer, second, secondEvent, policy));
        Assert.Single(db.Policies);
    }

    [Fact]
    public void ActivePolicyBlocksNewSubmissionAndIssueOnAnotherOpenApplication()
    {
        var id = service.CreateApplication(applicant, Insurance()).AppId;
        var second = service.CreateApplication(applicant, Insurance()).AppId;
        var policy = new PolicyForm
        {
            PolicyNumber = "001", PolicyType = PolicyType.Oms,
            ValidFrom = PortalClock.Today, ValidTo = PortalClock.Today.AddYears(1)
        };
        service.IssuePolicy(insurer, id, Load(id).History.Single().Id, policy);
        Assert.Equal(400, service.CreateApplication(applicant, Insurance()).Status);
        policy.PolicyNumber = "002";
        var secondEvent = Load(second).History.Single().Id;
        ExpectError(400, () => service.IssuePolicy(insurer, second, secondEvent, policy));
        Assert.Single(db.Policies);
    }

    [Fact]
    public void InsurerCanRequestMoreThanOneCorrectionBeforeIssuingPolicy()
    {
        var form = Insurance();
        var id = service.CreateApplication(applicant, form).AppId;
        for (var cycle = 1; cycle <= 2; cycle++)
        {
            var current = StatusHistoryService.ListByApplication(Load(id)).First();
            service.RequestCorrection(insurer, id, current.Id, "Уточните время выхода на работу.");
            var request = Load(id).Requests.Single(r => !r.IsResolved);
            form.PlannedWorkStartAt = form.PlannedWorkStartAt!.Value.AddHours(1);
            service.SubmitCorrection(applicant, id, request.Id, form);
        }
        var corrected = Load(id);
        Assert.All(corrected.Requests, r => Assert.True(r.IsResolved));
        Assert.Equal(2, corrected.Requests.Count);
        Assert.Equal(5, corrected.History.Count);
        Assert.Equal(ApplicationStatus.Submitted, corrected.CurrentStatus);
    }

    [Fact]
    public void RequiredDocumentIsCheckedByKindAndAttachedToTheSameRequest()
    {
        var form = Medical();
        var id = service.CreateApplication(applicant, form).AppId;
        service.RequestCorrection(doctor, id, Load(id).History.Single().Id, "Нужна справка.", "Справка");
        var request = Load(id).Requests.Single();
        form.StayDurationDays = 150;
        ExpectError(400, () => service.SubmitCorrection(applicant, id, request.Id, form));
        form.Documents.Add(Attachment());
        ExpectError(400, () => service.SubmitCorrection(applicant, id, request.Id, form));
        Assert.Equal(ApplicationStatus.NeedsCorrection, Load(id).CurrentStatus);
        form.Documents[0] = Attachment() with { DocType = "Справка" };
        service.SubmitCorrection(applicant, id, request.Id, form);
        var saved = Assert.Single(Load(id).Documents);
        Assert.Equal("Справка", saved.DocType);
        Assert.Equal("PDF", saved.FileFormat);
        Assert.Equal(request.Id, saved.RequestId);
        Assert.Equal(form.Documents[0].Bytes, service.ReadDocument(doctor, id, saved.FileUrl));
        ExpectError(404, () => service.ReadDocument(insurer, id, saved.FileUrl));
    }

    [Fact]
    public void InsurerSelectionAndSubmissionUseTheCity()
    {
        var list = service.ListOrganizations(applicant, ServiceType.Insurance, "Челябинск");
        Assert.Equal("СК «Спектр»", Assert.Single(list).Name);
        Assert.Equal(2, service.ListOrganizations(applicant, ServiceType.Insurance, "Екатеринбург").Count);
        ExpectError(400, () => service.ListOrganizations(applicant, ServiceType.Insurance, null));
        var form = Insurance();
        form.OrgId = list.Single().Id;
        Assert.Equal(422, service.CreateApplication(applicant, form).Status);
        Assert.Empty(db.Applications);
    }

    [Fact]
    public void InsuranceCorrectionKeepsCurrentCityOnEnter()
    {
        var app = RequestInsuranceCorrection();
        var start = PortalClock.Today.AddDays(4).ToDateTime(new TimeOnly(9, 0));
        var screen = RunCorrection(app.Id, "", "", $"{start:dd.MM.yyyy HH:mm}", "0", "1");

        Assert.Contains("Место пребывания [1]", screen);
        var saved = Load(app.Id);
        Assert.Equal("Екатеринбург", saved.PlaceOfStay);
        Assert.Equal(app.OrganizationId, saved.OrganizationId);
        Assert.Equal(start, saved.PlannedWorkStartAt);
        Assert.Equal(ApplicationStatus.Submitted, saved.CurrentStatus);
    }

    [Fact]
    public void ApplicantCanCorrectAnIncorrectStoredCityWithoutChangingInsurer()
    {
        var app = RequestInsuranceCorrection();
        // Имитируем ошибку в старой анкете. При обычной подаче такой город отклоняется.
        app.PlaceOfStay = "Челябинск";
        db.SaveChanges();
        var screen = RunCorrection(app.Id, "1", "", "", "0", "1");

        Assert.Contains("Место пребывания [2]", screen);
        var saved = Load(app.Id);
        Assert.Equal("Екатеринбург", saved.PlaceOfStay);
        Assert.Equal(app.OrganizationId, saved.OrganizationId);
        Assert.Equal(app.PlannedWorkStartAt, saved.PlannedWorkStartAt);
        Assert.True(saved.Requests.Single().IsResolved);
        Assert.Equal(ApplicationStatus.Submitted, saved.CurrentStatus);
        Assert.Equal(3, saved.History.Count);
    }

    [Fact]
    public void UnservedCityIsRejectedBeforeOtherQuestionsAndAgainOnDirectSubmission()
    {
        var app = RequestInsuranceCorrection();
        var screen = RunCorrection(app.Id, "2");
        Assert.Contains("СК «Гарант» не обслуживает город Челябинск", screen);
        Assert.Contains("Подайте новое заявление", screen);
        Assert.DoesNotContain("Есть действующий полис", screen);

        var form = ApplicationForm.From(app);
        form.PlaceOfStay = "Челябинск";
        ExpectError(422, () => service.SubmitCorrection(applicant, app.Id, app.Requests.Single().Id, form));
        var saved = Load(app.Id);
        Assert.Equal("Екатеринбург", saved.PlaceOfStay);
        Assert.Equal(app.OrganizationId, saved.OrganizationId);
        Assert.Equal(ApplicationStatus.NeedsCorrection, saved.CurrentStatus);
        Assert.False(saved.Requests.Single().IsResolved);
        Assert.Equal(2, saved.History.Count);
    }

    private Application RequestInsuranceCorrection()
    {
        var form = Insurance();
        form.PlannedWorkStartAt = PortalClock.Today.AddDays(3).ToDateTime(new TimeOnly(9, 0));
        var id = service.CreateApplication(applicant, form).AppId;
        service.RequestCorrection(insurer, id, Load(id).History.Single().Id, "Уточните место пребывания.");
        return Load(id);
    }

    private string RunCorrection(int id, params string[] answers)
    {
        string[] input = ["1", applicant.User.Phone, "123456", "3", "3", id.ToString(), "1", .. answers, "0", "0"];
        var output = new StringWriter();
        var terminal = new Terminal(new StringReader(string.Join(Environment.NewLine, input)), output);
        var controller = new ApplicationController(db, auth, service);
        new ApplicationView(controller, PortalRules.Current, terminal).Run();
        return output.ToString();
    }

    [Fact]
    public void StaffCanSwitchOfficesButNotUseInactiveOrForeignAppointments()
    {
        var user = auth.Login("+79000000006", "123456");
        var jobs = auth.FindActiveEmployments(user.Id);
        Assert.Equal(2, jobs.Count);
        ExpectError(403, () => auth.Current(user.Id));
        ExpectError(403, () => auth.Current(user.Id, doctor.Employee!.Id));
        var first = auth.Current(user.Id, jobs[0].Id);
        var second = auth.Current(user.Id, jobs[1].Id);
        var form = Medical();
        form.OrgId = jobs[1].OrganizationId;
        var id = service.CreateApplication(applicant, form).AppId;
        Assert.Empty(service.ListApplications(first, null).Items);
        var current = service.GetApplication(second, id);
        var eventId = current.History.Single().Id;
        ExpectError(404, () => service.RequestCorrection(first, id, eventId, "Уточнить"));
        db.Employees.Single(e => e.Id == jobs[1].Id).IsActive = false;
        db.SaveChanges();
        ExpectError(403, () => auth.Current(user.Id, jobs[1].Id));
        ExpectError(403, () => service.RequestCorrection(second, id, eventId, "Уточнить"));
        Assert.Equal(jobs[0].Id, auth.Current(user.Id).Employee!.Id);
    }

    [Fact]
    public void LocalSubmissionContractHasNoNetworkDependency()
    {
        var controller = new ApplicationController(db, auth, service);
        controller.Login(applicant.User.Phone, "123456");
        var form = Medical();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/applications")
        {
            Content = JsonContent.Create(form)
        };
        form.StayDurationDays = 0;
        using var invalid = controller.SubmitApplication(request);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        form.StayDurationDays = 180;
        form.OrgId = insurer.Employee!.OrganizationId;
        using var mismatch = controller.SubmitApplication(request);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, mismatch.StatusCode);
        Assert.Empty(db.Applications);
        form.OrgId = doctor.Employee!.OrganizationId;
        using var success = controller.SubmitApplication(request);
        Assert.Equal(HttpStatusCode.Created, success.StatusCode);
        var record = Assert.Single(db.Applications);
        Assert.Equal($"/applications/{record.Id}", success.Headers.Location!.OriginalString);
        Assert.Single(controller.GetHistory(record.Id));
        controller.Logout();
        ExpectError(401, () => controller.GetApplication(record.Id));
    }

    [Fact]
    public void ConsoleCoversBothServicesAcrossThreeSessions()
    {
        var entry = PortalClock.Today.AddDays(-40);
        var start = PortalClock.Today.AddDays(3);
        var end = start.AddYears(1);
        string[] input =
        [
            "1", applicant.User.Phone, "123456",
            "1", "1", "1", $"{entry:dd.MM.yyyy}", "180", "", "0", "1",
            "2", "1", "1", "2", $"{start:dd.MM.yyyy} 09:00", "0", "1", "0",
            "1", doctor.User.Phone, "123456", "1", "1", "1", "2", "1", "1", "1", "", "1", "0",
            "1", insurer.User.Phone, "123456", "1", "1", "2", "2", "2", "DMS-42",
            $"{start:dd.MM.yyyy}", $"{end:dd.MM.yyyy}", "1", "0",
            "1", applicant.User.Phone, "123456", "3", "4", "1", "3", "4", "2", "0", "0"
        ];
        var output = new StringWriter();
        var terminal = new Terminal(new StringReader(string.Join(Environment.NewLine, input)), output);
        var controller = new ApplicationController(db, auth, service);
        new ApplicationView(controller, PortalRules.Current, terminal).Run();
        var screen = output.ToString();
        Assert.DoesNotContain("Ошибка", screen);
        Assert.Contains("Срок пропущен", screen);
        Assert.Contains("Освидетельствование пройдено", screen);
        Assert.Contains("Полис ДМС № DMS-42", screen);
        Assert.Equal(2, service.ListApplications(applicant, ApplicationStatus.Completed).Items.Count);
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }
}
