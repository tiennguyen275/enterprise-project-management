using System.Security.Claims;
using EnterpriseProjectManagement.Application.Common.Interfaces;
using EnterpriseProjectManagement.Application.Features.Projects.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace EnterpriseProjectManagement.Api.Authorization;

[AttributeUsage(AttributeTargets.Method)]
public sealed class ProjectAccessAttribute : Attribute, IAsyncActionFilter
{
    public ProjectAccessAttribute(ProjectResource resource, string argumentName)
    {
        Resource = resource;
        ArgumentName = argumentName;
    }

    public ProjectResource Resource { get; }

    public string ArgumentName { get; }

    public ProjectAccessLevel Level { get; init; } = ProjectAccessLevel.Member;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var user = context.HttpContext.User;
        var userIdClaim = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        if (!Guid.TryParse(userIdClaim, out var userId))
        {
            context.Result = new UnauthorizedObjectResult(new { message = "Phiên đăng nhập không hợp lệ." });
            return;
        }

        context.ActionArguments.TryGetValue(ArgumentName, out var argument);
        Guid? resourceId = argument switch
        {
            Guid id => id,
            IProjectScopedRequest request => request.ProjectId,
            _ => null
        };

        if (resourceId is null)
        {
            context.Result = new BadRequestObjectResult(new { message = "Yêu cầu không hợp lệ." });
            return;
        }

        var accessService = context.HttpContext.RequestServices.GetRequiredService<IProjectAccessService>();
        try
        {
            await accessService.EnsureAccessAsync(Resource, resourceId.Value, userId, Level, context.HttpContext.RequestAborted);
        }
        catch (UnauthorizedAccessException ex)
        {
            context.Result = new ObjectResult(new { message = ex.Message }) { StatusCode = StatusCodes.Status403Forbidden };
            return;
        }
        catch (KeyNotFoundException ex)
        {
            context.Result = new NotFoundObjectResult(new { message = ex.Message });
            return;
        }

        await next();
    }
}
