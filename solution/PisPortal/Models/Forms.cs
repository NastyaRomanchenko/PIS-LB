using PisPortal.Services;

namespace PisPortal.Models;

public class ApplicationForm
{
    public Guid SubmissionKey { get; set; }
    public ServiceType AppType { get; set; }
    public int OrgId { get; set; }
    public DateOnly? EntryDate { get; set; }
    public EntryPurpose? EntryPurpose { get; set; }
    public int? StayDurationDays { get; set; }
    public DateOnly? WorkAuthorizationApplicationDate { get; set; }
    public string? PlaceOfStay { get; set; }
    public bool? HasExistingPolicy { get; set; }
    public DateTime? PlannedWorkStartAt { get; set; }
    public List<IFormFile> Documents { get; set; } = [];

    public static ApplicationForm From(Application a) => new()
    {
        SubmissionKey = a.SubmissionKey, AppType = a.AppType, OrgId = a.OrganizationId,
        EntryDate = a.EntryDate, EntryPurpose = a.EntryPurpose, StayDurationDays = a.StayDurationDays,
        WorkAuthorizationApplicationDate = a.WorkAuthorizationApplicationDate,
        PlaceOfStay = a.PlaceOfStay, HasExistingPolicy = a.HasExistingPolicy, PlannedWorkStartAt = a.PlannedWorkStartAt
    };

    public void CopyTo(Application a)
    {
        if (AppType == ServiceType.Medical)
        {
            a.EntryDate = EntryDate;
            a.EntryPurpose = EntryPurpose;
            a.StayDurationDays = StayDurationDays;
            a.WorkAuthorizationApplicationDate = WorkAuthorizationApplicationDate;
        }
        else
        {
            a.PlaceOfStay = PlaceOfStay;
            a.HasExistingPolicy = HasExistingPolicy;
            a.PlannedWorkStartAt = PlannedWorkStartAt;
        }
    }
}

public class MedicalForm
{
    public bool? NoDrugAddiction { get; set; }
    public bool? NoInfectiousDiseasesDangerousToOthers { get; set; }
    public bool? NoHiv { get; set; }
    public string? Comments { get; set; }
}

public class PolicyForm
{
    public string? PolicyNumber { get; set; }
    public PolicyType? PolicyType { get; set; }
    public DateOnly? ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }
}

public record ApplicationView(ApplicationForm Form, List<Organization> Offices, Application? Original);
public record CreationResult(int AppId, DeadlineInfo? Deadline);
public record ApplicationList(List<Application> Items, ApplicationStatus? Filter);
