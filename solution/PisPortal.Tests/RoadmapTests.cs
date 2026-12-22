using PisPortal.Models;
using PisPortal.Services;
using Xunit;

namespace PisPortal.Tests;

public class RoadmapTests
{
    private readonly DeadlineService deadlines = new();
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
        var validator = new ApplicationValidator();
        Assert.True(validator.IsInsuranceApplicable(country, false));
        Assert.False(validator.IsInsuranceApplicable(country, true));
        Assert.False(validator.IsInsuranceApplicable("Китай", false));
    }
}
