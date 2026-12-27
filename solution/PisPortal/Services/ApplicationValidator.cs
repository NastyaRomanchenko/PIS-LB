using PisPortal.Models;

namespace PisPortal.Services;

public class ApplicationValidator(PortalRules rules)
{
    public bool IsInsuranceApplicable(string citizenship, bool hasExistingPolicy) =>
        !hasExistingPolicy && rules.EligibleCountries.Contains(citizenship, StringComparer.OrdinalIgnoreCase);

    public ValidationResult Validate(ApplicationForm form, User user, DateTime now, RequestForDocs? request = null)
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
        var required = request == null
            ? rules.RequiredAtSubmission(form.AppType)
            : request.RequiredDocType is string type ? [type] : Array.Empty<string>();
        foreach (var kind in required)
        {
            if (!form.Documents.Any(d => d.DocType == kind))
                errors.Add($"Отсутствует обязательный документ «{kind}».");
        }
        if (form.Documents.Count > rules.MaxFiles)
            errors.Add($"Максимум файлов за одну отправку — {rules.MaxFiles}.");
        foreach (var file in form.Documents.Take(rules.MaxFiles))
        {
            if (ValidateDocument(file) is string error)
                errors.Add($"«{Path.GetFileName(file.FileName)}» — {error}");
        }
        return new ValidationResult(errors);
    }

    private string? ValidateDocument(Attachment file)
    {
        if (!rules.DocumentTypes.Contains(file.DocType))
            return "выберите вид документа из списка.";
        if (file.Bytes.Length == 0 || file.Bytes.Length > rules.MaxFileBytes ||
            Path.GetFileName(file.FileName).Length is 0 or > 180)
            return $"добавьте непустой файл до {rules.MaxFileMiB} МБ с именем до 180 символов.";
        ReadOnlySpan<byte> bytes = file.Bytes;
        var valid = Path.GetExtension(file.FileName).ToLowerInvariant() switch
        {
            ".pdf" => bytes.StartsWith("%PDF-"u8),
            ".jpg" or ".jpeg" => bytes.StartsWith((ReadOnlySpan<byte>)[0xff, 0xd8, 0xff]),
            ".png" => bytes.StartsWith((ReadOnlySpan<byte>)[137, 80, 78, 71, 13, 10, 26, 10]),
            _ => false
        };
        return valid ? null : "проверьте формат вложения. Поддерживаются PDF, JPG и PNG.";
    }

    public ValidationResult ValidateCorrection(Application application, ApplicationForm form)
    {
        var old = ApplicationForm.From(application);
        if (form.AppType != application.AppType || form.OrgId != application.OrganizationId ||
            form.SubmissionKey != application.SubmissionKey)
            return new(["Услугу и организацию менять при доработке нельзя."]);
        var changed = form.AppType == ServiceType.Medical
            ? old.EntryDate != form.EntryDate || old.EntryPurpose != form.EntryPurpose ||
              old.StayDurationDays != form.StayDurationDays ||
              old.WorkAuthorizationApplicationDate != form.WorkAuthorizationApplicationDate
            : old.PlannedWorkStartAt != form.PlannedWorkStartAt || old.PlaceOfStay != form.PlaceOfStay;
        if (!changed && form.Documents.Count == 0)
            return new(["Исправьте данные или приложите запрошенные документы."]);
        return new([]);
    }
}
