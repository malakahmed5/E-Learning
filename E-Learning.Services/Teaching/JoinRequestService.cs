using ELearning.Core.Contracts;
using ELearning.Core.Entities.Groups;
using ELearning.Core.Entities.Students;
using ELearning.Services.Abstraction;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Join;
using ELearning.Shared.DTOs.Teaching;
using ELearning.Shared.Security;
using ELearning.Shared.Validation;
using ELearningHub.Core.Contracts;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Teaching
{
    // Students sign up on the teacher's link (decision D2.3); the staff approve them into a group.
    //
    // The public part runs without login, so it finds the teacher by the link name and opens
    // that teacher's database itself. It only reads active groups and adds a waiting request.
    public class JoinRequestService : IJoinRequestService
    {
        private static readonly string[] DayNames = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

        private readonly IHubDbContext _hub;
        private readonly ITenantDatabaseManager _tenantDatabases;

        public JoinRequestService(IHubDbContext hub, ITenantDatabaseManager tenantDatabases)
        {
            _hub = hub;
            _tenantDatabases = tenantDatabases;
        }

        public async Task<Result<List<PublicGroupDto>>> ListPublicGroupsAsync(string slug)
        {
            var connectionString = await ConnectionStringAsync(slug);
            if (connectionString is null)
                return JoinErrors.TeacherNotFound;

            await using var database = _tenantDatabases.Open(connectionString);
            var groups = await database.Groups.AsNoTracking()
                .Where(g => g.IsActive)
                .Include(g => g.Center)
                .Include(g => g.Schedules)
                .OrderBy(g => g.GradeLevel).ThenBy(g => g.Name)
                .ToListAsync();

            return groups.Select(g => new PublicGroupDto
            {
                Id = g.Id,
                Name = g.Name,
                GradeLevel = (int)g.GradeLevel,
                CenterName = g.Center?.Name,
                LessonTimes = g.Schedules.OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime)
                    .Select(s => $"{DayNames[(int)s.DayOfWeek]} {s.StartTime:HH\\:mm}").ToList(),
            }).ToList();
        }

        public async Task<Result> SubmitAsync(string slug, JoinRequestForm form)
        {
            if (!EgyptianPhone.TryNormalize(form.PhoneNumber, out var phone)
                || !EgyptianPhone.TryNormalize(form.ParentWhatsApp, out var parentPhone))
                return TeachingErrors.InvalidPhone;

            var connectionString = await ConnectionStringAsync(slug);
            if (connectionString is null)
                return JoinErrors.TeacherNotFound;

            await using var database = _tenantDatabases.Open(connectionString);

            if (await database.Users.AnyAsync(u => u.PhoneNumber == phone))
                return JoinErrors.AlreadyStudent;
            if (await database.JoinRequests.AnyAsync(r => r.PhoneNumber == phone && r.Status == JoinRequestStatus.Pending))
                return JoinErrors.AlreadyRequested;

            var gradeLevel = (GradeLevel)form.GradeLevel;
            if (form.PreferredGroupId is not null
                && !await database.Groups.AnyAsync(g => g.Id == form.PreferredGroupId && g.IsActive && g.GradeLevel == gradeLevel))
                return JoinErrors.GroupNotAvailable;

            database.JoinRequests.Add(new JoinRequest
            {
                FullName = form.FullName.Trim(),
                PhoneNumber = phone,
                Email = form.Email.Trim().ToLowerInvariant(),
                ParentName = form.ParentName.Trim(),
                ParentWhatsApp = parentPhone,
                ParentConsent = form.ParentConsent,
                GradeLevel = gradeLevel,
                PreferredGroupId = form.PreferredGroupId,
            });

            try
            {
                await database.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // The same phone sent the form twice at the same moment: the unique index kept one.
                return JoinErrors.AlreadyRequested;
            }
            return Result.Ok();
        }

        private async Task<string?> ConnectionStringAsync(string slug)
        {
            var normalized = slug.Trim().ToLowerInvariant();
            return await _hub.Tenants.AsNoTracking()
                .Where(t => t.Slug == normalized && t.IsActive)
                .Select(t => t.ConnectionString)
                .FirstOrDefaultAsync();
        }
    }

    // The staff side: the waiting list, approve into a group, or reject.
    public class JoinRequestReviewService : IJoinRequestReviewService
    {
        private readonly IELearningDbContext _database;
        private readonly IStudentService _students;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _clock;

        public JoinRequestReviewService(IELearningDbContext database, IStudentService students, ICurrentUser currentUser, TimeProvider clock)
        {
            _database = database;
            _students = students;
            _currentUser = currentUser;
            _clock = clock;
        }

        public async Task<List<JoinRequestDto>> ListPendingAsync()
        {
            var requests = await _database.JoinRequests.AsNoTracking()
                .Where(r => r.Status == JoinRequestStatus.Pending)
                .Include(r => r.PreferredGroup)
                .OrderBy(r => r.CreatedAt)
                .ToListAsync();

            var isAssistant = _currentUser.Role == AppRoles.Assistant;
            return requests.Select(r => new JoinRequestDto
            {
                Id = r.Id,
                FullName = r.FullName,
                PhoneNumber = r.PhoneNumber,
                Email = r.Email,
                ParentName = r.ParentName,
                ParentWhatsApp = isAssistant ? EgyptianPhone.Mask(r.ParentWhatsApp) : r.ParentWhatsApp,
                ParentConsent = r.ParentConsent,
                GradeLevel = (int)r.GradeLevel,
                PreferredGroupId = r.PreferredGroupId,
                PreferredGroupName = r.PreferredGroup?.Name,
                CreatedAt = r.CreatedAt,
            }).ToList();
        }

        // Makes the student exactly as if the staff had typed the form (same checks), then closes the request.
        public async Task<Result<StudentDto>> ApproveAsync(int requestId, ApproveJoinRequest approve)
        {
            var request = await _database.JoinRequests.FirstOrDefaultAsync(r => r.Id == requestId && r.Status == JoinRequestStatus.Pending);
            if (request is null)
                return JoinErrors.RequestNotFound;

            var group = await _database.Groups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == approve.GroupId);
            if (group is null)
                return TeachingErrors.GroupNotFound;
            if (group.GradeLevel != request.GradeLevel)
                return TeachingErrors.GroupGradeMismatch;

            var created = await _students.CreateAsync(new CreateStudentRequest
            {
                FullName = request.FullName,
                PhoneNumber = request.PhoneNumber,
                Email = request.Email,
                GroupId = group.Id,
                ParentName = request.ParentName,
                ParentWhatsApp = request.ParentWhatsApp,
                ParentConsent = request.ParentConsent,
            });
            if (created.IsFailure)
                return created.Errors.ToList();

            request.Status = JoinRequestStatus.Approved;
            request.StudentId = created.Value.Id;
            request.DecidedAt = _clock.GetUtcNow().UtcDateTime;
            request.DecidedByUserId = _currentUser.TenantUserId;
            await _database.SaveChangesAsync();
            return created.Value;
        }

        public async Task<Result> RejectAsync(int requestId)
        {
            var request = await _database.JoinRequests.FirstOrDefaultAsync(r => r.Id == requestId && r.Status == JoinRequestStatus.Pending);
            if (request is null)
                return JoinErrors.RequestNotFound;

            request.Status = JoinRequestStatus.Rejected;
            request.DecidedAt = _clock.GetUtcNow().UtcDateTime;
            request.DecidedByUserId = _currentUser.TenantUserId;
            await _database.SaveChangesAsync();
            return Result.Ok();
        }
    }

    public static class JoinErrors
    {
        public static Error TeacherNotFound => Error.NotFound("Tenant.NotFound", "This teacher was not found.");
        public static Error AlreadyStudent => Error.Conflict("Join.AlreadyStudent", "This mobile number is already registered with this teacher. Log in instead.");
        public static Error AlreadyRequested => Error.Conflict("Join.AlreadyRequested", "A request with this mobile number is already waiting for approval.");
        public static Error GroupNotAvailable => Error.Validation("Join.GroupNotAvailable", "This group is not available for this grade.");
        public static Error RequestNotFound => Error.NotFound("Join.RequestNotFound", "This request was not found or was already handled.");
    }
}
