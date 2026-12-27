using PisPortal.Controllers;
using PisPortal.Models;

namespace PisPortal.Views;

public class MedicalResultView(Terminal ui, ApplicationController controller)
{
    public void Show(int id, int eventId)
    {
        ui.Title("Медицинское заключение");
        ui.Write("1 — не выявлено, 2 — выявлено");
        var form = new MedicalForm
        {
            NoDrugAddiction = ui.Number("Заболевание наркоманией", 1, 2) == 1,
            NoInfectiousDiseasesDangerousToOthers =
                ui.Number("Инфекции, представляющие опасность для окружающих", 1, 2) == 1,
            NoHiv = ui.Number("ВИЧ-инфекция", 1, 2) == 1,
            Comments = ui.Ask("Комментарий врача", optional: true)
        };
        if (!ui.Yes("Выдать заключение?")) throw new CancelInput();
        controller.PublishMedicalResult(id, eventId, form);
    }
}
