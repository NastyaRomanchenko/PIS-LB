namespace PisPortal.Models;

public static class Display
{
    public static string Title(this ServiceType type) => type == ServiceType.Medical
        ? "Медицинское освидетельствование" : "Медицинское страхование";

    public static string Icon(this ServiceType type) =>
        type == ServiceType.Medical ? "heart-pulse" : "shield-check";

    public static string Label(this ApplicationStatus status) => status switch
    {
        ApplicationStatus.Submitted => "Подано",
        ApplicationStatus.NeedsCorrection => "На доработке",
        ApplicationStatus.Completed => "Завершено",
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    public static string Finding(bool absent) => absent ? "Не выявлено" : "Выявлено";
}
