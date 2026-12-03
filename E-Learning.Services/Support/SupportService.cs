using ELearning.Services.Abstraction;
using ELearning.Services.Email;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Support;
using ELearning.Shared.Security;
using ELearningHub.Core.Contracts;
using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace ELearning.Services.Support
{
    // Module 11 (docs/16: O3, O9-O12). A ticket is seen only by the person who opened it and the side it was sent to:
    // a problem sent to the teacher is never shown to the owner, and the other way round.
    public class SupportService : ISupportService
    {
        private const int PageSize = 20;
        private const int MaxOpenTickets = 10;
        private const int MaxMessages = 200;

        private static Error NotFound => Error.NotFound("Support.NotFound", "This problem was not found.");
        private static Error TooManyOpen => Error.Conflict("Support.TooManyOpen", $"You already have {MaxOpenTickets} open problems.");
        private static Error TooLong => Error.Conflict("Support.TooLong", "This conversation is too long. Send a new problem.");
        private static Error TextEmpty => Error.Validation("Support.TextEmpty", "Write the problem first.");
        private static Error WrongTarget => Error.Validation("Support.WrongTarget", "A teacher's problem goes to the platform owner.");

        private readonly IHubDbContext _hub;
        private readonly ICurrentUser _currentUser;
        private readonly Mailer _mailer;
        private readonly TimeProvider _clock;

        public SupportService(IHubDbContext hub, ICurrentUser currentUser, Mailer mailer, TimeProvider clock)
        {
            _hub = hub;
            _currentUser = currentUser;
            _mailer = mailer;
            _clock = clock;
        }

        private bool IsStaff => _currentUser.Role is AppRoles.Teacher or AppRoles.Assistant;

        public async Task<List<SupportTicketDto>> MineAsync()
        {
            return await Mine().AsNoTracking()
                .OrderByDescending(t => t.LastMessageAt)
                .Take(100)
                .Select(ToDto(true))
                .ToListAsync();
        }

        public async Task<PaginatedResult<SupportTicketDto>> InboxAsync(bool asOwner, bool? closed, int pageIndex)
        {
            var tickets = Inbox(asOwner).AsNoTracking();
            if (closed is not null)
                tickets = tickets.Where(t => t.IsClosed == closed);
            var count = await tickets.CountAsync();
            var items = await tickets
                .OrderByDescending(t => t.LastMessageAt).ThenByDescending(t => t.Id)
                .Skip((pageIndex - 1) * PageSize).Take(PageSize)
                .Select(ToDto(false))
                .ToListAsync();
            return new PaginatedResult<SupportTicketDto>(count, PageSize, pageIndex, items);
        }

        public async Task<SupportUnreadDto> UnreadAsync(bool asOwner)
        {
            var count = asOwner ? 0 : await Mine().CountAsync(t => t.OpenerUnread);
            if (asOwner || IsStaff)
                count += await Inbox(asOwner).CountAsync(t => t.AnswererUnread);
            return new SupportUnreadDto { Count = count };
        }

        public async Task<Result<SupportThreadDto>> OpenAsync(OpenSupportTicketRequest request)
        {
            var target = Enum.Parse<SupportTarget>(request.Target);
            if (_currentUser.Role == AppRoles.Teacher && target != SupportTarget.Owner)
                return WrongTarget;
            var subject = request.Subject.Trim();
            var text = request.Text.Trim();
            if (subject.Length == 0 || text.Length == 0)
                return TextEmpty;
            if (await Mine().CountAsync(t => !t.IsClosed) >= MaxOpenTickets)
                return TooManyOpen;

            var ticket = new SupportTicket
            {
                TenantId = _currentUser.TenantId!.Value,
                OpenedByAccountId = _currentUser.AccountId,
                OpenedByRole = Enum.Parse<MembershipRole>(_currentUser.Role!),
                Target = target,
                Subject = subject,
                LastMessageAt = _clock.GetUtcNow().UtcDateTime,
                AnswererUnread = true,
            };
            ticket.Messages.Add(new SupportMessage { AuthorAccountId = _currentUser.AccountId, FromOpener = true, Text = text });
            _hub.SupportTickets.Add(ticket);
            await _hub.SaveChangesAsync();
            return await ThreadAsync(ticket.Id, true);
        }

        public async Task<Result<SupportThreadDto>> GetAsync(int ticketId, bool asOwner)
        {
            var ticket = await FindAsync(ticketId, asOwner);
            if (ticket is null)
                return NotFound;
            var mine = IsOpener(ticket, asOwner);
            var thread = await ThreadAsync(ticketId, mine);

            // Read now. A message that arrives meanwhile moves LastMessageAt and stays unread.
            var seen = thread.LastMessageAt;
            var row = _hub.SupportTickets.Where(t => t.Id == ticketId && t.LastMessageAt == seen);
            if (mine)
                await row.ExecuteUpdateAsync(s => s.SetProperty(t => t.OpenerUnread, false));
            else
                await row.ExecuteUpdateAsync(s => s.SetProperty(t => t.AnswererUnread, false));
            return thread;
        }

        public async Task<Result<SupportThreadDto>> SendAsync(int ticketId, SendSupportMessageRequest request, bool asOwner)
        {
            var ticket = await FindAsync(ticketId, asOwner);
            if (ticket is null)
                return NotFound;
            var text = request.Text.Trim();
            if (text.Length == 0)
                return TextEmpty;
            if (await _hub.SupportMessages.CountAsync(m => m.TicketId == ticketId) >= MaxMessages)
                return TooLong;

            var mine = IsOpener(ticket, asOwner);
            _hub.SupportMessages.Add(new SupportMessage { TicketId = ticketId, AuthorAccountId = _currentUser.AccountId, FromOpener = mine, Text = text });
            ticket.LastMessageAt = _clock.GetUtcNow().UtcDateTime;
            ticket.IsClosed = false; // O12: a new message opens it again
            if (mine)
                ticket.AnswererUnread = true;
            else
            {
                ticket.OpenerUnread = true;
                ticket.AnswererUnread = false;
            }
            await _hub.SaveChangesAsync();

            if (!mine)
                await EmailAnswerAsync(ticket, text);
            return await ThreadAsync(ticketId, mine);
        }

        public async Task<Result> CloseAsync(int ticketId, bool asOwner)
        {
            var ticket = await FindAsync(ticketId, asOwner);
            // O12: only the side that answers closes it.
            if (ticket is null || IsOpener(ticket, asOwner))
                return NotFound;
            ticket.IsClosed = true;
            ticket.AnswererUnread = false;
            await _hub.SaveChangesAsync();
            return Result.Ok();
        }

        // ---------- Helpers ----------

        private IQueryable<SupportTicket> Mine()
        {
            var accountId = _currentUser.AccountId;
            var tenantId = _currentUser.TenantId;
            return _hub.SupportTickets.Where(t => t.OpenedByAccountId == accountId && t.TenantId == tenantId);
        }

        private IQueryable<SupportTicket> Inbox(bool asOwner)
        {
            if (asOwner)
                return _hub.SupportTickets.Where(t => t.Target == SupportTarget.Owner);
            var tenantId = _currentUser.TenantId;
            return _hub.SupportTickets.Where(t => t.Target == SupportTarget.Teacher && t.TenantId == tenantId);
        }

        private async Task<SupportTicket?> FindAsync(int ticketId, bool asOwner)
        {
            if (asOwner)
                return await Inbox(true).FirstOrDefaultAsync(t => t.Id == ticketId);
            return await Mine().FirstOrDefaultAsync(t => t.Id == ticketId)
                   ?? (IsStaff ? await Inbox(false).FirstOrDefaultAsync(t => t.Id == ticketId) : null);
        }

        private bool IsOpener(SupportTicket ticket, bool asOwner) => !asOwner && ticket.OpenedByAccountId == _currentUser.AccountId;

        // O10: the person who asked gets an email. A failed email does not fail the answer.
        private async Task EmailAnswerAsync(SupportTicket ticket, string text)
        {
            var opener = await _hub.Accounts.AsNoTracking().Where(a => a.Id == ticket.OpenedByAccountId).Select(a => new { a.Email, a.FullName }).FirstAsync();
            if (opener.Email is not null)
                await _mailer.TrySendAsync(EmailTemplates.SupportAnswer(opener.Email, opener.FullName, ticket.Subject, text));
        }

        private static Expression<Func<SupportTicket, SupportTicketDto>> ToDto(bool mine) => t => new SupportTicketDto
        {
            Id = t.Id,
            Subject = t.Subject,
            Target = t.Target.ToString(),
            IsClosed = t.IsClosed,
            Unread = mine ? t.OpenerUnread : t.AnswererUnread,
            LastMessageAt = t.LastMessageAt,
            OpenedByName = t.OpenedByAccount.FullName,
            OpenedByRole = t.OpenedByRole.ToString(),
            TenantName = t.Tenant.DisplayName,
        };

        private async Task<SupportThreadDto> ThreadAsync(int ticketId, bool mine)
        {
            var ticket = await _hub.SupportTickets.AsNoTracking().Where(t => t.Id == ticketId).Select(ToDto(mine)).FirstAsync();
            var messages = await _hub.SupportMessages.AsNoTracking()
                .Where(m => m.TicketId == ticketId)
                .OrderBy(m => m.Id)
                .Select(m => new SupportMessageDto { Id = m.Id, AuthorName = m.AuthorAccount.FullName, FromOpener = m.FromOpener, Text = m.Text, At = m.CreatedAt })
                .ToListAsync();
            return new SupportThreadDto
            {
                Id = ticket.Id, Subject = ticket.Subject, Target = ticket.Target, IsClosed = ticket.IsClosed, Unread = ticket.Unread,
                LastMessageAt = ticket.LastMessageAt, OpenedByName = ticket.OpenedByName, OpenedByRole = ticket.OpenedByRole,
                TenantName = ticket.TenantName, IsMine = mine, Messages = messages,
            };
        }
    }
}
