using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs;
using ELearning.Shared.DTOs.Support;

namespace ELearning.Services.Abstraction
{
    // asOwner: true from the owner's area, false inside a teacher's platform.
    public interface ISupportService
    {
        Task<List<SupportTicketDto>> MineAsync();
        Task<PaginatedResult<SupportTicketDto>> InboxAsync(bool asOwner, bool? closed, int pageIndex);
        Task<SupportUnreadDto> UnreadAsync(bool asOwner);
        Task<Result<SupportThreadDto>> OpenAsync(OpenSupportTicketRequest request);
        Task<Result<SupportThreadDto>> GetAsync(int ticketId, bool asOwner);
        Task<Result<SupportThreadDto>> SendAsync(int ticketId, SendSupportMessageRequest request, bool asOwner);
        Task<Result> CloseAsync(int ticketId, bool asOwner);
    }
}
