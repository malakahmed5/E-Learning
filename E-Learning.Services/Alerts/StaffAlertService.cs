using ELearning.Core.Contracts;
using ELearning.Services.Abstraction;
using ELearning.Services.Teaching;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Alerts;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Alerts
{
    // The bell at the top of the page for the teacher and the assistants.
    // Alerts are written by the login code (a student on a second device) and closed when the device is cleared,
    // or by hand with "done".
    public class StaffAlertService : IStaffAlertService
    {
        private readonly IELearningDbContext _database;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _clock;

        public StaffAlertService(IELearningDbContext database, ICurrentUser currentUser, TimeProvider clock)
        {
            _database = database;
            _currentUser = currentUser;
            _clock = clock;
        }

        public async Task<List<StaffAlertDto>> ListOpenAsync()
        {
            return await _database.StaffAlerts
                .AsNoTracking()
                .Where(a => a.ResolvedAt == null)
                .OrderByDescending(a => a.CreatedAt)
                .Take(50)
                .Select(a => new StaffAlertDto
                {
                    Id = a.Id,
                    Kind = a.Kind.ToString(),
                    StudentId = a.StudentId,
                    StudentName = a.Student.User.FullName,
                    StudentPhone = a.Student.User.PhoneNumber,
                    GroupName = a.Student.Group.Name,
                    CreatedAt = a.CreatedAt,
                })
                .ToListAsync();
        }

        public async Task<Result> ResolveAsync(int alertId)
        {
            var alert = await _database.StaffAlerts.FirstOrDefaultAsync(a => a.Id == alertId);
            if (alert is null)
                return ELearning.Shared.CommonResponses.Error.NotFound("Alert.NotFound", "This alert was not found.");

            if (alert.ResolvedAt is null)
            {
                alert.ResolvedAt = _clock.GetUtcNow().UtcDateTime;
                alert.ResolvedByUserId = _currentUser.TenantUserId;
                await _database.SaveChangesAsync();
            }
            return Result.Ok();
        }
    }
}
