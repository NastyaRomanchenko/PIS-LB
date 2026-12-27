using Microsoft.EntityFrameworkCore;
using PisPortal.Data;
using PisPortal.Models;

namespace PisPortal.Repositories;

public class UserRepository(AppDbContext db) : IUserRepository
{
    public User? FindByPhone(string phone) => db.Users.SingleOrDefault(u => u.Phone == phone);

    public User? FindById(int id) => db.Users.AsNoTracking().Include(u => u.Employments)
        .SingleOrDefault(u => u.Id == id);

    public List<Employee> FindActiveEmployments(int userId) =>
        db.Employees.AsNoTracking().Include(e => e.Organization)
            .Where(e => e.UserId == userId && e.IsActive).OrderBy(e => e.Id).ToList();

    public User Save(User user)
    {
        db.Users.Add(user);
        db.SaveChanges();
        return user;
    }
}

public class OrganizationRepository(AppDbContext db) : IOrganizationRepository
{
    public Organization? FindById(int id) => db.Organizations.Find(id);

    public List<string> ServiceAreas(ServiceType type) => db.Organizations
        .Where(o => o.OrgType == type).Select(o => o.ServiceArea).Distinct().OrderBy(area => area).ToList();

    public List<Organization> FindAvailable(ServiceType type, string? place = null) =>
        db.Organizations.Where(o => o.OrgType == type && (place == null || o.ServiceArea == place))
            .OrderBy(o => o.Id).ToList();
}

public class ApplicationRepository(AppDbContext db) : IApplicationRepository
{
    public IQueryable<Application> FindByApplicant(int userId) =>
        db.Applications.Where(a => a.UserId == userId);

    public IQueryable<Application> FindByOrganization(int orgId) =>
        db.Applications.Where(a => a.OrganizationId == orgId);

    public Application? FindById(IQueryable<Application> visible, int id) =>
        visible.Include(a => a.Applicant).Include(a => a.Organization)
            .Include(a => a.History).Include(a => a.Documents).Include(a => a.Requests)
            .Include(a => a.MedicalResult).Include(a => a.InsurancePolicy)
            .AsSingleQuery().SingleOrDefault(a => a.Id == id);

    public Application Save(Application application)
    {
        if (application.Id == 0) db.Applications.Add(application);
        db.SaveChanges();
        return application;
    }

    public bool PolicyNumberExists(string number) => db.Policies.Any(p => p.PolicyNumber == number);

    public bool HasActivePolicy(int userId, DateOnly today) =>
        FindByApplicant(userId).Any(a => a.InsurancePolicy != null &&
            a.InsurancePolicy.ValidFrom <= today && today <= a.InsurancePolicy.ValidTo);
}

public class DocumentRepository(AppDbContext db) : IDocumentRepository
{
    public List<Document> SaveAll(Application application, List<Attachment> files, int? requestId, DateTime now)
    {
        var saved = new List<Document>();
        foreach (var file in files)
        {
            var document = new Document
            {
                ApplicationId = application.Id, UploadedBy = application.UserId, RequestId = requestId,
                FileName = Path.GetFileName(file.FileName), DocType = file.DocType,
                UploadedAt = now
            };
            db.Documents.Add(document);
            db.SaveChanges();
            saved.Add(document);
            db.Contents.Add(new DocumentContent { DocumentId = document.Id, Bytes = file.Bytes });
        }
        db.SaveChanges();
        return saved;
    }

    public byte[] Read(Document document) =>
        db.Contents.Where(c => c.DocumentId == document.Id).Select(c => c.Bytes).Single();
}
