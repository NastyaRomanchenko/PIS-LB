using PisPortal.Controllers;

namespace PisPortal.Views;

public class LoginView(Terminal ui, ApplicationController controller)
{
    public void Show()
    {
        ui.Title("Вход");
        controller.Login(ui.Ask("Телефон"), ui.Ask("Код из СМС"));
    }
}
