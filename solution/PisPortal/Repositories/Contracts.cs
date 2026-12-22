using PisPortal.Models;

namespace PisPortal.Repositories;

public interface IUserRepository
{
    User? FindByPhone(string phone);
    User? FindById(int id);
    User Save(User user);
}

public interface IOrganizationRepository
{
    Organization? FindById(int id);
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
    void SaveAll(Application application, List<IFormFile> files, int? requestId, DateTime now);
    byte[] Read(Document document);
}
