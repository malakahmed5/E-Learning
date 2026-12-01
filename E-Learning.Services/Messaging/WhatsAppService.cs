using ELearning.Core.Contracts;
using ELearning.Core.Entities.Settings;
using ELearning.Core.Entities.Tracking;
using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Messaging;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Messaging
{
    // Module 8 (docs/15: W2, W5, W7, W8): the teacher's WhatsApp page.
    public class WhatsAppService : IWhatsAppService
    {
        private const int PageSize = 30;

        private readonly IELearningDbContext _database;
        private readonly ICurrentUser _currentUser;
        private readonly IMessagePackageService _packages;
        private readonly TimeProvider _clock;

        public WhatsAppService(IELearningDbContext database, ICurrentUser currentUser, IMessagePackageService packages, TimeProvider clock)
        {
            _database = database;
            _currentUser = currentUser;
            _packages = packages;
            _clock = clock;
        }

        public async Task<WhatsAppStatusDto> StatusAsync()
        {
            var settings = await _database.TeacherSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == TeacherSettings.SingleRowId) ?? new TeacherSettings();
            var current = await _packages.CurrentForAsync(_currentUser.TenantId!.Value);
            // "This month" = the package's month, or the last 30 days without a package.
            var since = current?.StartsAt ?? _clock.GetUtcNow().UtcDateTime.AddDays(-30);
            var counts = await _database.ParentMessages.AsNoTracking().Where(m => m.CreatedAt >= since)
                .GroupBy(m => m.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
            return new WhatsAppStatusDto
            {
                Current = current,
                Settings = ToDto(settings),
                SentThisMonth = counts.Where(c => c.Key == ParentMessageStatus.Sent).Sum(c => c.Count),
                NotSentThisMonth = counts.Where(c => c.Key is ParentMessageStatus.NoPackage or ParentMessageStatus.NoNumber).Sum(c => c.Count),
            };
        }

        public async Task<WhatsAppSettingsDto> SaveSettingsAsync(WhatsAppSettingsDto request)
        {
            var settings = await _database.TeacherSettings.FirstOrDefaultAsync(s => s.Id == TeacherSettings.SingleRowId);
            if (settings is null)
            {
                settings = new TeacherSettings { Id = TeacherSettings.SingleRowId };
                _database.TeacherSettings.Add(settings);
            }
            settings.WhatsAppNumber = string.IsNullOrWhiteSpace(request.Number) ? null : request.Number.Trim();
            settings.SendAbsence = request.SendAbsence;
            settings.SendMissedHomework = request.SendMissedHomework;
            settings.SendExamGrade = request.SendExamGrade;
            settings.SendMonthlyReport = request.SendMonthlyReport;
            settings.ReportDay = request.ReportDay;
            await _database.SaveChangesAsync();
            return ToDto(settings);
        }

        public async Task<PaginatedResult<ParentMessageDto>> MessagesAsync(string? kind, string? status, int pageIndex)
        {
            var messages = _database.ParentMessages.AsNoTracking();
            if (Enum.TryParse<ParentMessageKind>(kind, out var k))
                messages = messages.Where(m => m.Kind == k);
            if (Enum.TryParse<ParentMessageStatus>(status, out var s))
                messages = messages.Where(m => m.Status == s);
            var total = await messages.CountAsync();
            var page = await messages.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id)
                .Skip((pageIndex - 1) * PageSize).Take(PageSize)
                .Select(m => new { m.Id, m.CreatedAt, m.Student.User.FullName, m.Kind, m.Status, m.ToNumber, m.Text })
                .ToListAsync();
            return new PaginatedResult<ParentMessageDto>(total, PageSize, pageIndex, page.Select(m => new ParentMessageDto
            {
                Id = m.Id,
                At = m.CreatedAt,
                StudentName = m.FullName,
                Kind = m.Kind.ToString(),
                Status = m.Status.ToString(),
                ToNumber = m.ToNumber,
                Text = m.Text,
            }).ToList());
        }

        private static WhatsAppSettingsDto ToDto(TeacherSettings s) => new()
        {
            Number = s.WhatsAppNumber,
            SendAbsence = s.SendAbsence,
            SendMissedHomework = s.SendMissedHomework,
            SendExamGrade = s.SendExamGrade,
            SendMonthlyReport = s.SendMonthlyReport,
            ReportDay = s.ReportDay,
        };
    }
}
