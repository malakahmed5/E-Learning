using ELearning.Core.Contracts;
using ELearning.Services.Abstraction;
using ELearningHub.Core.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ELearning.Services.Messaging
{
    // Module 8 (docs/15: W6): messages started by a click (closing a lesson, approving an exam).
    // A message problem is written to the log and never undoes or fails the click itself.
    public class ParentMessageHooks
    {
        private readonly IELearningDbContext _database;
        private readonly IHubDbContext _hub;
        private readonly ICurrentUser _currentUser;
        private readonly ParentMessenger _messenger;
        private readonly ILogger<ParentMessageHooks> _logger;

        public ParentMessageHooks(IELearningDbContext database, IHubDbContext hub, ICurrentUser currentUser, ParentMessenger messenger, ILogger<ParentMessageHooks> logger)
        {
            _database = database;
            _hub = hub;
            _currentUser = currentUser;
            _messenger = messenger;
            _logger = logger;
        }

        public Task LessonClosedAsync(int groupId, DateOnly date)
        {
            return SafelyAsync("absence", (tenantId, teacher) => _messenger.AbsencesAsync(_database, _hub, tenantId, teacher, groupId, date));
        }

        public Task ExamApprovedAsync(int studentId, int examId, string exam, decimal score, int max)
        {
            return SafelyAsync("exam grade", (tenantId, teacher) => _messenger.ExamGradeAsync(_database, _hub, tenantId, teacher, studentId, examId, exam, score, max));
        }

        private async Task SafelyAsync(string what, Func<int, string, Task> send)
        {
            try
            {
                var tenantId = _currentUser.TenantId!.Value;
                var teacher = await _hub.Tenants.AsNoTracking().Where(t => t.Id == tenantId).Select(t => t.DisplayName).FirstAsync();
                await send(tenantId, teacher);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Sending the {What} WhatsApp messages failed.", what);
            }
        }
    }
}
