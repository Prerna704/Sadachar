using System.ComponentModel.DataAnnotations;

namespace Sadachar.Core.Entities;

public class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required, MaxLength(450)] public string UserId { get; set; } = string.Empty;
    [Required, MaxLength(40)] public string Type { get; set; } = string.Empty;
    [Required, MaxLength(180)] public string Title { get; set; } = string.Empty;
    [Required, MaxLength(2000)] public string Message { get; set; } = string.Empty;
    [MaxLength(500)] public string? Link { get; set; }
    [Required, MaxLength(100)] public string SourceType { get; set; } = string.Empty;
    [Required, MaxLength(100)] public string SourceId { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAtUtc { get; set; }
}
