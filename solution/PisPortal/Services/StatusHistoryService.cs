using PisPortal.Models;

namespace PisPortal.Services;

public class StatusHistoryService
{
    public void Record(Application application, Actor actor, string comment, DateTime now)
    {
        // При коррекции системных часов порядок фиксируется по Id при равном времени.
        var previous = application.History.Max(h => (DateTime?)h.ChangedAt);
        application.History.Add(new StatusHistoryEntry
        {
            ChangedAt = previous > now ? previous.Value : now,
            Status = application.CurrentStatus,
            ChangedByUserId = actor.User.Id,
            InitiatorType = actor.IsStaff ? "employee" : "applicant",
            Comment = comment
        });
    }

    public static IEnumerable<StatusHistoryEntry> ListByApplication(Application application) =>
        application.History.OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id);
}
