using PisPortal.Models;

namespace PisPortal.Services;

// Обе территории обслуживания в справочнике работают по времени Екатеринбурга.
public static class PortalClock
{
    public static DateTime Now => DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(5)).DateTime;
    public static DateOnly Today => DateOnly.FromDateTime(Now);
}

public record DeadlineInfo(string? ApplicableItem, string? Alternative, DateOnly? DueDate, bool Overdue)
{
    public string Summary => DueDate is null ? "Контрольный срок по пп. 3.1–3.2 не установлен." :
        $"П. {ApplicableItem} · {Alternative}. Контрольная дата {DueDate:dd.MM.yyyy}." +
        (Overdue ? " Срок пропущен, заявление принято." : "");
}

public class DeadlineService
{
    public DeadlineInfo DetermineApplicableItem(DateOnly entryDate, EntryPurpose purpose,
        int stayDurationDays, DateOnly? workAuthorizationApplicationDate, DateOnly submittedOn)
    {
        if (purpose == EntryPurpose.Work && workAuthorizationApplicationDate is DateOnly date)
            return new("3.1", "Обращение за патентом или разрешением на работу", date, submittedOn > date);

        if (purpose == EntryPurpose.Other && stayDurationDays <= 90)
            return new(null, null, null, false);

        var work = purpose == EntryPurpose.Work;
        var due = entryDate.AddDays(work ? 30 : 90);
        return new(work ? "3.1" : "3.2", work ? "30 дней со дня въезда" : "90 дней со дня въезда",
            due, submittedOn > due);
    }

    public DeadlineInfo ForApplication(Application application, DateOnly submittedOn) =>
        DetermineApplicableItem(application.EntryDate!.Value, application.EntryPurpose!.Value,
            application.StayDurationDays!.Value, application.WorkAuthorizationApplicationDate, submittedOn);

    public bool IsMedicalResultLate(DateOnly issueDate, DeadlineInfo deadline) => issueDate > deadline.DueDate;
    public bool IsPolicyIssuedBeforeWork(DateTime issuedAt, DateTime plannedWorkStartAt) => issuedAt < plannedWorkStartAt;
}
