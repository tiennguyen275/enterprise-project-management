using System.Security.Claims;
using EnterpriseProjectManagement.Api.Authorization;
using EnterpriseProjectManagement.Application.Common.Interfaces;
using EnterpriseProjectManagement.Application.Features.Activities.Services;
using EnterpriseProjectManagement.Application.Features.Notifications.Services;
using EnterpriseProjectManagement.Application.Features.Projects.DTOs;
using EnterpriseProjectManagement.Application.Features.Projects.Services;
using EnterpriseProjectManagement.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseProjectManagement.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ProjectsController : ControllerBase
{
    private readonly IProjectService _projectService;
    private readonly IActivityLogService _activityLogService;
    private readonly INotificationService _notificationService;
    private readonly IRealtimeNotificationService _realtimeNotificationService;

    public ProjectsController(
        IProjectService projectService,
        IActivityLogService activityLogService,
        INotificationService notificationService,
        IRealtimeNotificationService realtimeNotificationService)
    {
        _projectService = projectService;
        _activityLogService = activityLogService;
        _notificationService = notificationService;
        _realtimeNotificationService = realtimeNotificationService;
    }

    private Guid GetCurrentUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value 
            ?? User.FindFirst("sub")?.Value;
        return Guid.Parse(claim!);
    }

    [HttpGet]
    public async Task<IActionResult> GetMyProjects(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var projects = await _projectService.GetUserProjectsAsync(userId, cancellationToken);
        return Ok(projects);
    }

    [HttpGet("{id:guid}")]
    [ProjectAccess(ProjectResource.Project, "id")]
    public async Task<IActionResult> GetProjectById(Guid id, CancellationToken cancellationToken)
    {
        var project = await _projectService.GetProjectByIdAsync(id, cancellationToken);
        if (project == null) return NotFound(new { message = "Không tìm thấy dự án." });
        return Ok(project);
    }

    [HttpPost]
    public async Task<IActionResult> CreateProject([FromBody] CreateProjectRequestDto request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = GetCurrentUserId();
            var project = await _projectService.CreateProjectAsync(userId, request, cancellationToken);
            await _activityLogService.LogAsync(
                project.Id,
                userId,
                "project_created",
                project.Code,
                $"Khởi tạo dự án \"{project.Name}\"",
                cancellationToken);
            return CreatedAtAction(nameof(GetProjectById), new { id = project.Id }, project);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("{id:guid}")]
    [ProjectAccess(ProjectResource.Project, "id", Level = ProjectAccessLevel.Manager)]
    public async Task<IActionResult> UpdateProject(Guid id, [FromBody] UpdateProjectRequestDto request, CancellationToken cancellationToken)
    {
        try
        {
            var actorId = GetCurrentUserId();
            var project = await _projectService.UpdateProjectAsync(id, request, cancellationToken);
            await _activityLogService.LogAsync(
                id,
                actorId,
                "project_updated",
                project.Code,
                $"Cập nhật thông tin dự án \"{project.Name}\"",
                cancellationToken);
            return Ok(project);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("{id:guid}")]
    [ProjectAccess(ProjectResource.Project, "id", Level = ProjectAccessLevel.Manager)]
    public async Task<IActionResult> DeleteProject(Guid id, CancellationToken cancellationToken)
    {
        await _projectService.DeleteProjectAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/members")]
    [ProjectAccess(ProjectResource.Project, "id", Level = ProjectAccessLevel.Manager)]
    public async Task<IActionResult> AddMember(Guid id, [FromQuery] string email, [FromQuery] ProjectRole role, CancellationToken cancellationToken)
    {
        try
        {
            var actorId = GetCurrentUserId();
            var addedMember = await _projectService.AddMemberAsync(id, email, role, cancellationToken);
            var project = await _projectService.GetProjectByIdAsync(id, cancellationToken);

            await _activityLogService.LogAsync(
                id,
                actorId,
                "member_added",
                project?.Code,
                $"Mời {addedMember.FullName} tham gia dự án với vai trò {FormatRole(role)}",
                cancellationToken);

            if (addedMember.UserId != actorId && project != null)
            {
                await _notificationService.CreateNotificationAsync(
                    addedMember.UserId,
                    "Bạn được mời vào dự án mới",
                    $"Bạn đã được thêm vào dự án \"{project.Name}\" ({project.Code}).",
                    "member_added",
                    $"/projects/{project.Id}",
                    actorId,
                    cancellationToken);
            }

            await _realtimeNotificationService.NotifyProjectDataChangedAsync(id, "members", cancellationToken);
            return Ok(new { message = "Đã thêm thành viên vào dự án thành công." });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    private static string FormatRole(ProjectRole role) => role switch
    {
        ProjectRole.ProjectManager => "Quản lý dự án",
        ProjectRole.Viewer => "Người xem",
        _ => "Thành viên thực hiện"
    };

    [HttpPatch("{id:guid}/members/{memberUserId:guid}/role")]
    [ProjectAccess(ProjectResource.Project, "id", Level = ProjectAccessLevel.Manager)]
    public async Task<IActionResult> UpdateMemberRole(Guid id, Guid memberUserId, [FromBody] UpdateMemberRoleRequestDto request, CancellationToken cancellationToken)
    {
        try
        {
            var member = await _projectService.UpdateMemberRoleAsync(id, memberUserId, request.Role, cancellationToken);
            var project = await _projectService.GetProjectByIdAsync(id, cancellationToken);
            await _activityLogService.LogAsync(
                id,
                GetCurrentUserId(),
                "member_role_changed",
                project?.Code,
                $"Đổi vai trò của {member.FullName} thành {FormatRole(member.Role)}",
                cancellationToken);
            await _realtimeNotificationService.NotifyProjectDataChangedAsync(id, "members", cancellationToken);
            return Ok(member);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("{id:guid}/members/{memberUserId:guid}")]
    [ProjectAccess(ProjectResource.Project, "id", Level = ProjectAccessLevel.Manager)]
    public async Task<IActionResult> RemoveMember(Guid id, Guid memberUserId, CancellationToken cancellationToken)
    {
        try
        {
            var actorId = GetCurrentUserId();
            var project = await _projectService.GetProjectByIdAsync(id, cancellationToken);
            var removedMember = project?.Members.FirstOrDefault(m => m.UserId == memberUserId);
            await _projectService.RemoveMemberAsync(id, memberUserId, actorId, cancellationToken);
            await _realtimeNotificationService.NotifyProjectDataChangedAsync(id, "members", CancellationToken.None);
            if (!await _projectService.CanUserAccessProjectAsync(id, memberUserId, CancellationToken.None))
            {
                await _realtimeNotificationService.RemoveUserFromProjectAsync(id, memberUserId, CancellationToken.None);
            }

            await _activityLogService.LogAsync(
                id,
                actorId,
                "member_removed",
                project?.Code,
                $"Gỡ {removedMember?.FullName ?? "một thành viên"} khỏi dự án",
                cancellationToken);
            return NoContent();
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("{id:guid}/activities")]
    [ProjectAccess(ProjectResource.Project, "id")]
    public async Task<IActionResult> GetProjectActivities(Guid id, [FromQuery] int limit = 40, CancellationToken cancellationToken = default)
    {
        try
        {
            var requesterId = GetCurrentUserId();
            var items = await _activityLogService.GetProjectActivitiesAsync(id, requesterId, limit, cancellationToken);
            return Ok(items);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
        }
    }

    [HttpGet("{id:guid}/analytics")]
    [ProjectAccess(ProjectResource.Project, "id")]
    public async Task<IActionResult> GetProjectAnalytics(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var analytics = await _projectService.GetProjectAnalyticsAsync(id, cancellationToken);
            return Ok(analytics);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }
}
