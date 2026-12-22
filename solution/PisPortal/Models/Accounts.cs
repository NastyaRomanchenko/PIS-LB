namespace PisPortal.Models;

public enum ServiceType { Medical = 1, Insurance }
public enum ApplicationStatus { Submitted, NeedsCorrection, Completed }
public enum EntryPurpose { Work = 1, Other }
public enum PolicyType { Oms = 1, Dms }

public class User
{
    public int Id { get; set; }
    public required string Phone { get; set; }
    public required string FullName { get; set; }
    public required string Citizenship { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<Employee> Employments { get; } = [];
}

public class Employee
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;
    public required string Position { get; set; }
    public bool IsActive { get; set; } = true;

    public bool CanHandle(Application application) =>
        IsActive && OrganizationId == application.OrganizationId &&
        Organization.OrgType == application.AppType;
}

public class Organization
{
    public int Id { get; set; }
    public ServiceType OrgType { get; set; }
    public required string Name { get; set; }
    public required string Address { get; set; }
    public required string ServiceArea { get; set; }

    public bool Serves(string? city) => ServiceArea == city;
}
