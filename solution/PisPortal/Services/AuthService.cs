using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PisPortal.Models;
using PisPortal.Repositories;

namespace PisPortal.Services;

public class PortalError(string message, int status = 400) : Exception(message)
{
    public int Status { get; } = status;
    public IReadOnlyList<string> Errors { get; } = [message];

    public PortalError(IReadOnlyList<string> errors) : this(string.Join(" ", errors)) => Errors = errors;
}

public record Actor(User User, Employee? Employee)
{
    public bool IsStaff => Employee != null;
    public string Role => Employee?.Position ?? "Заявитель";
}

public class AuthService(IUserRepository users)
{
    public const string TrainingCode = "123456";

    private static string VerifySmsCode(string? phone, string? code)
    {
        var digits = Regex.Replace(phone ?? "", @"[\s()\-]", "");
        if (digits.StartsWith('8') && digits.Length == 11) digits = "+7" + digits[1..];
        if (digits.StartsWith('7') && digits.Length == 11) digits = "+" + digits;
        if (!Regex.IsMatch(digits, @"^\+[1-9][0-9]{7,14}$"))
            throw new PortalError("Введите номер с кодом страны, например +79001234567.");
        if (code != TrainingCode) throw new PortalError("Неверный код из СМС. Попробуйте ещё раз.");
        return digits;
    }

    public User Login(string? phone, string? code) =>
        users.FindByPhone(VerifySmsCode(phone, code)) ??
        throw new PortalError("Пользователь с этим номером не найден. Зарегистрируйтесь.");

    public User Register(string? phone, string? code, string? name, string? citizenship)
    {
        var number = VerifySmsCode(phone, code);
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length is < 2 or > 120)
            throw new PortalError("Укажите имя и фамилию.");
        if (string.IsNullOrWhiteSpace(citizenship) || citizenship.Length > 80)
            throw new PortalError("Укажите гражданство.");
        if (users.FindByPhone(number) != null) throw new PortalError("Номер уже зарегистрирован. Войдите в кабинет.");
        try
        {
            return users.Save(new User
            {
                Phone = number, FullName = name.Trim(), Citizenship = citizenship.Trim(), CreatedAt = PortalClock.Now
            });
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.Sqlite.SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            throw new PortalError("Номер уже зарегистрирован.");
        }
    }

    public List<Employee> FindActiveEmployments(int userId) => users.FindActiveEmployments(userId);

    public Actor Current(int userId, int? employmentId = null)
    {
        var user = users.FindById(userId) ?? throw new PortalError("Войдите в систему заново.", 401);
        var active = FindActiveEmployments(userId);
        if (employmentId.HasValue)
        {
            var selected = active.SingleOrDefault(e => e.Id == employmentId)
                ?? throw new PortalError("Это место работы недоступно.", 403);
            return new Actor(user, selected);
        }
        if (active.Count > 1) throw new PortalError("Выберите место работы.", 403);
        if (active.Count == 0 && user.Employments.Count != 0)
            throw new PortalError("Учётная запись сотрудника отключена.", 403);
        return new Actor(user, active.SingleOrDefault());
    }
}
