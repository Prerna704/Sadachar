namespace Sadachar.Web.ViewModels;

public sealed record NotificationViewModel(Guid Id, string Type, string Title, string Message, string? Link, DateTime CreatedAtUtc, bool IsRead);
public sealed class NotificationPageViewModel
{
    public IReadOnlyList<NotificationViewModel> Items { get; init; } = [];
    public int UnreadCount { get; init; }
}
