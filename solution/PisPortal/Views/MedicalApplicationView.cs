using PisPortal.Models;
using PisPortal.Services;

namespace PisPortal.Views;

public class MedicalApplicationView(Terminal ui, PortalRules rules)
{
    public void Fill(ApplicationForm form)
    {
        ui.Write($"Работа — {rules.WorkDeadlineDays} дн. со въезда или день обращения за патентом / разрешением.");
        ui.Write($"Иная цель при пребывании свыше {rules.OtherStayThresholdDays} суток — {rules.OtherDeadlineDays} дн. со въезда.");
        form.EntryPurpose = (EntryPurpose)ui.Number("Цель въезда (1 — работа, 2 — иная)", 1, 2, (int?)form.EntryPurpose);
        form.EntryDate = ui.Date("Дата въезда", form.EntryDate);
        form.StayDurationDays = ui.Number("Срок пребывания в сутках", 1, current: form.StayDurationDays);
        form.WorkAuthorizationApplicationDate = form.EntryPurpose == EntryPurpose.Work
            ? ui.Date("Обращение за патентом или разрешением на работу", form.WorkAuthorizationApplicationDate, true)
            : null;
    }
}
