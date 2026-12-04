using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sadachar.Core.Entities;
using Sadachar.Core.Enums;
using Sadachar.Core.Interfaces;
using Sadachar.Web.DTOs;
using Sadachar.Web.Services;

namespace Sadachar.Web.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class GovernanceController : ControllerBase
{
    private const int MaxAttachmentBytes = 10 * 1024 * 1024;
    private const int MaxAttachmentCount = 5;
    private const int MaxTotalAttachmentBytes = MaxAttachmentBytes * MaxAttachmentCount;
    private static readonly HashSet<string> AllowedAttachmentExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".pdf", ".png", ".jpg", ".jpeg", ".doc", ".docx", ".txt" };

    private readonly IGrievanceRepository _grievanceRepository;
    private readonly ISlaEscalationService _slaEscalationService;
    private readonly IWebHostEnvironment _environment;
    private readonly NotificationService _notifications;

    public GovernanceController(
        IGrievanceRepository grievanceRepository,
        ISlaEscalationService slaEscalationService,
        IWebHostEnvironment environment,
        NotificationService notifications)
    {
        _grievanceRepository = grievanceRepository;
        _slaEscalationService = slaEscalationService;
        _environment = environment;
        _notifications = notifications;
    }

    // Kept for existing clients. New clients use the multipart endpoint below.
    [HttpPost("grievance")]
    [Authorize(Roles = "Student,Teacher")]
    [ProducesResponseType(typeof(GrievanceResponseDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateGrievanceTicket([FromBody] GrievanceCreateDto request, CancellationToken cancellationToken)
    {
        var studentId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(studentId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request.IssueDescription) || request.IssueDescription.Length > 4000)
            return BadRequest(new { Message = "Enter a description of 1 to 4,000 characters." });

        var subject = string.IsNullOrWhiteSpace(request.Subject)
            ? request.IssueDescription.Trim().Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Support request"
            : request.Subject.Trim();
        if (subject.Length > 200) return BadRequest(new { Message = "The subject must be 200 characters or fewer." });
        var category = NormalizeCategory(request.Category);
        if (category is null) return BadRequest(new { Message = "Choose a valid grievance category." });

        var ticket = await CreateTicketAsync(studentId, subject, category, request.IssueDescription.Trim(), [], cancellationToken);
        return CreatedAtAction(nameof(GetTicketById), new { ticketId = ticket.TicketId }, ToResponse(ticket, DateTime.UtcNow, studentId));
    }

    [HttpPost("grievance/submit")]
    [Authorize(Roles = "Student,Teacher")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxTotalAttachmentBytes + 256 * 1024)]
    [ProducesResponseType(typeof(GrievanceResponseDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> SubmitGrievance([FromForm] GrievanceSubmitForm request, CancellationToken cancellationToken)
    {
        var studentId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(studentId)) return Unauthorized();
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var category = NormalizeCategory(request.Category);
        if (category is null) return BadRequest(new { Message = "Choose a valid grievance category." });
        var files = (request.Attachments ?? []).Where(file => file.Length > 0).ToList();
        if (files.Count > MaxAttachmentCount) return BadRequest(new { Message = $"Attach no more than {MaxAttachmentCount} files." });
        if (files.Sum(file => file.Length) > MaxTotalAttachmentBytes || files.Any(file => file.Length > MaxAttachmentBytes))
            return BadRequest(new { Message = "Each attachment must be 10 MB or smaller, with a combined limit of 50 MB." });
        if (files.Any(file => !AllowedAttachmentExtensions.Contains(Path.GetExtension(file.FileName))))
            return BadRequest(new { Message = "Attachments must be PDF, PNG, JPG, DOC, DOCX, or TXT files." });
        if (files.Any(file => Path.GetFileName(file.FileName).Length > 260))
            return BadRequest(new { Message = "Attachment file names must be 260 characters or fewer." });

        var ticket = await CreateTicketAsync(studentId, request.Subject.Trim(), category, request.IssueDescription.Trim(), files, cancellationToken);
        return CreatedAtAction(nameof(GetTicketById), new { ticketId = ticket.TicketId }, ToResponse(ticket, DateTime.UtcNow, studentId));
    }

    private async Task<GrievanceTicket> CreateTicketAsync(
        string studentId,
        string subject,
        string category,
        string description,
        IReadOnlyList<IFormFile> files,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var ticket = new GrievanceTicket
        {
            StudentId = studentId,
            Subject = subject,
            Category = category,
            IssueDescription = description,
            Status = TicketStatus.Open,
            CreatedAt = now,
            SLAExpiryDateTime = now.AddHours(72)
        };
        ticket.Updates.Add(new GrievanceUpdate
        {
            Status = TicketStatus.Open,
            Message = "Your grievance was submitted. The 72-hour resolution window has started.",
            CreatedAtUtc = now,
            ActorUserId = studentId,
            StudentViewedAtUtc = now
        });

        var attachmentDirectory = GetAttachmentDirectory();
        Directory.CreateDirectory(attachmentDirectory);
        var storedPaths = new List<string>();
        try
        {
            foreach (var file in files)
            {
                var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
                var storageKey = $"{Guid.NewGuid():N}{extension}";
                var storedPath = Path.Combine(attachmentDirectory, storageKey);
                storedPaths.Add(storedPath);
                await using (var stream = System.IO.File.Create(storedPath))
                    await file.CopyToAsync(stream, cancellationToken);
                ticket.Attachments.Add(new GrievanceAttachment
                {
                    OriginalFileName = Path.GetFileName(file.FileName),
                    StorageKey = storageKey,
                    ContentType = file.ContentType is { Length: > 0 and <= 120 } ? file.ContentType : "application/octet-stream",
                    SizeBytes = file.Length,
                    UploadedByUserId = studentId,
                    CreatedAtUtc = now
                });
            }

            return await _grievanceRepository.CreateTicketAsync(ticket, cancellationToken);
        }
        catch
        {
            foreach (var storedPath in storedPaths)
                if (System.IO.File.Exists(storedPath)) System.IO.File.Delete(storedPath);
            throw;
        }
    }

    [HttpGet("grievance/{ticketId:guid}")]
    [ProducesResponseType(typeof(GrievanceResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTicketById(Guid ticketId, CancellationToken cancellationToken)
    {
        var ticket = await _grievanceRepository.GetTicketByIdAsync(ticketId, cancellationToken);
        if (ticket is null) return NotFound(new { Message = "The grievance ticket was not found." });
        if (!CanViewTicket(ticket)) return Forbid();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var now = DateTime.UtcNow;
        if (IsActive(ticket.Status) && ticket.Status != TicketStatus.Escalated && now >= ticket.CreatedAt.AddHours(72))
        {
            ticket.Status = TicketStatus.Escalated;
            ticket.EscalatedAt = now;
            ticket.Updates.Add(new GrievanceUpdate
            {
                Status = ticket.Status,
                Message = "The 72-hour SLA passed before resolution. The ticket has been escalated for review.",
                CreatedAtUtc = now
            });
            await _grievanceRepository.UpdateTicketAsync(ticket, cancellationToken);
        }
        return Ok(ToResponse(ticket, now, userId));
    }

    [HttpGet("grievances")]
    [Authorize(Roles = "Student,Teacher,Admin,Admin")]
    [ProducesResponseType(typeof(IEnumerable<GrievanceResponseDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllGrievances(CancellationToken cancellationToken)
    {
        var currentUtc = DateTime.UtcNow;
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        IEnumerable<GrievanceTicket> tickets;
        if (User.IsInRole(nameof(UserRole.Admin)) || User.IsInRole(nameof(UserRole.Admin)))
            tickets = await _grievanceRepository.GetAllTicketsAsync(cancellationToken);
        else if (string.IsNullOrWhiteSpace(userId))
            tickets = Enumerable.Empty<GrievanceTicket>();
        else
            tickets = await _grievanceRepository.GetTicketsForStudentAsync(userId, cancellationToken);
        return Ok(tickets.Select(ticket => ToResponse(ticket, currentUtc, userId)));
    }

    [HttpPost("grievance/{ticketId:guid}/updates/read")]
    [Authorize(Roles = "Student,Teacher")]
    public async Task<IActionResult> MarkUpdatesSeen(Guid ticketId, CancellationToken cancellationToken)
    {
        var studentId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(studentId)) return Unauthorized();
        var ticket = await _grievanceRepository.GetTicketByIdAsync(ticketId, cancellationToken);
        if (ticket is null) return NotFound();
        if (ticket.StudentId != studentId) return Forbid();
        await _grievanceRepository.MarkUpdatesSeenAsync(ticketId, studentId, DateTime.UtcNow, cancellationToken);
        return NoContent();
    }

    [HttpGet("grievance/{ticketId:guid}/attachments/{attachmentId:guid}")]
    public async Task<IActionResult> DownloadAttachment(Guid ticketId, Guid attachmentId, CancellationToken cancellationToken)
    {
        var ticket = await _grievanceRepository.GetTicketByIdAsync(ticketId, cancellationToken);
        if (ticket is null) return NotFound();
        if (!CanViewTicket(ticket)) return Forbid();
        var attachment = ticket.Attachments.FirstOrDefault(file => file.Id == attachmentId);
        if (attachment is null) return NotFound();
        var path = Path.GetFullPath(Path.Combine(GetAttachmentDirectory(), attachment.StorageKey));
        if (!path.StartsWith(GetAttachmentDirectory() + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(path))
            return NotFound();
        return PhysicalFile(path, "application/octet-stream", attachment.OriginalFileName, enableRangeProcessing: false);
    }

    public record GrievanceStatusUpdate(TicketStatus Status, string? ResolutionNotes, string? Message = null);

    [HttpPut("grievance/{ticketId:guid}/status")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateGrievanceStatus(Guid ticketId, [FromBody] GrievanceStatusUpdate request, CancellationToken cancellationToken)
    {
        if (request.Status is not (TicketStatus.Open or TicketStatus.UnderReview or TicketStatus.InProgress or TicketStatus.Resolved or TicketStatus.Rejected)
            || request.ResolutionNotes?.Length > 2000 || request.Message?.Length > 2000)
            return BadRequest(new { Message = "Choose a valid status and keep the response under 2,000 characters." });

        var ticket = await _grievanceRepository.GetTicketByIdAsync(ticketId, cancellationToken);
        if (ticket is null) return NotFound();
        var now = DateTime.UtcNow;
        ticket.Status = request.Status;
        ticket.ResolvedAt = request.Status == TicketStatus.Resolved ? now : null;
        ticket.ResolutionNotes = request.Status is TicketStatus.Resolved or TicketStatus.Rejected
            ? (string.IsNullOrWhiteSpace(request.ResolutionNotes) ? null : request.ResolutionNotes.Trim())
            : null;
        var message = !string.IsNullOrWhiteSpace(request.Message) ? request.Message.Trim()
            : !string.IsNullOrWhiteSpace(request.ResolutionNotes) ? request.ResolutionNotes.Trim()
            : $"Ticket status updated to {GetStatusLabel(request.Status)}.";
        ticket.Updates.Add(new GrievanceUpdate
        {
            Status = request.Status,
            Message = message,
            CreatedAtUtc = now,
            ActorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
        });
        await _grievanceRepository.UpdateTicketAsync(ticket, cancellationToken);
        await _notifications.NotifyUsersAsync([ticket.StudentId], "grievance", "Grievance status updated", $"Your grievance \"{ticket.Subject}\" is now {GetStatusLabel(request.Status)}.", "/#screen-support", "grievance", $"{ticket.TicketId}:{now.Ticks}", cancellationToken);
        // The repository and notification service share the request scope; persist the notification explicitly.
        var notificationDb = HttpContext.RequestServices.GetRequiredService<Sadachar.Infrastructure.Data.ApplicationDbContext>();
        await notificationDb.SaveChangesAsync(cancellationToken);
        return Ok(ToResponse(ticket, now, User.FindFirstValue(ClaimTypes.NameIdentifier)));
    }

    [HttpPost("grievance/trigger-sla-check")]
    [Authorize(Roles = "Admin,Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> TriggerSlaCheck(CancellationToken cancellationToken)
    {
        var escalatedCount = await _slaEscalationService.EvaluateAndEscalateOverdueTicketsAsync(cancellationToken);
        return Ok(new
        {
            Message = "Statutory 72-hour SLA verification executed successfully.",
            TicketsEscalated = escalatedCount,
            ProcessedAtUtc = DateTime.UtcNow
        });
    }

    private bool CanViewTicket(GrievanceTicket ticket) =>
        User.IsInRole(nameof(UserRole.Admin))
        || User.IsInRole(nameof(UserRole.Admin))
        || ticket.StudentId == User.FindFirstValue(ClaimTypes.NameIdentifier);

    private string GetAttachmentDirectory() => Path.Combine(_environment.ContentRootPath, "App_Data", "grievance-attachments");

    private static string? NormalizeCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category) || category.Length > 100) return null;
        var normalized = category.Trim();
        var allowed = new[] { "Digital access", "Learning materials", "Campus access", "Assistive technology", "Harassment or conduct", "Other" };
        return allowed.FirstOrDefault(item => string.Equals(item, normalized, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsActive(TicketStatus status) => status is not (TicketStatus.Resolved or TicketStatus.Rejected);

    private static string GetStatusLabel(TicketStatus status) => status switch
    {
        TicketStatus.Open => "Submitted",
        TicketStatus.UnderReview or TicketStatus.Escalated => "Under Review",
        TicketStatus.InProgress => "In Progress",
        TicketStatus.Resolved => "Resolved",
        TicketStatus.Rejected => "Rejected",
        _ => "Submitted"
    };

    private static GrievanceResponseDto ToResponse(GrievanceTicket ticket, DateTime nowUtc, string? viewerId)
    {
        var updates = ticket.Updates.OrderBy(update => update.CreatedAtUtc).Select(update => new GrievanceUpdateDto(
            update.Id,
            (int)update.Status,
            GetStatusLabel(update.Status),
            update.Message,
            update.CreatedAtUtc,
            update.Actor?.FullName ?? (update.ActorUserId is null ? "Sadaachar support" : null),
            ticket.StudentId == viewerId && update.StudentViewedAtUtc is null)).ToList();
        var attachments = ticket.Attachments.OrderBy(attachment => attachment.CreatedAtUtc).Select(attachment => new GrievanceAttachmentDto(
            attachment.Id,
            attachment.OriginalFileName,
            attachment.ContentType,
            attachment.SizeBytes,
            attachment.CreatedAtUtc,
            $"/api/governance/grievance/{ticket.TicketId}/attachments/{attachment.Id}")).ToList();
        return new GrievanceResponseDto(
            ticket.TicketId,
            ticket.StudentId,
            ticket.IssueDescription,
            ticket.Status,
            ticket.CreatedAt,
            ticket.CreatedAt.AddHours(72),
            IsActive(ticket.Status) && nowUtc >= ticket.CreatedAt.AddHours(72),
            ticket.EscalatedAt,
            ticket.Subject,
            ticket.Category,
            GetStatusLabel(ticket.Status),
            ticket.ResolvedAt,
            ticket.ResolutionNotes,
            attachments,
            updates,
            nowUtc);
    }
}
