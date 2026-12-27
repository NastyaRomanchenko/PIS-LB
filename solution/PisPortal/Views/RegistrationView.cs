using PisPortal.Controllers;
using PisPortal.Services;

namespace PisPortal.Views;

public class RegistrationView(Terminal ui, ApplicationController controller)
{
    public void Show()
    {
        ui.Title("Регистрация заявителя");
        var name = ui.Ask("Фамилия и имя");
        ui.Write($"Для страхования по п. 3.3 — {string.Join(", ", PortalRules.Current.EligibleCountries)}.");
        var country = ui.Ask("Гражданство (название страны)");
        var phone = ui.Ask("Телефон с кодом страны");
        controller.Register(phone, ui.Ask("Код из СМС"), name, country);
        ui.Write("Регистрация завершена.");
    }
}
