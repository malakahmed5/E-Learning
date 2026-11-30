using ELearning.Core.Contracts;
using ELearning.Core.Entities.Groups;
using ELearning.Core.Entities.Tracking;
using ELearning.Services.Abstraction;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Tracking;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Tracking
{
    // Custom columns of the board. A column is archived, never deleted, so its ticks stay in the history.
    public class TrackingColumnService : ITrackingColumnService
    {
        private readonly IELearningDbContext _database;

        public TrackingColumnService(IELearningDbContext database)
        {
            _database = database;
        }

        public async Task<List<TrackingColumnDto>> ListAsync(bool includeArchived)
        {
            return await _database.TrackingColumns
                .AsNoTracking()
                .Where(c => includeArchived || !c.IsArchived)
                .OrderBy(c => c.IsArchived)
                .ThenBy(c => c.CreatedAt)
                .ThenBy(c => c.Id)
                .Select(c => new TrackingColumnDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    GradeLevel = (int?)c.GradeLevel,
                    IsArchived = c.IsArchived,
                    CreatedAt = c.CreatedAt,
                    DoneCount = c.Marks.Count,
                })
                .ToListAsync();
        }

        public async Task<Result<TrackingColumnDto>> CreateAsync(SaveTrackingColumnRequest request)
        {
            var name = request.Name.Trim();
            if (await NameIsTakenAsync(name, exceptColumnId: null))
                return TrackingErrors.ColumnNameTaken;

            var column = new TrackingColumn { Name = name, GradeLevel = (GradeLevel?)request.GradeLevel };
            _database.TrackingColumns.Add(column);

            // Two people adding the same name at the same moment: the unique index stops the second one.
            if (!await TrySaveAsync())
                return TrackingErrors.ColumnNameTaken;

            return await GetAsync(column.Id);
        }

        public async Task<Result<TrackingColumnDto>> UpdateAsync(int columnId, SaveTrackingColumnRequest request)
        {
            var column = await _database.TrackingColumns.FirstOrDefaultAsync(c => c.Id == columnId);
            if (column is null)
                return TrackingErrors.ColumnNotFound;

            var name = request.Name.Trim();
            if (!column.IsArchived && await NameIsTakenAsync(name, columnId))
                return TrackingErrors.ColumnNameTaken;

            column.Name = name;
            column.GradeLevel = (GradeLevel?)request.GradeLevel;

            if (!await TrySaveAsync())
                return TrackingErrors.ColumnNameTaken;

            return await GetAsync(columnId);
        }

        public async Task<Result> SetArchivedAsync(int columnId, bool isArchived)
        {
            var column = await _database.TrackingColumns.FirstOrDefaultAsync(c => c.Id == columnId);
            if (column is null)
                return TrackingErrors.ColumnNotFound;

            // Bringing a column back must not give the board two columns with the same name.
            if (!isArchived && column.IsArchived && await NameIsTakenAsync(column.Name, columnId))
                return TrackingErrors.ColumnNameTaken;

            column.IsArchived = isArchived;

            if (!await TrySaveAsync())
                return TrackingErrors.ColumnNameTaken;

            return Result.Ok();
        }

        private async Task<TrackingColumnDto> GetAsync(int columnId)
        {
            var columns = await ListAsync(includeArchived: true);
            return columns.Single(c => c.Id == columnId);
        }

        private Task<bool> NameIsTakenAsync(string name, int? exceptColumnId)
        {
            return _database.TrackingColumns.AnyAsync(c => !c.IsArchived && c.Name == name && c.Id != exceptColumnId);
        }

        private async Task<bool> TrySaveAsync()
        {
            try
            {
                await _database.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException)
            {
                _database.ChangeTracker.Clear();
                return false;
            }
        }
    }
}
