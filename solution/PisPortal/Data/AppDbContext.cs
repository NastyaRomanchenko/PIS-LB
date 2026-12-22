using Microsoft.EntityFrameworkCore;
using PisPortal.Models;

namespace PisPortal.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Application> Applications => Set<Application>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentContent> Contents => Set<DocumentContent>();
    public DbSet<RequestForDocs> Requests => Set<RequestForDocs>();
    public DbSet<StatusHistoryEntry> StatusHistory => Set<StatusHistoryEntry>();
    public DbSet<MedicalResult> MedicalResults => Set<MedicalResult>();
    public DbSet<InsurancePolicy> Policies => Set<InsurancePolicy>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>().HasIndex(u => u.Phone).IsUnique();
        model.Entity<InsurancePolicy>().HasIndex(p => p.PolicyNumber).IsUnique();
        model.Entity<Application>().HasIndex(a => new { a.UserId, a.SubmissionKey }).IsUnique();
        model.Entity<Application>().Property(a => a.CurrentStatus).IsConcurrencyToken();
        model.Entity<Application>().HasOne(a => a.Applicant).WithMany().HasForeignKey(a => a.UserId);
        model.Entity<Application>().HasOne(a => a.MedicalResult).WithOne()
            .HasForeignKey<MedicalResult>(r => r.ApplicationId);
        model.Entity<Application>().HasOne(a => a.InsurancePolicy).WithOne()
            .HasForeignKey<InsurancePolicy>(p => p.ApplicationId);
        model.Entity<StatusHistoryEntry>().HasOne<User>().WithMany().HasForeignKey(h => h.ChangedByUserId);
        model.Entity<StatusHistoryEntry>().HasIndex(h => new { h.ApplicationId, h.ChangedAt, h.Id });
        model.Entity<Document>().HasOne<User>().WithMany().HasForeignKey(d => d.UploadedBy);
        model.Entity<DocumentContent>().HasKey(c => c.DocumentId);
        model.Entity<DocumentContent>().HasOne<Document>().WithOne()
            .HasForeignKey<DocumentContent>(c => c.DocumentId);
        model.Entity<Document>().HasOne<RequestForDocs>().WithMany()
            .HasForeignKey(d => new { d.RequestId, d.ApplicationId })
            .HasPrincipalKey(r => new { r.Id, r.ApplicationId });
        model.Entity<RequestForDocs>().Property(r => r.Id).ValueGeneratedOnAdd();
        model.Entity<RequestForDocs>().HasIndex(r => r.ApplicationId).IsUnique().HasFilter("IsResolved = 0");
        model.Entity<RequestForDocs>().HasOne<Employee>().WithMany().HasForeignKey(r => r.EmployeeId);
        model.Entity<MedicalResult>().HasOne<Employee>().WithMany().HasForeignKey(r => r.EmployeeId);
        model.Entity<InsurancePolicy>().HasOne<Employee>().WithMany().HasForeignKey(p => p.EmployeeId);
    }
}
