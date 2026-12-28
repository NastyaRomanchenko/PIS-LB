using System.Net;
using System.Net.Http.Json;
using PisPortal.Data;
using PisPortal.Models;
using PisPortal.Services;

namespace PisPortal.Controllers;

public sealed class ApplicationController(AppDbContext db, AuthService auth, ApplicationService service)
{
    private int? userId;
    private int? employmentId;

    public User Login(string phone, string code) => StartSession(auth.Login(phone, code));

    public User Register(string phone, string code, string name, string country) =>
        StartSession(auth.Register(phone, code, name, country));

    private User StartSession(User user)
    {
        userId = user.Id;
        employmentId = null;
        return user;
    }

    public void Logout()
    {
        userId = employmentId = null;
        db.ChangeTracker.Clear();
    }

    private int UserId => userId ?? throw new PortalError("Требуется вход.", 401);
    public List<Employee> FindActiveEmployments() => auth.FindActiveEmployments(UserId);

    public Actor SelectEmployment(int? id)
    {
        var actor = auth.Current(UserId, id);
        employmentId = actor.Employee?.Id;
        return actor;
    }

    // Консоль работает дольше одного действия. Каждая команда перечитывает
    // состояние, включая назначение сотрудника и изменения из другой сессии.
    public Actor Current()
    {
        db.ChangeTracker.Clear();
        return auth.Current(UserId, employmentId);
    }

    public List<string> ListServiceAreas() => service.ListServiceAreas(Current());
    public void CheckOrganization(ApplicationForm form) => service.CheckOrganization(Current(), form);
    public List<Organization> ListOrganizations(ServiceType type, string? place) =>
        service.ListOrganizations(Current(), type, place);
    public ApplicationList ListApplications(ApplicationStatus? status) => service.ListApplications(Current(), status);
    public Application GetApplication(int id) => service.GetApplication(Current(), id);
    public IReadOnlyList<StatusHistoryEntry> GetHistory(int id) => service.GetHistory(Current(), id);
    public byte[] ReadDocument(int id, string fileUrl) => service.ReadDocument(Current(), id, fileUrl);

    // Контракт lab04. Представление передаёт сообщение напрямую, без сокетов и сервера.
    public HttpResponseMessage SubmitApplication(HttpRequestMessage request)
    {
        if (request.RequestUri?.OriginalString != "/applications")
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        if (request.Method != HttpMethod.Post)
            return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
        if (request.Content is not JsonContent { Value: ApplicationForm form })
            return new HttpResponseMessage(HttpStatusCode.BadRequest);

        var result = service.CreateApplication(Current(), form);
        var response = new HttpResponseMessage((HttpStatusCode)result.Status)
        {
            Content = JsonContent.Create(result)
        };
        if (response.IsSuccessStatusCode)
            response.Headers.Location = new Uri($"/applications/{result.AppId}", UriKind.Relative);
        return response;
    }

    public void RequestCorrection(int id, int eventId, string reason, string? docType) =>
        service.RequestCorrection(Current(), id, eventId, reason, docType);

    public void SubmitCorrection(int id, int requestId, ApplicationForm form) =>
        service.SubmitCorrection(Current(), id, requestId, form);

    public void PublishMedicalResult(int id, int eventId, MedicalForm form) =>
        service.PublishMedicalResult(Current(), id, eventId, form);

    public void IssuePolicy(int id, int eventId, PolicyForm form) =>
        service.IssuePolicy(Current(), id, eventId, form);
}
