using PisPortal.Models;

namespace PisPortal.Services;

public class StatusHistoryService
{
    public StatusHistoryEntry Record(Application application, Actor actor, string comment, DateTime now)
    {
        // При коррекции системных часов порядок фиксируется по Id при равном времени.
        var previous = application.History.Max(h => (DateTime?)h.ChangedAt);
        var entry = new StatusHistoryEntry
        {
            ChangedAt = previous > now ? previous.Value : now,
            Status = application.CurrentStatus,
            ChangedByUserId = actor.User.Id,
            InitiatorType = actor.IsStaff ? "employee" : "applicant",
            Comment = comment
        };
        application.History.Add(entry);
        return entry;
    }

    public static IEnumerable<StatusHistoryEntry> ListByApplication(Application application) =>
        application.History.OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id);
}
