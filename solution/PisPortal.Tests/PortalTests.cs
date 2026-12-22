using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PisPortal.Data;
using PisPortal.Models;
using PisPortal.Repositories;
using PisPortal.Services;
using Xunit;

namespace PisPortal.Tests;

// Каждая проверка начинает с пустой SQLite и тех же миграций, что и веб-приложение.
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
        DatabaseSeeder.Seed(db);
        db.ChangeTracker.Clear();
        auth = new AuthService(new UserRepository(db));
        service = new ApplicationService(db, new ApplicationRepository(db), new OrganizationRepository(db),
            new DocumentRepository(db), new ApplicationValidator(), new DeadlineService(), new StatusHistoryService());
        applicant = new Actor(auth.Register("+79990011001", "123456", "Алексей Ким", "Казахстан"), null);
        doctor = Login("+79000000001");
        insurer = Login("+79000000002");
    }

    private Actor Login(string phone)
    {
        var user = auth.Login(phone, "123456");
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], "test");
        return auth.Current(new ClaimsPrincipal(identity));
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

    private static IFormFile Attachment(string name = "scan.pdf")
    {
        var stream = new MemoryStream("%PDF-1.7\n%%EOF"u8.ToArray());
        return new FormFile(stream, 0, stream.Length, "Documents", name);
    }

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
        ExpectError(403, () => service.CreateApplication(doctor, Medical()));
    }

    [Fact]
    public void InvalidInputsDoNotCreateAnApplication()
    {
        var form = Medical();
        form.EntryDate = PortalClock.Today.AddDays(2);
        ExpectError(400, () => service.CreateApplication(applicant, form));
        form = Medical();
        form.Documents.Add(Attachment("scan.jpg"));
        ExpectError(400, () => service.CreateApplication(applicant, form));
        form = Medical();
        form.OrgId = insurer.Employee!.OrganizationId;
        ExpectError(422, () => service.CreateApplication(applicant, form));
        form = Insurance();
        form.PlaceOfStay = "Челябинск";
        ExpectError(422, () => service.CreateApplication(applicant, form));
        form = Insurance();
        form.HasExistingPolicy = true;
        ExpectError(400, () => service.CreateApplication(applicant, form));
        Assert.Empty(db.Applications);
    }

    [Fact]
    public void AllFormErrorsAreReportedTogether()
    {
        var form = Medical();
        form.EntryDate = null;
        form.StayDurationDays = 0;
        form.Documents.Add(Attachment("wrong.png"));
        var error = Assert.Throws<PortalError>(() => service.CreateApplication(applicant, form));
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
        ExpectError(409, () => service.CreateApplication(applicant, form));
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
        ExpectError(400, () => service.CreateApplication(applicant, Insurance()));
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

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }
}
