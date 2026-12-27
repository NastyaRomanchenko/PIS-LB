using PisPortal.Controllers;

namespace PisPortal.Views;

public class EmploymentView(Terminal ui, ApplicationController controller)
{
    public void Show()
    {
        var jobs = controller.FindActiveEmployments();
        var job = jobs.Count > 1
            ? ui.Select("Выберите место работы", jobs,
                e => $"{e.Position} — {e.Organization.Name}, {e.Organization.ServiceArea}")
            : jobs.SingleOrDefault();
        controller.SelectEmployment(job?.Id);
    }
}
