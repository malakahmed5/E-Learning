using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers
{
    // The logged-in person's own login account (any role, with or without a chosen teacher).
    [Authorize]
    [Route("api/account")]
    public class AccountController : ApiBaseController
    {
        private readonly IAuthService _authService;
        private readonly ICurrentUser _currentUser;

        public AccountController(IAuthService authService, ICurrentUser currentUser)
        {
            _authService = authService;
            _currentUser = currentUser;
        }

        // Also the required first step when the owner or the teacher chose the password.
        [HttpPut("password")]
        public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
        {
            return HandleResult(await _authService.ChangePasswordAsync(_currentUser.AccountId, request));
        }
    }
}
