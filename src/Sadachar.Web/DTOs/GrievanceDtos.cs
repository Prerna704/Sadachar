using Sadachar.Core.Enums;
using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace Sadachar.Web.DTOs;

public record GrievanceCreateDto(
    [Required][MaxLength(4000)] string IssueDescription,
    [MaxLength(200)] string? Subject = null,
    [MaxLength(100)] string? Category = null
);

public sealed class GrievanceSubmitForm
{
    [Required, StringLength(200, MinimumLength = 3)]
    public string Subject { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string Category { get; set; } = string.Empty;

    [Required, StringLength(4000, MinimumLength = 10)]
    public string IssueDescription { get; set; } = string.Empty;

    public List<IFormFile> Attachments { get; set; } = [];
}

public record GrievanceAttachmentDto(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    DateTime CreatedAtUtc,
    string DownloadUrl
);

public record GrievanceUpdateDto(
    Guid Id,
    int Status,
    string StatusLabel,
    string Message,
    DateTime CreatedAtUtc,
    string? ActorName,
    bool IsUnread
);

public record GrievanceResponseDto(
    Guid TicketId,
    string StudentId,
    string IssueDescription,
    TicketStatus Status,
    DateTime CreatedAt,
    DateTime SLAExpiryDateTime,
    bool IsSlaBreached,
    DateTime? EscalatedAt,
    string Subject,
    string Category,
    string StatusLabel,
    DateTime? ResolvedAt,
    string? ResolutionNotes,
    IReadOnlyList<GrievanceAttachmentDto> Attachments,
    IReadOnlyList<GrievanceUpdateDto> Updates,
    DateTime ServerTimeUtc
);
