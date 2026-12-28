using PisPortal.Controllers;
using PisPortal.Models;
using PisPortal.Services;

namespace PisPortal.Views;

public class InsuranceApplicationView(Terminal ui, PortalRules rules, ApplicationController controller)
{
    public void Fill(ApplicationForm form, bool isCorrection)
    {
        if (isCorrection)
        {
            var cities = controller.ListServiceAreas();
            var current = cities.FindIndex(city => city == form.PlaceOfStay);
            form.PlaceOfStay = ui.Select("Место пребывания", cities, city => city,
                current >= 0 ? current + 1 : null);
            controller.CheckOrganization(form);
        }

        ui.Write($"Место пребывания — {form.PlaceOfStay}. Полис оформляется до начала работы.");
        ui.Write($"Страны по п. 3.3 — {string.Join(", ", rules.EligibleCountries)}.");
        form.HasExistingPolicy = ui.Number("Есть действующий полис ОМС или ДМС? (1 — да, 2 — нет)",
            1, 2, form.HasExistingPolicy switch { true => 1, false => 2, null => null }) == 1;
        form.PlannedWorkStartAt = ui.Moment($"Начало работы, UTC{rules.UtcOffsetHours:+0;-0;0}", form.PlannedWorkStartAt);
    }
}
