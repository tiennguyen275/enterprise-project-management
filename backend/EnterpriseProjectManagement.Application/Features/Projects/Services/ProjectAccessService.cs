using EnterpriseProjectManagement.Application.Common.Interfaces;
using EnterpriseProjectManagement.Domain.Entities;

namespace EnterpriseProjectManagement.Application.Features.Projects.Services;

public enum ProjectResource
{
    Project,
    Task,
    MeetingNote,
    StatusReport
}

public enum ProjectAccessLevel
{
    Member,
    Manager
}

public interface IProjectAccessService
{
    Task EnsureAccessAsync(
        ProjectResource resource,
        Guid resourceId,
        Guid userId,
        ProjectAccessLevel level = ProjectAccessLevel.Member,
        CancellationToken cancellationToken = default);
}

public class ProjectAccessService : IProjectAccessService
{
    private readonly IProjectService _projectService;
    private readonly IRepository<Project> _projectRepository;
    private readonly IRepository<ProjectTask> _taskRepository;
    private readonly IRepository<MeetingNote> _noteRepository;
    private readonly IRepository<ProjectStatusReport> _reportRepository;

    public ProjectAccessService(
        IProjectService projectService,
        IRepository<Project> projectRepository,
        IRepository<ProjectTask> taskRepository,
        IRepository<MeetingNote> noteRepository,
        IRepository<ProjectStatusReport> reportRepository)
    {
        _projectService = projectService;
        _projectRepository = projectRepository;
        _taskRepository = taskRepository;
        _noteRepository = noteRepository;
        _reportRepository = reportRepository;
    }

    public async Task EnsureAccessAsync(
        ProjectResource resource,
        Guid resourceId,
        Guid userId,
        ProjectAccessLevel level = ProjectAccessLevel.Member,
        CancellationToken cancellationToken = default)
    {
        var projectId = await ResolveProjectIdAsync(resource, resourceId, cancellationToken);
        if (await _projectRepository.GetByIdAsync(projectId, cancellationToken) == null)
        {
            throw new KeyNotFoundException("Không tìm thấy dự án.");
        }

        var allowed = level == ProjectAccessLevel.Manager
            ? await _projectService.CanUserManageProjectAsync(projectId, userId, cancellationToken)
            : await _projectService.CanUserAccessProjectAsync(projectId, userId, cancellationToken);

        if (!allowed)
        {
            throw new UnauthorizedAccessException(level == ProjectAccessLevel.Manager
                ? "Chỉ Quản trị viên hoặc Quản lý dự án mới có quyền thực hiện thao tác này."
                : "Bạn không có quyền truy cập dự án này.");
        }
    }

    private async Task<Guid> ResolveProjectIdAsync(ProjectResource resource, Guid resourceId, CancellationToken cancellationToken)
    {
        return resource switch
        {
            ProjectResource.Project => resourceId,
            ProjectResource.Task => (await _taskRepository.GetByIdAsync(resourceId, cancellationToken))?.ProjectId
                ?? throw new KeyNotFoundException("Không tìm thấy công việc."),
            ProjectResource.MeetingNote => (await _noteRepository.GetByIdAsync(resourceId, cancellationToken))?.ProjectId
                ?? throw new KeyNotFoundException("Không tìm thấy biên bản cuộc họp."),
            ProjectResource.StatusReport => (await _reportRepository.GetByIdAsync(resourceId, cancellationToken))?.ProjectId
                ?? throw new KeyNotFoundException("Không tìm thấy báo cáo tiến độ."),
            _ => throw new ArgumentOutOfRangeException(nameof(resource), resource, null)
        };
    }
}
