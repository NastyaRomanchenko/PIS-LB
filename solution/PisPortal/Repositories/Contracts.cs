using PisPortal.Models;

namespace PisPortal.Repositories;

public interface IUserRepository
{
    User? FindByPhone(string phone);
    User? FindById(int id);
    List<Employee> FindActiveEmployments(int userId);
    User Save(User user);
}

public interface IOrganizationRepository
{
    Organization? FindById(int id);
    List<string> ServiceAreas(ServiceType type);
    List<Organization> FindAvailable(ServiceType type, string? place = null);
}

public interface IApplicationRepository
{
    IQueryable<Application> FindByApplicant(int userId);
    IQueryable<Application> FindByOrganization(int orgId);
    Application? FindById(IQueryable<Application> visible, int id);
    Application Save(Application application);
    bool PolicyNumberExists(string number);
    bool HasActivePolicy(int userId, DateOnly today);
}

public interface IDocumentRepository
{
    List<Document> SaveAll(Application application, List<Attachment> files, int? requestId, DateTime now);
    byte[] Read(Document document);
}
