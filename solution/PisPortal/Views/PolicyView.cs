using PisPortal.Controllers;
using PisPortal.Models;

namespace PisPortal.Views;

public class PolicyView(Terminal ui, ApplicationController controller)
{
    public void Show(int id, int eventId)
    {
        ui.Title("Оформление полиса");
        ui.Write("Период действия должен включать день начала работы.");
        var form = new PolicyForm
        {
            PolicyType = (PolicyType)ui.Number("Тип (1 — ОМС, 2 — ДМС)", 1, 2),
            PolicyNumber = ui.Ask("Номер полиса"),
            ValidFrom = ui.Date("Действует с"),
            ValidTo = ui.Date("Действует по")
        };
        if (!ui.Yes("Выдать полис?")) throw new CancelInput();
        controller.IssuePolicy(id, eventId, form);
    }
}
