using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Admin;

namespace ELearning.Services.Abstraction
{
    // Platform team only: register and manage teachers.
    public interface ITenantAdminService
    {
        // Registers a teacher and creates the teacher's own database.
        Task<Result<CreateTenantResponse>> CreateAsync(CreateTenantRequest request);

        Task<List<TenantDto>> ListAsync();

        // Turns a teacher's platform on or off.
        Task<Result> SetStatusAsync(int tenantId, bool isActive);

        // Sets a new first password for the teacher; it must be changed at the next login.
        Task<Result> ResetTeacherPasswordAsync(int tenantId, ResetPasswordRequest request);

        // The owner manages a teacher's assistants from the owner's area.
        Task<Result<List<ELearning.Shared.DTOs.Teaching.AssistantDto>>> ListAssistantsAsync(int tenantId);
        Task<Result<ELearning.Shared.DTOs.Teaching.CreateAssistantResponse>> CreateAssistantAsync(int tenantId, ELearning.Shared.DTOs.Teaching.CreateAssistantRequest request);
        Task<Result> ResetAssistantPasswordAsync(int tenantId, int assistantUserId, ResetPasswordRequest request);
    }

    // Platform team only: the dates of each school term.
    public interface IAcademicTermService
    {
        Task<List<AcademicTermDto>> ListAsync();
        Task<Result<AcademicTermDto>> CreateAsync(CreateAcademicTermRequest request);
    }
}

namespace ELearning.Services.Abstraction
{
    // The owner's dashboard: numbers, teachers and security.
    public interface IOwnerTeacherService
    {
        Task<ELearning.Shared.DTOs.Admin.OwnerGrowthDto> GrowthAsync();
        Task<Result<ELearning.Shared.DTOs.Admin.OwnerTeacherDto>> GetAsync(int tenantId);
    }

    public interface IFinanceService
    {
        Task<ELearning.Shared.DTOs.Admin.FinanceDto> GetAsync(DateOnly? month);
        Task<Result<ELearning.Shared.DTOs.Admin.ExpenseDto>> AddExpenseAsync(ELearning.Shared.DTOs.Admin.SaveExpenseRequest request);
        Task<Result> DeleteExpenseAsync(int expenseId);
    }

    public interface IOwnerDashboardService
    {
        Task<ELearning.Shared.DTOs.Admin.DashboardOverviewDto> GetOverviewAsync();
        Task<List<ELearning.Shared.DTOs.Admin.DashboardTeacherDto>> ListTeachersAsync();
        Task<ELearning.Shared.DTOs.Admin.DashboardSecurityDto> GetSecurityAsync();
        Task<ELearning.Shared.CommonResponses.Result> UnlockAccountAsync(int accountId);
        Task<ELearning.Shared.CommonResponses.Result> ClearDeviceAsync(int accountId);
    }
}

namespace ELearning.Services.Abstraction
{
    // The teacher's public profile and own domain.
    public interface IBrandingService
    {
        Task<ELearning.Shared.DTOs.Admin.TeacherProfileDto> GetMineAsync();
        Task<ELearning.Shared.DTOs.Admin.TeacherProfileDto> SaveMineAsync(ELearning.Shared.DTOs.Admin.SaveTeacherProfileRequest request);
        Task<ELearning.Shared.CommonResponses.Result<ELearning.Shared.DTOs.Admin.TeacherProfileDto>> SaveImageAsync(string kind, byte[] data);
        Task<ELearning.Shared.CommonResponses.Result<ELearning.Shared.DTOs.Admin.TeacherProfileDto>> RemoveImageAsync(string kind);
        Task<ELearning.Shared.CommonResponses.Result<ELearning.Shared.DTOs.Admin.TeacherImageFile>> GetImageAsync(string slug, string kind);
        Task<ELearning.Shared.CommonResponses.Result<ELearning.Shared.DTOs.Auth.TenantBrandingDto>> FindByDomainAsync(string host);
        Task<ELearning.Shared.CommonResponses.Result> SetCustomDomainAsync(int tenantId, ELearning.Shared.DTOs.Admin.SetCustomDomainRequest request);
    }
}
