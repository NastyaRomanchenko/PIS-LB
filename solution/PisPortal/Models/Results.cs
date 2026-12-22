namespace PisPortal.Models;

public class MedicalResult
{
    public int Id { get; set; }
    public int ApplicationId { get; set; }
    public int EmployeeId { get; set; }
    public DateOnly IssueDate { get; set; }
    public bool NoDrugAddiction { get; set; }
    public bool NoInfectiousDiseasesDangerousToOthers { get; set; }
    public bool NoHiv { get; set; }
    public string? Comments { get; set; }

    public bool IsValid => NoDrugAddiction && NoInfectiousDiseasesDangerousToOthers && NoHiv;
}

public class InsurancePolicy
{
    public int Id { get; set; }
    public int ApplicationId { get; set; }
    public int EmployeeId { get; set; }
    public required string PolicyNumber { get; set; }
    public PolicyType PolicyType { get; set; }
    public DateTime IssuedAt { get; set; }
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidTo { get; set; }

    public bool CoversOn(DateOnly date) => ValidFrom <= date && date <= ValidTo;
}
