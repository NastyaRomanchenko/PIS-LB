using PisPortal.Models;
using PisPortal.Services;
using Xunit;

namespace PisPortal.Tests;

public class RoadmapTests
{
    private readonly DeadlineService deadlines = new(PortalRules.Current);
    private static readonly DateOnly Entry = new(2026, 12, 15);

    [Theory]
    [InlineData(EntryPurpose.Work, 20, 30)]
    [InlineData(EntryPurpose.Other, 89, null)]
    [InlineData(EntryPurpose.Other, 90, null)]
    [InlineData(EntryPurpose.Other, 91, 90)]
    public void DeadlineDependsOnPurposeAndLengthOfStay(EntryPurpose purpose, int days, int? offset)
    {
        var submitted = Entry.AddDays(offset ?? 120);
        var deadline = deadlines.DetermineApplicableItem(Entry, purpose, days, null, submitted);

        Assert.Equal(offset.HasValue ? submitted : (DateOnly?)null, deadline.DueDate);
        Assert.False(deadline.Overdue);
        Assert.False(deadlines.IsMedicalResultLate(submitted, deadline));
        Assert.Equal(offset.HasValue, deadlines.IsMedicalResultLate(submitted.AddDays(1), deadline));
    }

    [Fact]
    public void PatentOrWorkPermitApplicationSetsTheDeadline()
    {
        var permit = Entry.AddDays(7);
        var deadline = deadlines.DetermineApplicableItem(Entry, EntryPurpose.Work, 120, permit, permit.AddDays(1));

        Assert.Equal(permit, deadline.DueDate);
        Assert.True(deadline.Overdue);
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void SameDayPolicyMustBeIssuedStrictlyBeforeStart(int seconds, bool expected)
    {
        var start = Entry.ToDateTime(new TimeOnly(9, 0));
        Assert.Equal(expected, deadlines.IsPolicyIssuedBeforeWork(start.AddSeconds(seconds), start));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(30, true)]
    [InlineData(31, false)]
    public void CoverageIncludesBothBoundaryDates(int offset, bool expected)
    {
        var policy = new InsurancePolicy { PolicyNumber = "1", ValidFrom = Entry, ValidTo = Entry.AddDays(30) };
        Assert.Equal(expected, policy.CoversOn(Entry.AddDays(offset)));
    }

    [Theory]
    [InlineData("Азербайджан")]
    [InlineData("Таджикистан")]
    [InlineData("Узбекистан")]
    [InlineData("Молдова")]
    [InlineData("Украина")]
    [InlineData("Киргизия")]
    [InlineData("Казахстан")]
    [InlineData("Армения")]
    public void InsuranceRequiresEligibleCitizenshipAndNoExistingPolicy(string country)
    {
        var validator = new ApplicationValidator(PortalRules.Current);
        Assert.True(validator.IsInsuranceApplicable(country, false));
        Assert.False(validator.IsInsuranceApplicable(country, true));
        Assert.False(validator.IsInsuranceApplicable("Китай", false));
    }

    [Fact]
    public void AllConfigurableRulesAffectTheActualDecision()
    {
        var rules = PortalRules.Current with
        {
            WorkDeadlineDays = 6, OtherStayThresholdDays = 12, OtherDeadlineDays = 8,
            EligibleCountries = ["Китай"], MedicalRequiredAtSubmission = ["Паспорт"]
        };
        var calculator = new DeadlineService(rules);
        Assert.Equal(Entry.AddDays(6), calculator.DetermineApplicableItem(Entry, EntryPurpose.Work, 20, null, Entry).DueDate);
        Assert.Null(calculator.DetermineApplicableItem(Entry, EntryPurpose.Other, 12, null, Entry).DueDate);
        Assert.Equal(Entry.AddDays(8), calculator.DetermineApplicableItem(Entry, EntryPurpose.Other, 13, null, Entry).DueDate);
        var validator = new ApplicationValidator(rules);
        Assert.True(validator.IsInsuranceApplicable("Китай", false));
        Assert.False(validator.IsInsuranceApplicable("Казахстан", false));
        var form = new ApplicationForm
        {
            AppType = ServiceType.Medical, OrgId = 1, SubmissionKey = Guid.NewGuid(),
            EntryPurpose = EntryPurpose.Other, EntryDate = Entry, StayDurationDays = 20
        };
        var user = new User { FullName = "Тест", Citizenship = "Китай", Phone = "+79991231234" };
        var now = Entry.ToDateTime(new TimeOnly(12, 0));
        Assert.Contains("Паспорт", Assert.Single(validator.Validate(form, user, now).Errors));
        form.Documents.Add(new Attachment("Паспорт", "scan.pdf", "%PDF-1.7"u8.ToArray()));
        Assert.Empty(validator.Validate(form, user, now).Errors);
    }
}
