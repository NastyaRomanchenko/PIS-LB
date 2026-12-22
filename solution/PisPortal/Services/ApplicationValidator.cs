using PisPortal.Models;

namespace PisPortal.Services;

public class ApplicationValidator
{
    public static readonly string[] EligibleCountries =
    [
        "Азербайджан", "Таджикистан", "Узбекистан", "Молдова",
        "Украина", "Киргизия", "Казахстан", "Армения"
    ];

    public bool IsInsuranceApplicable(string citizenship, bool hasExistingPolicy) =>
        !hasExistingPolicy && EligibleCountries.Contains(citizenship, StringComparer.OrdinalIgnoreCase);

    public List<string> Validate(ApplicationForm form, User user, DateTime now)
    {
        var errors = new List<string>();
        if (form.SubmissionKey == Guid.Empty || !Enum.IsDefined(form.AppType))
            errors.Add("Обновите форму и выберите услугу.");
        if (form.OrgId <= 0) errors.Add("Выберите организацию.");
        if (form.AppType == ServiceType.Medical)
        {
            if (form.EntryDate is not DateOnly entry || entry > DateOnly.FromDateTime(now))
                errors.Add("Укажите дату въезда не позднее сегодняшнего дня.");
            if (form.EntryPurpose is not EntryPurpose purpose || !Enum.IsDefined(purpose))
                errors.Add("Выберите цель въезда.");
            if (form.StayDurationDays is null or < 1)
                errors.Add("Укажите положительное число дней пребывания.");
            if (form.WorkAuthorizationApplicationDate is DateOnly date &&
                (form.EntryPurpose != EntryPurpose.Work || date < form.EntryDate || date > DateOnly.FromDateTime(now)))
                errors.Add("Дата обращения за патентом или разрешением допустима с даты въезда по сегодняшний день при трудовой цели.");
        }
        else if (form.AppType == ServiceType.Insurance)
        {
            if (string.IsNullOrWhiteSpace(form.PlaceOfStay)) errors.Add("Укажите место пребывания.");
            if (form.HasExistingPolicy is not bool existing)
                errors.Add("Укажите, есть ли у вас действующий полис.");
            else if (!IsInsuranceApplicable(user.Citizenship, existing))
                errors.Add(existing ? "При действующем полисе услуга по п. 3.3 не применяется."
                    : "Ваше гражданство не входит в перечень п. 3.3.");
            if (!form.PlannedWorkStartAt.HasValue || form.PlannedWorkStartAt <= now)
                errors.Add("Укажите будущие дату и время начала работы. Полис нужно оформить до этого момента.");
        }
        if (form.Documents.Count > 3) errors.Add("Можно добавить до трёх файлов за одну отправку.");
        foreach (var file in form.Documents.Take(3))
        {
            if (ValidateDocument(file) is string error)
                errors.Add($"«{Path.GetFileName(file.FileName)}» — {error}");
        }
        return errors;
    }

    private static string? ValidateDocument(IFormFile file)
    {
        if (file.Length is 0 or > 5242880 || Path.GetFileName(file.FileName).Length > 180)
            return "добавьте непустой файл до 5 МБ с именем до 180 символов.";
        using var stream = file.OpenReadStream();
        Span<byte> header = stackalloc byte[8];
        var bytes = header[..stream.ReadAtLeast(header, 8, throwOnEndOfStream: false)];
        var valid = Path.GetExtension(file.FileName).ToLowerInvariant() switch
        {
            ".pdf" => bytes.StartsWith("%PDF-"u8),
            ".jpg" or ".jpeg" => bytes.StartsWith((ReadOnlySpan<byte>)[0xff, 0xd8, 0xff]),
            ".png" => bytes.SequenceEqual((ReadOnlySpan<byte>)[137, 80, 78, 71, 13, 10, 26, 10]),
            _ => false
        };
        return valid ? null : "проверьте формат вложения. Поддерживаются PDF, JPG и PNG.";
    }

    public void ValidateCorrection(Application application, ApplicationForm form)
    {
        var old = ApplicationForm.From(application);
        if (form.AppType != application.AppType || form.OrgId != application.OrganizationId ||
            form.SubmissionKey != application.SubmissionKey)
            throw new PortalError("Услугу и организацию менять при доработке нельзя.");
        var changed = form.AppType == ServiceType.Medical
            ? old.EntryDate != form.EntryDate || old.EntryPurpose != form.EntryPurpose ||
              old.StayDurationDays != form.StayDurationDays ||
              old.WorkAuthorizationApplicationDate != form.WorkAuthorizationApplicationDate
            : old.PlannedWorkStartAt != form.PlannedWorkStartAt || old.PlaceOfStay != form.PlaceOfStay;
        if (!changed && form.Documents.Count == 0)
            throw new PortalError("Исправьте данные или приложите запрошенные документы.");
    }
}
