using PisPortal.Controllers;
using PisPortal.Models;

namespace PisPortal.Views;

public sealed class ApplicationDetailsView(Terminal ui, ApplicationController controller, DocumentsView documents)
{
    public void Show(Application app, bool offerDownload = true)
    {
        ui.Title($"Заявление № {app.Id} — {app.CurrentStatus.Label()}");
        ui.Write($"{app.AppType.Title()} от {app.CreatedAt:dd.MM.yyyy HH:mm}");
        ui.Write($"{app.Applicant.FullName}, {app.Applicant.Citizenship}, {app.Applicant.Phone}");
        ui.Write($"{app.Organization.Name}, {app.Organization.ServiceArea}, {app.Organization.Address}");
        if (app.AppType == ServiceType.Medical)
        {
            var purpose = app.EntryPurpose == EntryPurpose.Work ? "работа" : "иная цель";
            ui.Write($"Въезд {app.EntryDate:dd.MM.yyyy}, {purpose}, срок пребывания — {app.StayDurationDays} сут.");
            if (app.WorkAuthorizationApplicationDate is DateOnly date)
                ui.Write($"Обращение за патентом или разрешением — {date:dd.MM.yyyy}");
        }
        else
        {
            var policy = app.HasExistingPolicy == true ? "есть" : "отсутствует";
            ui.Write($"Место пребывания — {app.PlaceOfStay}. Полис при подаче — {policy}.");
            ui.Write($"Начало работы — {app.PlannedWorkStartAt:dd.MM.yyyy HH:mm}");
        }

        if (app.MedicalResult is MedicalResult result) ShowResult(result);
        if (app.InsurancePolicy is InsurancePolicy issued)
        {
            var type = issued.PolicyType == PolicyType.Oms ? "ОМС" : "ДМС";
            ui.Title($"Полис {type} № {issued.PolicyNumber}");
            ui.Write($"Выдан {issued.IssuedAt:dd.MM.yyyy HH:mm}. Действует с {issued.ValidFrom:dd.MM.yyyy} по {issued.ValidTo:dd.MM.yyyy}.");
        }
        ui.Write("История статусов (сначала новые)");
        foreach (var entry in controller.GetHistory(app.Id))
        {
            var initiator = entry.InitiatorType switch
            {
                "employee" => "Сотрудник",
                "applicant" => "Заявитель",
                _ => "Система"
            };
            ui.Write($"  {entry.ChangedAt:dd.MM.yyyy HH:mm:ss}  {entry.Status.Label()} — {initiator}");
            ui.Write($"    {entry.Comment}");
        }
        documents.List(app, offerDownload);
    }

    private void ShowResult(MedicalResult result)
    {
        ui.Title($"Медицинское заключение от {result.IssueDate:dd.MM.yyyy}");
        ui.Write(result.IsValid ? "Освидетельствование пройдено." : "Освидетельствование не пройдено.");
        ui.Write($"Заболевание наркоманией — {Display.Finding(result.NoDrugAddiction)}");
        ui.Write($"Опасные для окружающих инфекции — {Display.Finding(result.NoInfectiousDiseasesDangerousToOthers)}");
        ui.Write($"ВИЧ-инфекция — {Display.Finding(result.NoHiv)}");
        if (!string.IsNullOrWhiteSpace(result.Comments)) ui.Write($"Комментарий врача — {result.Comments}");
    }
}
