using PisPortal.Controllers;
using PisPortal.Models;

namespace PisPortal.Views;

public class ApplicationListView(Terminal ui, ApplicationController controller)
{
    public Application? Choose()
    {
        ui.Title("Заявления и ранее оказанные услуги");
        ui.Write("1. Все    2. Подано    3. На доработке    4. Завершено    0. Назад");
        var selection = ui.Number("Фильтр", 0, 4);
        if (selection == 0) return null;
        ApplicationStatus? filter = selection switch
        {
            2 => ApplicationStatus.Submitted,
            3 => ApplicationStatus.NeedsCorrection,
            4 => ApplicationStatus.Completed,
            _ => null
        };
        var items = controller.ListApplications(filter).Items;
        if (items.Count == 0)
        {
            ui.Write("По этому фильтру заявлений нет.");
            return null;
        }
        foreach (var app in items)
        {
            ui.Write($"№ {app.Id}  {app.CreatedAt:dd.MM.yyyy}  {app.CurrentStatus.Label()} — {app.AppType.Title()}");
            ui.Write($"    {app.Applicant.FullName} — {app.Organization.Name}");
        }
        while (true)
        {
            int id = ui.Number("Номер заявления или 0 для возврата", 0);
            if (id == 0) return null;
            var item = items.SingleOrDefault(a => a.Id == id);
            if (item != null) return item;
            ui.Write("Выберите номер из списка.");
        }
    }
}
