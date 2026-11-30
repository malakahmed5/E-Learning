using ELearning.Core.Contracts;
using ELearning.Core.Entities.Settings;
using ELearning.Services.Abstraction;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Tracking;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Settings
{
    // The teacher's own settings (one row per teacher database).
    public class TeacherSettingsService : ITeacherSettingsService
    {
        private readonly IELearningDbContext _database;

        public TeacherSettingsService(IELearningDbContext database)
        {
            _database = database;
        }

        public async Task<TeacherSettingsDto> GetAsync()
        {
            var mode = await _database.TeacherSettings.AsNoTracking()
                .Where(s => s.Id == TeacherSettings.SingleRowId)
                .Select(s => s.PaymentMode)
                .FirstOrDefaultAsync();
            return new TeacherSettingsDto { PaymentMode = mode?.ToString() };
        }

        // Chosen at the first login, and can be changed later. Payments already ticked are kept.
        public async Task<Result> SetPaymentModeAsync(SetPaymentModeRequest request)
        {
            var mode = Enum.Parse<PaymentMode>(request.PaymentMode);
            var settings = await _database.TeacherSettings.FirstOrDefaultAsync(s => s.Id == TeacherSettings.SingleRowId);
            if (settings is null)
            {
                settings = new TeacherSettings { Id = TeacherSettings.SingleRowId };
                _database.TeacherSettings.Add(settings);
            }
            settings.PaymentMode = mode;
            await _database.SaveChangesAsync();
            return Result.Ok();
        }
    }
}
