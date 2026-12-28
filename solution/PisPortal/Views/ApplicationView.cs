using System.Net.Http.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PisPortal.Controllers;
using PisPortal.Models;
using PisPortal.Services;

namespace PisPortal.Views;

public sealed class ApplicationView(ApplicationController controller, PortalRules rules, Terminal ui)
{
    private readonly DocumentsView documents = new(ui, rules, controller);
    private readonly EmploymentView jobs = new(ui, controller);

    public void Run()
    {
        ui.Title("МедПортал — освидетельствование и страхование");
        ui.Write($"Сегодня {PortalClock.Now:dd.MM.yyyy HH:mm} (UTC{rules.UtcOffsetHours:+0;-0;0}). Для отмены введите /.");
        var signedIn = false;
        while (true)
        {
            try
            {
                if (!signedIn)
                {
                    ui.Write($"\n1. Вход    2. Регистрация    0. Завершить    Учебный СМС-код {AuthService.TrainingCode}");
                    var action = ui.Number("Выбор", 0, 2);
                    if (action == 0) return;
                    if (action == 1) new LoginView(ui, controller).Show();
                    else new RegistrationView(ui, controller).Show();
                    jobs.Show();
                    signedIn = true;
                }
                else if (!Cabinet())
                {
                    signedIn = false;
                }
            }
            catch (EndOfStreamException) { return; }
            catch (CancelInput) { ui.Write("Действие отменено."); }
            catch (PortalError error)
            {
                ui.Errors(error.Errors);
                if (error.Status is 401 or 403) signedIn = false;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or
                DbUpdateException or SqliteException)
            {
                ui.Write($"Операция не выполнена. {error.GetBaseException().Message}");
            }
            finally
            {
                if (!signedIn) controller.Logout();
            }
        }
    }

    private bool Cabinet()
    {
        var actor = controller.Current();
        ui.Title($"{actor.User.FullName} — {actor.Role}");
        if (actor.Employee is Employee employee)
        {
            ui.Write($"{employee.Organization.Name}, {employee.Organization.ServiceArea}");
            ui.Write("1. Заявления организации    2. Выбрать место работы    0. Выйти");
            switch (ui.Number("Выбор", 0, 2))
            {
                case 0: return false;
                case 1: ShowApplication(actor); break;
                case 2: jobs.Show(); break;
            }
        }
        else
        {
            ui.Write($"{actor.User.Phone}, {actor.User.Citizenship}");
            ui.Write("1. Медицинское освидетельствование    2. Медицинское страхование");
            ui.Write("3. Мои заявления и результаты         0. Выйти");
            switch (ui.Number("Выбор", 0, 3))
            {
                case 0: return false;
                case 1: Submit(ServiceType.Medical); break;
                case 2: Submit(ServiceType.Insurance); break;
                case 3: ShowApplication(actor); break;
            }
        }
        return true;
    }

    private Organization ChooseOrganization(ServiceType type, string? place) =>
        ui.Select("Выберите организацию", controller.ListOrganizations(type, place),
            o => $"{o.Name}, {o.ServiceArea}, {o.Address}");

    private void Submit(ServiceType type)
    {
        ui.Title(type.Title());
        var form = new ApplicationForm { AppType = type, SubmissionKey = Guid.NewGuid() };
        if (type == ServiceType.Insurance)
            form.PlaceOfStay = ui.Select("Место пребывания", controller.ListServiceAreas(), city => city);
        form.OrgId = ChooseOrganization(type, form.PlaceOfStay).Id;
        FillForm(form, null);
        if (!ui.Yes("Подать заявление?")) return;

        using var request = new HttpRequestMessage(HttpMethod.Post, "/applications")
        {
            Content = JsonContent.Create(form)
        };
        using var response = controller.SubmitApplication(request);
        ShowSubmissionResult(response);
    }

    private void ShowSubmissionResult(HttpResponseMessage response)
    {
        if (response.Content is not JsonContent { Value: CreationResult result })
            throw new PortalError("Не удалось обработать форму.");
        if (!response.IsSuccessStatusCode)
        {
            ui.Write("Заявление не сохранено. Исправьте данные и повторите подачу.");
            ui.Errors(result.Errors);
            return;
        }
        ui.Write($"Заявление № {result.AppId} принято. Статус — Подано.");
        if (result.Deadline != null) ui.Write(result.Deadline.Summary);
    }

    private void FillForm(ApplicationForm form, RequestForDocs? request)
    {
        if (form.AppType == ServiceType.Medical) new MedicalApplicationView(ui, rules).Fill(form);
        else new InsuranceApplicationView(ui, rules, controller).Fill(form, isCorrection: request != null);
        documents.Attach(form, request);
    }

    private void ShowApplication(Actor actor)
    {
        var selected = new ApplicationListView(ui, controller).Choose();
        if (selected == null) return;
        var details = new ApplicationDetailsView(ui, controller, documents);
        var app = controller.GetApplication(selected.Id);
        details.Show(app);
        var latest = StatusHistoryService.ListByApplication(app).First();
        if (actor.IsStaff && app.CurrentStatus == ApplicationStatus.Submitted)
        {
            ui.Write("1. Запросить доработку    2. " +
                (app.AppType == ServiceType.Medical ? "Оформить заключение" : "Оформить полис") + "    0. Назад");
            var action = ui.Number("Выбор", 0, 2);
            if (action == 0) return;
            if (action == 1) new CorrectionRequestView(ui, rules, controller).Show(app.Id, latest.Id);
            else if (app.AppType == ServiceType.Medical)
                new MedicalResultView(ui, controller).Show(app.Id, latest.Id);
            else new PolicyView(ui, controller).Show(app.Id, latest.Id);
        }
        else if (!actor.IsStaff && app.CurrentStatus == ApplicationStatus.NeedsCorrection)
        {
            if (!ui.Yes("Исправить заявление?")) return;
            var request = app.Requests.Single(r => !r.IsResolved);
            var form = ApplicationForm.From(app);
            ui.Write("Enter сохраняет текущее значение поля в скобках.");
            FillForm(form, request);
            if (!ui.Yes("Отправить исправления?")) return;
            controller.SubmitCorrection(app.Id, request.Id, form);
        }
        else return;
        details.Show(controller.GetApplication(app.Id), offerDownload: false);
    }
}
