using EnterpriseProjectManagement.Application.Features.Tasks.DTOs;
using EnterpriseProjectManagement.Application.Features.Tasks.Services;
using EnterpriseProjectManagement.Domain.Entities;
using EnterpriseProjectManagement.Domain.Enums;
using EnterpriseProjectManagement.Tests.TestDoubles;

namespace EnterpriseProjectManagement.Tests;

public class TaskMembershipTests
{
    private readonly User _admin = new() { Email = "admin@epms.vn", FullName = "Admin", SystemRole = SystemRole.Admin };
    private readonly User _member = new() { Email = "member@epms.vn", FullName = "Member" };
    private readonly User _former = new() { Email = "former@epms.vn", FullName = "Former" };
    private readonly User _locked = new() { Email = "locked@epms.vn", FullName = "Locked", IsActive = false };
    private readonly Project _project = new() { Name = "Dự án A", Code = "PRJ-A" };
    private readonly Project _deletedProject = new() { Name = "Dự án B", Code = "PRJ-B", IsDeleted = true };

    private TaskService CreateService(params ProjectTask[] tasks) =>
        new(
            new InMemoryRepository<ProjectTask>(tasks),
            new InMemoryRepository<Project>(new[] { _project, _deletedProject }),
            new InMemoryRepository<User>(new[] { _admin, _member, _former, _locked }),
            new InMemoryRepository<TaskComment>(),
            new InMemoryRepository<ProjectMember>(new[]
            {
                new ProjectMember { ProjectId = _project.Id, UserId = _member.Id, Role = ProjectRole.Member },
                new ProjectMember { ProjectId = _project.Id, UserId = _locked.Id, Role = ProjectRole.Member },
                new ProjectMember { ProjectId = _deletedProject.Id, UserId = _member.Id, Role = ProjectRole.Member }
            }),
            new FakeUnitOfWork());

    private static ProjectTask TaskFor(Project project, User assignee) =>
        new() { ProjectId = project.Id, TaskCode = $"{project.Code}-1", Title = "Việc", AssigneeId = assignee.Id };

    private static UpdateTaskRequestDto UpdateWith(Guid? assigneeId) =>
        new("Việc đã sửa", null, ProjectTaskStatus.InProgress, TaskPriority.Medium, null, null, null, assigneeId);

    [Fact]
    public async Task MyTasks_OnlyReturnsTasksOfExistingProjectsTheUserStillBelongsTo()
    {
        var service = CreateService(
            TaskFor(_project, _admin),
            TaskFor(_project, _member),
            TaskFor(_deletedProject, _member),
            TaskFor(_project, _former),
            TaskFor(_project, _locked));

        Assert.Single(await service.GetMyTasksAsync(_admin.Id));
        Assert.Equal(_project.Id, Assert.Single(await service.GetMyTasksAsync(_member.Id)).ProjectId);
        Assert.Empty(await service.GetMyTasksAsync(_former.Id));
        Assert.Empty(await service.GetMyTasksAsync(_locked.Id));
    }

    [Fact]
    public async Task Assignee_MustBeAMemberWhenChanged()
    {
        var task = TaskFor(_project, _member);
        var service = CreateService(task);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateTaskAsync(
            _member.Id,
            new CreateTaskRequestDto(_project.Id, "Việc mới", null, TaskPriority.Medium, null, null, _former.Id, null)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateTaskAsync(task.Id, UpdateWith(_former.Id)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.AssignTaskAsync(task.Id, _former.Id));
        Assert.Equal(_member.Id, task.AssigneeId);
    }

    [Fact]
    public async Task Update_KeepsAnAssigneeWhoLeftTheProject()
    {
        var task = TaskFor(_project, _former);
        var service = CreateService(task);

        var updated = await service.UpdateTaskAsync(task.Id, UpdateWith(_former.Id));

        Assert.Equal("Việc đã sửa", updated.Title);
        Assert.Equal(_former.Id, updated.AssigneeId);
    }
}
