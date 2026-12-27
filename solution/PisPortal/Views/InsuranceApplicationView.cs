using PisPortal.Models;
using PisPortal.Services;

namespace PisPortal.Views;

public class InsuranceApplicationView(Terminal ui, PortalRules rules)
{
    public void Fill(ApplicationForm form)
    {
        ui.Write($"Место пребывания — {form.PlaceOfStay}. Полис оформляется до начала работы.");
        ui.Write($"Страны по п. 3.3 — {string.Join(", ", rules.EligibleCountries)}.");
        form.HasExistingPolicy = ui.Number("Есть действующий полис ОМС или ДМС? (1 — да, 2 — нет)",
            1, 2, form.HasExistingPolicy switch { true => 1, false => 2, null => null }) == 1;
        form.PlannedWorkStartAt = ui.Moment($"Начало работы, UTC{rules.UtcOffsetHours:+0;-0;0}", form.PlannedWorkStartAt);
    }
}
