using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using PisPortal.Models;
using PisPortal.Repositories;
using PisPortal.Services;

namespace PisPortal.Controllers;

[Authorize]
public class ApplicationController(ApplicationService service, AuthService auth, IDocumentRepository documents)
    : Controller
{
    private Actor Current => (Actor)ViewData["Actor"]!;

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        try
        {
            ViewData["Actor"] = auth.Current(User);
        }
        catch (PortalError error)
        {
            context.Result = StatusCode(error.Status, error.Message);
        }
    }

    public override void OnActionExecuted(ActionExecutedContext context)
    {
        if (context.Exception is PortalError error)
        {
            context.ExceptionHandled = true;
            context.Result = new ObjectResult(new { error = error.Message, errors = error.Errors })
            {
                StatusCode = error.Status
            };
        }
    }

    [HttpGet("/")]
    public IActionResult Index() => View(service.ListApplications(Current, null));

    [HttpGet("/applications")]
    public IActionResult List(ApplicationStatus? status) => View(service.ListApplications(Current, status));

    [HttpGet("/applications/{id:int}")]
    public IActionResult Details(int id) => View(service.GetApplication(Current, id));

    [HttpGet("/applications/new/{type}")]
    public IActionResult Create(ServiceType type) => View("Form", service.Form(Current, type));

    [HttpGet("/applications/{id:int}/edit")]
    public IActionResult Edit(int id) => View("Form", service.Form(Current, ServiceType.Medical, id));

    [HttpPost("/applications")]
    [RequestSizeLimit(17_000_000)]
    public IActionResult SubmitApplication([FromForm] ApplicationForm form)
    {
        RequireValidInput();
        var result = service.CreateApplication(Current, form);
        return Created($"/applications/{result.AppId}", result);
    }

    [HttpPost("/applications/{id:int}/corrections/{requestId:int}")]
    [RequestSizeLimit(17_000_000)]
    public IActionResult SubmitCorrection(int id, int requestId, [FromForm] ApplicationForm form)
    {
        RequireValidInput();
        service.SubmitCorrection(Current, id, requestId, form);
        return Ok(new { appId = id });
    }

    [HttpPost("/applications/{id:int}/request")]
    public IActionResult RequestCorrection(int id, int eventId, string? reason)
    {
        RequireValidInput();
        service.RequestCorrection(Current, id, eventId, reason);
        return Ok(new { appId = id });
    }

    [HttpPost("/applications/{id:int}/medical")]
    public IActionResult PublishMedicalResult(int id, int eventId, [FromForm] MedicalForm form)
    {
        RequireValidInput();
        service.PublishMedicalResult(Current, id, eventId, form);
        return Ok(new { appId = id });
    }

    [HttpPost("/applications/{id:int}/policy")]
    public IActionResult IssuePolicy(int id, int eventId, [FromForm] PolicyForm form)
    {
        RequireValidInput();
        service.IssuePolicy(Current, id, eventId, form);
        return Ok(new { appId = id });
    }

    [HttpGet("/applications/{id:int}/documents/{documentId:int}")]
    public IActionResult Download(int id, int documentId)
    {
        var document = service.GetApplication(Current, id).Documents.SingleOrDefault(d => d.Id == documentId);
        if (document == null) return NotFound();
        return File(documents.Read(document), "application/octet-stream", document.FileName);
    }

    private void RequireValidInput()
    {
        if (!ModelState.IsValid) throw new PortalError("Проверьте формат полей и даты в форме.");
    }
}
