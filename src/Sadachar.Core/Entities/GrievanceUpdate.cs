using Sadachar.Core.Enums;
using System.ComponentModel.DataAnnotations;

namespace Sadachar.Core.Entities;

public class GrievanceUpdate
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    public Guid TicketId { get; set; }

    public virtual GrievanceTicket Ticket { get; set; } = null!;

    public TicketStatus Status { get; set; }

    [Required]
    [MaxLength(2000)]
    public string Message { get; set; } = string.Empty;

    [Required]
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public string? ActorUserId { get; set; }

    public virtual ApplicationUser? Actor { get; set; }

    public DateTime? StudentViewedAtUtc { get; set; }
}
