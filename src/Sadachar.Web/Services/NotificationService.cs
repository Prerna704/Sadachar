using Microsoft.EntityFrameworkCore;
using Sadachar.Core.Entities;
using Sadachar.Infrastructure.Data;

namespace Sadachar.Web.Services;

public sealed class NotificationService(ApplicationDbContext db)
{
    public async Task NotifyUsersAsync(IEnumerable<string> userIds, string type, string title, string message,
        string? link, string sourceType, string sourceId, CancellationToken ct)
    {
        var ids = userIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToArray();
        if (ids.Length == 0) return;
        var existing = await db.Notifications.Where(n => ids.Contains(n.UserId) && n.SourceType == sourceType && n.SourceId == sourceId)
            .Select(n => n.UserId).ToListAsync(ct);
        foreach (var userId in ids.Except(existing))
            db.Notifications.Add(new Notification { UserId = userId, Type = type, Title = title, Message = message,
                Link = link, SourceType = sourceType, SourceId = sourceId });
    }

    public async Task NotifyStudentsAsync(string type, string title, string message, string? link,
        string sourceType, string sourceId, Guid? courseId, CancellationToken ct)
    {
        var students = db.Users.Where(u => u.IsActive && u.Role == Sadachar.Core.Enums.UserRole.Student);
        if (courseId.HasValue)
            students = students.Where(u => db.Enrollments.Any(e => e.UserId == u.Id && e.CourseId == courseId.Value));
        await NotifyUsersAsync(await students.Select(u => u.Id).ToListAsync(ct), type, title, message, link, sourceType, sourceId, ct);
    }
}
