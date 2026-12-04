using Microsoft.EntityFrameworkCore;
using Sadachar.Core.Entities;
using Sadachar.Core.Enums;
using Sadachar.Core.Interfaces;
using Sadachar.Infrastructure.Data;

namespace Sadachar.Infrastructure.Repositories;

public class GrievanceRepository : IGrievanceRepository
{
    private readonly ApplicationDbContext _context;

    public GrievanceRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<GrievanceTicket> CreateTicketAsync(GrievanceTicket ticket, CancellationToken cancellationToken = default)
    {
        await _context.GrievanceTickets.AddAsync(ticket, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return ticket;
    }

    public async Task<GrievanceTicket?> GetTicketByIdAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        return await _context.GrievanceTickets
            .Include(t => t.Student)
            .Include(t => t.Attachments)
            .Include(t => t.Updates).ThenInclude(update => update.Actor)
            .FirstOrDefaultAsync(t => t.TicketId == ticketId, cancellationToken);
    }

    public async Task<IEnumerable<GrievanceTicket>> GetAllTicketsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.GrievanceTickets
            .Include(t => t.Student)
            .Include(t => t.Attachments)
            .Include(t => t.Updates).ThenInclude(update => update.Actor)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<GrievanceTicket>> GetTicketsForStudentAsync(string studentId, CancellationToken cancellationToken = default)
    {
        return await _context.GrievanceTickets.AsNoTracking()
            .Where(ticket => ticket.StudentId == studentId)
            .Include(ticket => ticket.Attachments)
            .Include(ticket => ticket.Updates).ThenInclude(update => update.Actor)
            .OrderByDescending(ticket => ticket.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task MarkUpdatesSeenAsync(Guid ticketId, string studentId, DateTime viewedAtUtc, CancellationToken cancellationToken = default)
    {
        var updates = await _context.GrievanceUpdates
            .Where(update => update.TicketId == ticketId
                && update.Ticket.StudentId == studentId
                && update.StudentViewedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var update in updates) update.StudentViewedAtUtc = viewedAtUtc;
        if (updates.Count > 0) await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IEnumerable<GrievanceTicket>> GetOverdueTicketsAsync(DateTime checkTimeUtc, CancellationToken cancellationToken = default)
    {
        return await _context.GrievanceTickets
            .Where(t => (t.Status == TicketStatus.Open || t.Status == TicketStatus.InProgress || t.Status == TicketStatus.UnderReview)
                     && t.CreatedAt <= checkTimeUtc.AddHours(-72))
            .ToListAsync(cancellationToken);
    }

    public async Task UpdateTicketAsync(GrievanceTicket ticket, CancellationToken cancellationToken = default)
    {
        if (_context.Entry(ticket).State == EntityState.Detached)
            _context.GrievanceTickets.Update(ticket);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> BatchEscalateTicketsAsync(IEnumerable<Guid> ticketIds, DateTime escalationTimestampUtc, CancellationToken cancellationToken = default)
    {
        var ticketsToUpdate = await _context.GrievanceTickets
            .Where(t => ticketIds.Contains(t.TicketId))
            .ToListAsync(cancellationToken);

        foreach (var ticket in ticketsToUpdate)
        {
            ticket.Status = TicketStatus.Escalated;
            ticket.EscalatedAt = escalationTimestampUtc;
            ticket.Updates.Add(new GrievanceUpdate
            {
                TicketId = ticket.TicketId,
                Status = ticket.Status,
                Message = "The 72-hour SLA passed before resolution. The ticket has been escalated for review.",
                CreatedAtUtc = escalationTimestampUtc
            });
        }

        if (ticketsToUpdate.Count == 0) return 0;
        await _context.SaveChangesAsync(cancellationToken);
        return ticketsToUpdate.Count;
    }
}

