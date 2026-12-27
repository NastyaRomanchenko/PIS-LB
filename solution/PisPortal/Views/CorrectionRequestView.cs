using PisPortal.Controllers;
using PisPortal.Services;

namespace PisPortal.Views;

public class CorrectionRequestView(Terminal ui, PortalRules rules, ApplicationController controller)
{
    public void Show(int id, int eventId)
    {
        ui.Title("Запрос доработки");
        var reason = ui.Ask("Что нужно исправить или приложить?");
        string? required = ui.Yes("Требуется конкретный документ?")
            ? ui.Select("Вид документа", rules.DocumentTypes, kind => kind) : null;
        controller.RequestCorrection(id, eventId, reason, required);
    }
}
