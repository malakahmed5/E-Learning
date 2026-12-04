using ELearning.Services.Abstraction;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace ELearning.Presentation.Controllers
{
    // Lets an assistant in only when the teacher allowed at least one of the given permissions.
    // The teacher always passes. Checked on every request, so a change by the teacher works at once.
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
    public sealed class RequirePermissionAttribute : Attribute, IAsyncActionFilter
    {
        private readonly AssistantPermission[] _anyOf;

        public RequirePermissionAttribute(params AssistantPermission[] anyOf)
        {
            _anyOf = anyOf;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var currentUser = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();
            if (_anyOf.Any(currentUser.Can))
            {
                await next();
                return;
            }

            context.Result = new ObjectResult(new ProblemDetails
            {
                Title = "Auth.PermissionDenied",
                Detail = "The teacher has not allowed you to do this.",
                Status = StatusCodes.Status403Forbidden,
            })
            { StatusCode = StatusCodes.Status403Forbidden };
        }
    }
}
