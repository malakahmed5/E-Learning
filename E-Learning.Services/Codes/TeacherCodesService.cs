using ELearning.Services.Abstraction;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Codes;
using ELearningHub.Core.Contracts;
using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Codes
{
    // The codes the owner gave this teacher to sell (decision D3.3).
    // The teacher (and assistants with the "Codes" permission) see them, note who got each one, and can email one.
    public class TeacherCodesService : ITeacherCodesService
    {
        private readonly IHubDbContext _hub;
        private readonly CodeAdminService _codes;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _clock;

        public TeacherCodesService(IHubDbContext hub, CodeAdminService codes, ICurrentUser currentUser, TimeProvider clock)
        {
            _hub = hub;
            _codes = codes;
            _currentUser = currentUser;
            _clock = clock;
        }

        private int TenantId => _currentUser.TenantId!.Value;

        public Task<PaginatedResult<CodeDto>> ListAsync(CodeQuery query)
        {
            // Never another teacher's codes, whatever the request says.
            query.AssignedTenantId = TenantId;
            return _codes.ListAsync(query);
        }

        public async Task<TeacherCodeStatsDto> GetStatsAsync()
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            var mine = _hub.Codes.Where(c => c.Batch.AssignedTenantId == TenantId);
            return new TeacherCodeStatsDto
            {
                Assigned = await mine.CountAsync(),
                Available = await mine.CountAsync(c => c.Status == CodeStatus.Available && (c.Batch.RedeemBefore == null || c.Batch.RedeemBefore > now)),
                HandedOut = await mine.CountAsync(c => c.HandedOutAt != null),
                Redeemed = await mine.CountAsync(c => c.Status == CodeStatus.Used),
            };
        }

        public async Task<Result> HandOutAsync(int codeId, HandOutCodeRequest request)
        {
            var code = await _hub.Codes.FirstOrDefaultAsync(c => c.Id == codeId && c.Batch.AssignedTenantId == TenantId);
            if (code is null)
                return CodeErrors.NotFound;

            code.HandedOutAt = _clock.GetUtcNow().UtcDateTime;
            code.HandedOutNote = request.Note.Trim();
            _hub.AuditLogs.Add(new HubAuditLog
            {
                AccountId = _currentUser.AccountId,
                Action = "CodeHandedOut",
                EntityName = nameof(Code),
                EntityId = codeId.ToString(),
            });
            await _hub.SaveChangesAsync();
            return Result.Ok();
        }

        public async Task<Result> SendByEmailAsync(int codeId, SendCodeEmailRequest request)
        {
            if (!await _hub.Codes.AnyAsync(c => c.Id == codeId && c.Batch.AssignedTenantId == TenantId))
                return CodeErrors.NotFound;

            var sent = await _codes.SendByEmailAsync(codeId, request);
            if (sent.IsFailure)
                return sent;

            // An emailed code counts as handed out, to the address it went to.
            return await HandOutAsync(codeId, new HandOutCodeRequest { Note = ELearning.Services.Email.Mailer.MaskEmail(request.Email.Trim().ToLowerInvariant()) });
        }
    }
}
