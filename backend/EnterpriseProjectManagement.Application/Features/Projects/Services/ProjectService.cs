using EnterpriseProjectManagement.Application.Common.Interfaces;
using EnterpriseProjectManagement.Application.Features.Projects.DTOs;
using EnterpriseProjectManagement.Domain.Entities;
using EnterpriseProjectManagement.Domain.Enums;

namespace EnterpriseProjectManagement.Application.Features.Projects.Services;

public interface IProjectService
{
    Task<IReadOnlyList<ProjectResponseDto>> GetUserProjectsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ProjectResponseDto?> GetProjectByIdAsync(Guid projectId, CancellationToken cancellationToken = default);
    Task<ProjectResponseDto> CreateProjectAsync(Guid creatorUserId, CreateProjectRequestDto request, CancellationToken cancellationToken = default);
    Task<ProjectResponseDto> UpdateProjectAsync(Guid projectId, UpdateProjectRequestDto request, CancellationToken cancellationToken = default);
    Task DeleteProjectAsync(Guid projectId, CancellationToken cancellationToken = default);
    Task<ProjectMemberDto> AddMemberAsync(Guid projectId, string email, ProjectRole role, CancellationToken cancellationToken = default);
    Task<ProjectMemberDto> UpdateMemberRoleAsync(Guid projectId, Guid memberUserId, ProjectRole role, CancellationToken cancellationToken = default);
    Task RemoveMemberAsync(Guid projectId, Guid memberUserId, Guid requesterUserId, CancellationToken cancellationToken = default);
    Task<bool> CanUserAccessProjectAsync(Guid projectId, Guid userId, CancellationToken cancellationToken = default);
    Task<bool> CanUserContributeAsync(Guid projectId, Guid userId, CancellationToken cancellationToken = default);
    Task<bool> CanUserManageProjectAsync(Guid projectId, Guid userId, CancellationToken cancellationToken = default);
    Task<ProjectAnalyticsDto> GetProjectAnalyticsAsync(Guid projectId, CancellationToken cancellationToken = default);
}

public class ProjectService : IProjectService
{
    private const int MaxProjectCodeLength = 40;

    private readonly IRepository<Project> _projectRepository;
    private readonly IRepository<ProjectMember> _memberRepository;
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<ProjectTask> _taskRepository;
    private readonly IUnitOfWork _unitOfWork;

    public ProjectService(
        IRepository<Project> projectRepository,
        IRepository<ProjectMember> memberRepository,
        IRepository<User> userRepository,
        IRepository<ProjectTask> taskRepository,
        IUnitOfWork unitOfWork)
    {
        _projectRepository = projectRepository;
        _memberRepository = memberRepository;
        _userRepository = userRepository;
        _taskRepository = taskRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<ProjectResponseDto>> GetUserProjectsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var currentUser = await _userRepository.GetByIdAsync(userId, cancellationToken);
        IReadOnlyList<Project> projects;
        HashSet<Guid> projectIds;

        if (currentUser?.SystemRole == SystemRole.Admin)
        {
            projects = (await _projectRepository.GetAllAsync(cancellationToken))
                .OrderByDescending(p => p.CreatedAt)
                .ToList();
            projectIds = projects.Select(p => p.Id).ToHashSet();
        }
        else
        {
            var memberships = await _memberRepository.FindAsync(m => m.UserId == userId, cancellationToken);
            projectIds = memberships.Select(m => m.ProjectId).ToHashSet();
            projects = (await _projectRepository.FindAsync(p => projectIds.Contains(p.Id), cancellationToken))
                .OrderByDescending(p => p.CreatedAt)
                .ToList();
        }

        var tasks = projectIds.Count > 0
            ? await _taskRepository.FindAsync(t => projectIds.Contains(t.ProjectId) && t.ParentTaskId == null, cancellationToken)
            : Array.Empty<ProjectTask>();

        var allMembers = projectIds.Count > 0
            ? await _memberRepository.FindAsync(m => projectIds.Contains(m.ProjectId), cancellationToken)
            : Array.Empty<ProjectMember>();

        var memberUserIds = allMembers.Select(m => m.UserId).Distinct().ToList();
        var memberUsers = memberUserIds.Count > 0
            ? await _userRepository.FindAsync(u => memberUserIds.Contains(u.Id), cancellationToken)
            : Array.Empty<User>();
        var userMap = memberUsers.ToDictionary(u => u.Id, u => u);

        var membersByProject = allMembers
            .GroupBy(m => m.ProjectId)
            .ToDictionary(
                g => g.Key,
                g => g
                    .Where(m => userMap.ContainsKey(m.UserId))
                    .Select(m =>
                    {
                        var u = userMap[m.UserId];
                        return new ProjectMemberDto(u.Id, u.FullName, u.Email, m.Role, u.AvatarUrl);
                    })
                    .ToList()
            );

        var result = new List<ProjectResponseDto>();
        foreach (var project in projects)
        {
            var projectTasks = tasks.Where(t => t.ProjectId == project.Id).ToList();
            var totalTasks = projectTasks.Count;
            var completedTasks = projectTasks.Count(t => t.Status == ProjectTaskStatus.Done);
            var projectMembers = membersByProject.TryGetValue(project.Id, out var mList)
                ? mList
                : new List<ProjectMemberDto>();

            result.Add(new ProjectResponseDto(
                project.Id,
                project.Name,
                project.Code,
                project.Description,
                project.Status,
                project.StartDate,
                project.EndDate,
                project.CreatedAt,
                totalTasks,
                completedTasks,
                projectMembers
            ));
        }

        return result;
    }

    public async Task<ProjectResponseDto?> GetProjectByIdAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var project = await _projectRepository.GetByIdAsync(projectId, cancellationToken);
        if (project == null) return null;

        var members = await _memberRepository.FindAsync(m => m.ProjectId == projectId, cancellationToken);
        var memberUserIds = members.Select(m => m.UserId).Distinct().ToList();
        var users = memberUserIds.Count > 0
            ? await _userRepository.FindAsync(u => memberUserIds.Contains(u.Id), cancellationToken)
            : Array.Empty<User>();
        var tasks = await _taskRepository.FindAsync(t => t.ProjectId == projectId && t.ParentTaskId == null, cancellationToken);

        var memberDtos = (from m in members
                          join u in users on m.UserId equals u.Id
                          select new ProjectMemberDto(u.Id, u.FullName, u.Email, m.Role, u.AvatarUrl)).ToList();

        var totalTasks = tasks.Count;
        var completedTasks = tasks.Count(t => t.Status == ProjectTaskStatus.Done);

        return new ProjectResponseDto(
            project.Id,
            project.Name,
            project.Code,
            project.Description,
            project.Status,
            project.StartDate,
            project.EndDate,
            project.CreatedAt,
            totalTasks,
            completedTasks,
            memberDtos
        );
    }

    public async Task<ProjectResponseDto> CreateProjectAsync(Guid creatorUserId, CreateProjectRequestDto request, CancellationToken cancellationToken = default)
    {
        ValidateProjectDetails(request.Name, request.StartDate ?? DateTime.UtcNow, request.EndDate);
        if (string.IsNullOrWhiteSpace(request.Code) || request.Code.Trim().Length > MaxProjectCodeLength)
        {
            throw new InvalidOperationException($"Mã dự án phải có từ 1 đến {MaxProjectCodeLength} ký tự.");
        }

        var code = request.Code.Trim().ToUpper();
        var existing = await _projectRepository.FindAsync(p => p.Code.ToUpper() == code, cancellationToken);
        if (existing.Any())
        {
            throw new InvalidOperationException($"Mã dự án '{code}' đã tồn tại.");
        }

        var deleted = await _projectRepository.FindDeletedAsync(p => p.Code.ToUpper() == code, cancellationToken);
        if (deleted.Any())
        {
            throw new InvalidOperationException($"Mã dự án '{code}' thuộc một dự án đã xóa. Vui lòng chọn mã khác.");
        }

        var project = new Project
        {
            Name = request.Name.Trim(),
            Code = code,
            Description = request.Description,
            Status = ProjectStatus.Active,
            StartDate = request.StartDate ?? DateTime.UtcNow,
            EndDate = request.EndDate
        };

        await _projectRepository.AddAsync(project, cancellationToken);

        var member = new ProjectMember
        {
            ProjectId = project.Id,
            UserId = creatorUserId,
            Role = ProjectRole.Owner
        };
        await _memberRepository.AddAsync(member, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new ProjectResponseDto(
            project.Id,
            project.Name,
            project.Code,
            project.Description,
            project.Status,
            project.StartDate,
            project.EndDate,
            project.CreatedAt,
            0,
            0,
            new List<ProjectMemberDto>()
        );
    }

    public async Task<ProjectResponseDto> UpdateProjectAsync(Guid projectId, UpdateProjectRequestDto request, CancellationToken cancellationToken = default)
    {
        var project = await _projectRepository.GetByIdAsync(projectId, cancellationToken);
        if (project == null) throw new KeyNotFoundException("Không tìm thấy dự án.");

        ValidateProjectDetails(request.Name, request.StartDate, request.EndDate);
        if (!Enum.IsDefined(request.Status))
        {
            throw new InvalidOperationException("Trạng thái dự án không hợp lệ.");
        }

        project.Name = request.Name.Trim();
        project.Description = request.Description;
        project.Status = request.Status;
        project.StartDate = request.StartDate;
        project.EndDate = request.EndDate;

        await _projectRepository.UpdateAsync(project, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return (await GetProjectByIdAsync(projectId, cancellationToken))!;
    }

    public async Task DeleteProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var project = await _projectRepository.GetByIdAsync(projectId, cancellationToken);
        if (project != null)
        {
            await _projectRepository.DeleteAsync(project, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<ProjectMemberDto> AddMemberAsync(Guid projectId, string email, ProjectRole role, CancellationToken cancellationToken = default)
    {
        if (role == ProjectRole.Owner || !Enum.IsDefined(role))
        {
            throw new InvalidOperationException("Vai trò dự án không hợp lệ.");
        }

        var users = await _userRepository.FindAsync(u => u.Email.ToLower() == email.Trim().ToLower(), cancellationToken);
        var user = users.FirstOrDefault();
        if (user == null)
        {
            throw new KeyNotFoundException($"Không tìm thấy người dùng có email '{email}'.");
        }

        var existing = await _memberRepository.FindAsync(m => m.ProjectId == projectId && m.UserId == user.Id, cancellationToken);
        if (existing.Any())
        {
            throw new InvalidOperationException("Thành viên này đã ở trong dự án.");
        }

        if (role == ProjectRole.Viewer)
        {
            await ReleaseTasksForViewerAsync(projectId, user, cancellationToken);
        }

        var former = await _memberRepository.FindDeletedAsync(m => m.ProjectId == projectId && m.UserId == user.Id, cancellationToken);
        var member = former.FirstOrDefault();
        if (member != null)
        {
            member.IsDeleted = false;
            member.Role = role;
            await _memberRepository.UpdateAsync(member, cancellationToken);
        }
        else
        {
            await _memberRepository.AddAsync(
                new ProjectMember { ProjectId = projectId, UserId = user.Id, Role = role },
                cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new ProjectMemberDto(user.Id, user.FullName, user.Email, role, user.AvatarUrl);
    }

    public async Task<bool> CanUserAccessProjectAsync(Guid projectId, Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null || !user.IsActive) return false;
        if (user.SystemRole == SystemRole.Admin) return true;

        var memberships = await _memberRepository.FindAsync(m => m.ProjectId == projectId && m.UserId == userId, cancellationToken);
        return memberships.Any();
    }

    public async Task<bool> CanUserContributeAsync(Guid projectId, Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null || !user.IsActive) return false;
        if (user.SystemRole == SystemRole.Admin) return true;

        var memberships = await _memberRepository.FindAsync(m => m.ProjectId == projectId && m.UserId == userId, cancellationToken);
        return memberships.Any(m => m.Role != ProjectRole.Viewer);
    }

    public async Task<bool> CanUserManageProjectAsync(Guid projectId, Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null || !user.IsActive) return false;
        if (user.SystemRole == SystemRole.Admin) return true;

        var memberships = await _memberRepository.FindAsync(m => m.ProjectId == projectId && m.UserId == userId, cancellationToken);
        return memberships.Any(m => m.Role == ProjectRole.Owner || m.Role == ProjectRole.ProjectManager);
    }

    private static void ValidateProjectDetails(string? name, DateTime? startDate, DateTime? endDate)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
        {
            throw new InvalidOperationException("Tên dự án phải có từ 1 đến 200 ký tự.");
        }

        if (startDate.HasValue && endDate.HasValue && endDate.Value.Date < startDate.Value.Date)
        {
            throw new InvalidOperationException("Ngày kết thúc không được trước ngày bắt đầu.");
        }
    }

    private async Task ReleaseTasksForViewerAsync(Guid projectId, User user, CancellationToken cancellationToken)
    {
        var openTasks = await _taskRepository.FindAsync(
            t => t.ProjectId == projectId && t.AssigneeId == user.Id && t.Status != ProjectTaskStatus.Done, cancellationToken);
        var rootTaskCount = openTasks.Count(t => t.ParentTaskId == null);
        if (rootTaskCount > 0)
        {
            throw new InvalidOperationException(
                $"{user.FullName} còn {rootTaskCount} công việc chưa hoàn thành. Vui lòng giao lại cho người khác trước khi đặt vai trò Người xem.");
        }

        foreach (var subtask in openTasks)
        {
            subtask.AssigneeId = null;
            await _taskRepository.UpdateAsync(subtask, cancellationToken);
        }
    }

    public async Task<ProjectMemberDto> UpdateMemberRoleAsync(Guid projectId, Guid memberUserId, ProjectRole role, CancellationToken cancellationToken = default)
    {
        if (role == ProjectRole.Owner || !Enum.IsDefined(role))
        {
            throw new InvalidOperationException("Vai trò dự án không hợp lệ.");
        }

        var memberships = await _memberRepository.FindAsync(m => m.ProjectId == projectId && m.UserId == memberUserId, cancellationToken);
        var user = await _userRepository.GetByIdAsync(memberUserId, cancellationToken);
        var member = memberships.FirstOrDefault();
        if (member == null || user == null)
        {
            throw new KeyNotFoundException("Thành viên không thuộc dự án này.");
        }

        if (member.Role == ProjectRole.Owner)
        {
            throw new InvalidOperationException("Không thể đổi vai trò của Chủ sở hữu dự án.");
        }

        if (role == ProjectRole.Viewer && member.Role != ProjectRole.Viewer)
        {
            await ReleaseTasksForViewerAsync(projectId, user, cancellationToken);
        }

        member.Role = role;
        await _memberRepository.UpdateAsync(member, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return new ProjectMemberDto(user.Id, user.FullName, user.Email, role, user.AvatarUrl);
    }

    public async Task RemoveMemberAsync(Guid projectId, Guid memberUserId, Guid requesterUserId, CancellationToken cancellationToken = default)
    {
        var canManage = await CanUserManageProjectAsync(projectId, requesterUserId, cancellationToken);
        if (!canManage)
        {
            throw new UnauthorizedAccessException("Chỉ Quản trị viên hoặc Quản lý dự án mới có quyền gỡ thành viên.");
        }

        var memberships = await _memberRepository.FindAsync(m => m.ProjectId == projectId && m.UserId == memberUserId, cancellationToken);
        var target = memberships.FirstOrDefault()
            ?? throw new KeyNotFoundException("Thành viên không thuộc dự án này.");

        if (target.Role == ProjectRole.Owner)
        {
            throw new InvalidOperationException("Không thể gỡ Chủ sở hữu (Owner) khỏi dự án.");
        }

        await _memberRepository.DeleteAsync(target, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<ProjectAnalyticsDto> GetProjectAnalyticsAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var project = await _projectRepository.GetByIdAsync(projectId, cancellationToken);
        if (project == null) throw new KeyNotFoundException("Không tìm thấy dự án.");

        var tasks = await _taskRepository.FindAsync(t => t.ProjectId == projectId && t.ParentTaskId == null, cancellationToken);
        var members = await _memberRepository.FindAsync(m => m.ProjectId == projectId, cancellationToken);
        var memberUserIds = members.Select(m => m.UserId).Distinct().ToList();
        var users = memberUserIds.Count > 0
            ? await _userRepository.FindAsync(u => memberUserIds.Contains(u.Id), cancellationToken)
            : Array.Empty<User>();

        var totalTasks = tasks.Count;
        var todoTasks = tasks.Count(t => t.Status == ProjectTaskStatus.Todo);
        var inProgressTasks = tasks.Count(t => t.Status == ProjectTaskStatus.InProgress);
        var inReviewTasks = tasks.Count(t => t.Status == ProjectTaskStatus.InReview);
        var doneTasks = tasks.Count(t => t.Status == ProjectTaskStatus.Done);

        var completionRate = totalTasks > 0 ? Math.Round((decimal)doneTasks / totalTasks * 100, 1) : 0;

        var memberAllocations = new List<MemberTaskAllocationDto>();
        foreach (var m in members)
        {
            var user = users.FirstOrDefault(u => u.Id == m.UserId);
            if (user == null) continue;

            var memberTasks = tasks.Where(t => t.AssigneeId == user.Id).ToList();
            var memberTotal = memberTasks.Count;
            var memberDone = memberTasks.Count(t => t.Status == ProjectTaskStatus.Done);
            var allocation = totalTasks > 0 ? Math.Round((decimal)memberTotal / totalTasks * 100, 1) : 0;

            memberAllocations.Add(new MemberTaskAllocationDto(
                user.Id,
                user.FullName,
                user.Email,
                memberTotal,
                memberDone,
                allocation
            ));
        }

        return new ProjectAnalyticsDto(
            project.Id,
            project.Name,
            totalTasks,
            todoTasks,
            inProgressTasks,
            inReviewTasks,
            doneTasks,
            completionRate,
            memberAllocations
        );
    }
}
