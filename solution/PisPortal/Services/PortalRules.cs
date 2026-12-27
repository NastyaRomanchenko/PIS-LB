using System.Text.Json;
using PisPortal.Models;

namespace PisPortal.Services;

public sealed record PortalRules
{
    public required int WorkDeadlineDays { get; init; }
    public required int OtherStayThresholdDays { get; init; }
    public required int OtherDeadlineDays { get; init; }
    public required string[] EligibleCountries { get; init; }
    public required string[] DocumentTypes { get; init; }
    public required string[] MedicalRequiredAtSubmission { get; init; }
    public required string[] InsuranceRequiredAtSubmission { get; init; }
    public required int MaxFiles { get; init; }
    public required int MaxFileMiB { get; init; }
    public required int UtcOffsetHours { get; init; }
    public int MaxFileBytes => MaxFileMiB * 1024 * 1024;

    public IReadOnlyList<string> RequiredAtSubmission(ServiceType type) =>
        type == ServiceType.Medical ? MedicalRequiredAtSubmission : InsuranceRequiredAtSubmission;

    private static readonly Lazy<PortalRules> Settings = new(Load);
    public static PortalRules Current => Settings.Value;

    private static PortalRules Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "rules.json");
        var rules = JsonSerializer.Deserialize<PortalRules>(File.ReadAllText(path));
        if (rules == null || rules.WorkDeadlineDays <= 0 || rules.OtherDeadlineDays <= 0 ||
            rules.OtherStayThresholdDays < 0 || rules.UtcOffsetHours is < -14 or > 14 ||
            rules.MaxFiles <= 0 || rules.MaxFileMiB is < 1 or > 2047 ||
            rules.EligibleCountries is not { Length: > 0 } || rules.EligibleCountries.Any(string.IsNullOrWhiteSpace) ||
            rules.DocumentTypes is not { Length: > 0 } || rules.DocumentTypes.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("Проверьте сроки, часовой пояс, списки и ограничения в rules.json.");

        foreach (var required in new[] { rules.MedicalRequiredAtSubmission, rules.InsuranceRequiredAtSubmission })
        {
            if (required == null || required.Length > rules.MaxFiles || required.Except(rules.DocumentTypes).Any())
                throw new InvalidDataException("Проверьте перечень обязательных документов в rules.json.");
        }
        return rules;
    }
}
