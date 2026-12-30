using EnterpriseProjectManagement.Application.Features.Projects.DTOs;
using EnterpriseProjectManagement.Application.Features.Projects.Services;
using EnterpriseProjectManagement.Application.Features.Tasks.DTOs;
using EnterpriseProjectManagement.Application.Features.Tasks.Services;
using EnterpriseProjectManagement.Domain.Entities;
using EnterpriseProjectManagement.Domain.Enums;
using EnterpriseProjectManagement.Tests.TestDoubles;

namespace EnterpriseProjectManagement.Tests;

public class ProjectMemberAndValidationTests
{
    private readonly User _owner = new() { Email = "owner@epms.vn", FullName = "Owner" };
    private readonly User _member = new() { Email = "member@epms.vn", FullName = "Member" };
    private readonly Project _project = new() { Name = "Dự án A", Code = "PRJ-A" };
    private readonly Project _deletedProject = new() { Name = "Dự án B", Code = "PRJ-B", IsDeleted = true };
    private readonly InMemoryRepository<ProjectMember> _members;
    private readonly InMemoryRepository<ProjectTask> _tasks = new();
    private readonly ProjectService _service;

    public ProjectMemberAndValidationTests()
    {
        _members = new InMemoryRepository<ProjectMember>(new[]
        {
            new ProjectMember { ProjectId = _project.Id, UserId = _owner.Id, Role = ProjectRole.Owner },
            new ProjectMember { ProjectId = _project.Id, UserId = _member.Id, Role = ProjectRole.Member }
        });
        _service = new ProjectService(
            new InMemoryRepository<Project>(new[] { _project, _deletedProject }),
            _members,
            new InMemoryRepository<User>(new[] { _owner, _member }),
            _tasks,
            new FakeUnitOfWork());
    }

    [Fact]
    public async Task AddMember_RestoresTheFormerMembershipWithTheNewRole()
    {
        await _service.RemoveMemberAsync(_project.Id, _member.Id, _owner.Id);
        Assert.False(await _service.CanUserAccessProjectAsync(_project.Id, _member.Id));

        await _service.AddMemberAsync(_project.Id, _member.Email, ProjectRole.Viewer);

        var membership = Assert.Single(await _members.FindAsync(m => m.UserId == _member.Id));
        Assert.Equal(ProjectRole.Viewer, membership.Role);
        Assert.Empty(await _members.FindDeletedAsync(m => m.UserId == _member.Id));
    }

    [Fact]
    public async Task UpdateMemberRole_ChangesPermissionsButNeverTheOwner()
    {
        await _service.UpdateMemberRoleAsync(_project.Id, _member.Id, ProjectRole.Viewer);

        Assert.True(await _service.CanUserAccessProjectAsync(_project.Id, _member.Id));
        Assert.False(await _service.CanUserContributeAsync(_project.Id, _member.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateMemberRoleAsync(_project.Id, _owner.Id, ProjectRole.Member));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateMemberRoleAsync(_project.Id, _member.Id, ProjectRole.Owner));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.UpdateMemberRoleAsync(_project.Id, Guid.NewGuid(), ProjectRole.Member));
    }

    [Theory]
    [InlineData("  ", "NEW", 1)]
    [InlineData("Dự án mới", " ", 1)]
    [InlineData("Dự án mới", "NEW", -1)]
    [InlineData("Dự án mới", "ABCDEFGHIJABCDEFGHIJABCDEFGHIJABCDEFGHIJA", 1)]
    [InlineData("Dự án mới", " prj-a ", 1)]
    [InlineData("Dự án mới", "prj-b", 1)]
    public async Task CreateProject_RejectsInvalidDetails(string name, string code, int durationDays)
    {
        var start = new DateTime(2026, 1, 10);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateProjectAsync(
            _owner.Id, new CreateProjectRequestDto(name, code, null, start, start.AddDays(durationDays))));
    }

    [Fact]
    public async Task UpdateProject_RejectsInvalidDetailsWithoutChangingTheProject()
    {
        var start = new DateTime(2026, 1, 10);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateProjectAsync(
            _project.Id, new UpdateProjectRequestDto("Tên mới", null, ProjectStatus.Active, start, start.AddDays(-1))));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateProjectAsync(
            _project.Id, new UpdateProjectRequestDto("Tên mới", null, (ProjectStatus)99, null, null)));
        Assert.Equal("Dự án A", _project.Name);
    }

    [Fact]
    public async Task UpdateTaskStatus_ChangesOnlyTheStatus()
    {
        var task = new ProjectTask
        {
            ProjectId = _project.Id, TaskCode = "PRJ-A-1", Title = "Việc", Description = "Mô tả",
            Priority = TaskPriority.High, EstimatedHours = 8, AssigneeId = _member.Id
        };
        var service = CreateTaskService(task);

        var updated = await service.UpdateTaskStatusAsync(task.Id, ProjectTaskStatus.Done);

        Assert.Equal(ProjectTaskStatus.Done, updated.Status);
        Assert.Equal(("Mô tả", TaskPriority.High, 8m, _member.Id), (updated.Description, updated.Priority, updated.EstimatedHours, updated.AssigneeId));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateTaskStatusAsync(task.Id, (ProjectTaskStatus)99));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.UpdateTaskStatusAsync(Guid.NewGuid(), ProjectTaskStatus.Done));
    }

    [Fact]
    public async Task CreateTask_RejectsAViewerAsAssignee()
    {
        await _service.UpdateMemberRoleAsync(_project.Id, _member.Id, ProjectRole.Viewer);

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateTaskService().CreateTaskAsync(
            _owner.Id, new CreateTaskRequestDto(_project.Id, "Việc", null, TaskPriority.Medium, null, null, _member.Id, null)));
    }

    [Fact]
    public async Task UpdateMemberRole_RequiresOpenTasksToBeReassignedBeforeBecomingAViewer()
    {
        var task = new ProjectTask { ProjectId = _project.Id, TaskCode = "PRJ-A-1", Title = "Việc", AssigneeId = _member.Id };
        await _tasks.AddAsync(task);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateMemberRoleAsync(_project.Id, _member.Id, ProjectRole.Viewer));

        await _service.RemoveMemberAsync(_project.Id, _member.Id, _owner.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.AddMemberAsync(_project.Id, _member.Email, ProjectRole.Viewer));
        Assert.False(await _service.CanUserAccessProjectAsync(_project.Id, _member.Id));

        await _service.AddMemberAsync(_project.Id, _member.Email, ProjectRole.Member);
        task.Status = ProjectTaskStatus.Done;
        await _service.UpdateMemberRoleAsync(_project.Id, _member.Id, ProjectRole.Viewer);

        Assert.False(await _service.CanUserContributeAsync(_project.Id, _member.Id));
    }

    [Fact]
    public async Task UpdateMemberRole_ReleasesOpenSubtasksOfTasksAssignedToSomeoneElse()
    {
        var parent = new ProjectTask { ProjectId = _project.Id, TaskCode = "PRJ-A-1", Title = "Việc", AssigneeId = _owner.Id };
        var open = new ProjectTask { ProjectId = _project.Id, TaskCode = "PRJ-A-2", Title = "Việc con", ParentTaskId = parent.Id, AssigneeId = _member.Id };
        var done = new ProjectTask { ProjectId = _project.Id, TaskCode = "PRJ-A-3", Title = "Việc con", ParentTaskId = parent.Id, AssigneeId = _member.Id, Status = ProjectTaskStatus.Done };
        foreach (var task in new[] { parent, open, done })
        {
            await _tasks.AddAsync(task);
        }

        await _service.UpdateMemberRoleAsync(_project.Id, _member.Id, ProjectRole.Viewer);

        Assert.Equal((_owner.Id, null, _member.Id), (parent.AssigneeId, open.AssigneeId, done.AssigneeId));
    }

    [Fact]
    public async Task CreateAndUpdateTask_RejectAnUndefinedPriorityOrStatus()
    {
        var task = new ProjectTask { ProjectId = _project.Id, TaskCode = "PRJ-A-1", Title = "Việc" };
        var service = CreateTaskService(task);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateTaskAsync(
            _owner.Id, new CreateTaskRequestDto(_project.Id, "Việc", null, (TaskPriority)99, null, null, null, null)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateTaskAsync(
            task.Id, new UpdateTaskRequestDto("Việc", null, ProjectTaskStatus.Todo, (TaskPriority)99, null, null, null, null)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateTaskAsync(
            task.Id, new UpdateTaskRequestDto("Việc", null, (ProjectTaskStatus)99, TaskPriority.Low, null, null, null, null)));
    }

    [Theory]
    [InlineData(ProjectRole.Member, true)]
    [InlineData(ProjectRole.Viewer, false)]
    public async Task GetMyTasks_MarksTasksAsReadOnlyForViewers(ProjectRole role, bool expectedCanEdit)
    {
        await _service.UpdateMemberRoleAsync(_project.Id, _member.Id, role);
        var service = CreateTaskService(new ProjectTask { ProjectId = _project.Id, TaskCode = "PRJ-A-1", Title = "Việc", AssigneeId = _member.Id });

        var task = Assert.Single(await service.GetMyTasksAsync(_member.Id));

        Assert.Equal(expectedCanEdit, task.CanEdit);
    }

    private TaskService CreateTaskService(params ProjectTask[] tasks) =>
        new(
            new InMemoryRepository<ProjectTask>(tasks),
            new InMemoryRepository<Project>(new[] { _project }),
            new InMemoryRepository<User>(new[] { _owner, _member }),
            new InMemoryRepository<TaskComment>(),
            _members,
            new FakeUnitOfWork());
}
