using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using PisPortal.Services;

namespace PisPortal.Controllers;

public class AuthController(AuthService auth) : Controller
{
    [HttpGet("/login")]
    [HttpGet("/register")]
    public IActionResult Login()
    {
        if (User.Identity?.IsAuthenticated == true) return Redirect("/");
        return View(Request.Path == "/register");
    }

    [HttpPost("/login")]
    [HttpPost("/register")]
    public async Task<IActionResult> SignInByPhone(string? phone, string? code, string? fullName, string? citizenship)
    {
        try
        {
            var user = Request.Path == "/register"
                ? auth.Register(phone, code, fullName, citizenship)
                : auth.Login(phone, code);
            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())],
                CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
            return Redirect("/");
        }
        catch (PortalError error)
        {
            Response.StatusCode = error.Status;
            ViewData["Error"] = error.Message;
            return View("Login", Request.Path == "/register");
        }
    }

    [HttpPost("/logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return Redirect("/login");
    }
}
