using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sadachar.Infrastructure.Data;
using Sadachar.Web.ViewModels;

namespace Sadachar.Web.Controllers;

[Authorize]
[Route("Notifications")]
public class NotificationController(ApplicationDbContext db) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var items = await db.Notifications.AsNoTracking().Where(n => n.UserId == UserId)
            .OrderByDescending(n => n.CreatedAtUtc).Select(n => new NotificationViewModel(
                n.Id, n.Type, n.Title, n.Message, n.Link, n.CreatedAtUtc, n.ReadAtUtc != null)).ToListAsync(ct);
        return View(new NotificationPageViewModel { Items = items, UnreadCount = items.Count(n => !n.IsRead) });
    }

    [HttpGet("summary")]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var items = await db.Notifications.AsNoTracking().Where(n => n.UserId == UserId)
            .OrderByDescending(n => n.CreatedAtUtc).Take(6).Select(n => new NotificationViewModel(
                n.Id, n.Type, n.Title, n.Message, n.Link, n.CreatedAtUtc, n.ReadAtUtc != null)).ToListAsync(ct);
        return Json(new { unreadCount = await db.Notifications.CountAsync(n => n.UserId == UserId && n.ReadAtUtc == null, ct), items });
    }

    [HttpPost("{id:guid}/read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(Guid id, string? returnUrl, CancellationToken ct)
    {
        var item = await db.Notifications.FirstOrDefaultAsync(n => n.Id == id && n.UserId == UserId, ct);
        if (item is null) return NotFound();
        item.ReadAtUtc ??= DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return LocalRedirect(returnUrl is not null && Url.IsLocalUrl(returnUrl) ? returnUrl : "/Notifications");
    }

    [HttpPost("read-all")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(string? returnUrl, CancellationToken ct)
    {
        var items = await db.Notifications.Where(n => n.UserId == UserId && n.ReadAtUtc == null).ToListAsync(ct);
        foreach (var item in items) item.ReadAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return LocalRedirect(returnUrl is not null && Url.IsLocalUrl(returnUrl) ? returnUrl : "/Notifications");
    }
}
