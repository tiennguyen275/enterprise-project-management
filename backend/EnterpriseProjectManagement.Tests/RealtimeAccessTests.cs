using System.Security.Claims;
using EnterpriseProjectManagement.Api.Controllers;
using EnterpriseProjectManagement.Api.Hubs;
using EnterpriseProjectManagement.Api.Services;
using EnterpriseProjectManagement.Application.Common.Interfaces;
using EnterpriseProjectManagement.Application.Features.Activities.Services;
using EnterpriseProjectManagement.Application.Features.Notifications.Services;
using EnterpriseProjectManagement.Application.Features.Projects.DTOs;
using EnterpriseProjectManagement.Application.Features.Projects.Services;
using EnterpriseProjectManagement.Application.Features.Schedule.DTOs;
using EnterpriseProjectManagement.Application.Features.Schedule.Services;
using EnterpriseProjectManagement.Domain.Entities;
using EnterpriseProjectManagement.Domain.Enums;
using EnterpriseProjectManagement.Infrastructure.Data;
using EnterpriseProjectManagement.Tests.TestDoubles;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseProjectManagement.Tests;

public class RealtimeAccessTests
{
    private sealed class RecordingRealtimeService : IRealtimeNotificationService
    {
        public List<string> Calls { get; } = new();

        public Task NotifyProjectMessageReceivedAsync(Guid projectId, object message, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyTaskUpdatedAsync(Guid projectId, object task, string action, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyUserNotificationAsync(Guid userId, object notification, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task NotifyProjectDataChangedAsync(Guid projectId, string reason, CancellationToken cancellationToken = default)
        {
            Calls.Add($"changed:{projectId}");
            return Task.CompletedTask;
        }

        public Task RemoveUserFromProjectAsync(Guid projectId, Guid userId, CancellationToken cancellationToken = default)
        {
            Calls.Add($"removed:{projectId}:{userId}");
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingHubContext : IHubContext<ProjectHub>, IGroupManager
    {
        public List<(string Connection, string Group)> Removed { get; } = new();
        public IHubClients Clients => throw new NotSupportedException();
        public IGroupManager Groups => this;

        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
        {
            Removed.Add((connectionId, groupName));
            return Task.CompletedTask;
        }
    }

    private readonly User _owner = new() { Email = "owner@epms.vn", FullName = "Owner" };
    private readonly User _member = new() { Email = "member@epms.vn", FullName = "Member" };
    private readonly Project _project = new() { Name = "Dự án A", Code = "PRJ-A" };
    private readonly InMemoryRepository<ProjectTask> _tasks = new();
    private readonly RecordingRealtimeService _realtime = new();

    private ProjectsController CreateProjectsController()
    {
        var users = new InMemoryRepository<User>(new[] { _owner, _member });
        var members = new InMemoryRepository<ProjectMember>(new[]
        {
            new ProjectMember { ProjectId = _project.Id, UserId = _owner.Id, Role = ProjectRole.Owner },
            new ProjectMember { ProjectId = _project.Id, UserId = _member.Id, Role = ProjectRole.Member }
        });
        var unitOfWork = new FakeUnitOfWork();
        return new ProjectsController(
            new ProjectService(new InMemoryRepository<Project>(new[] { _project }), members, users, _tasks, unitOfWork),
            new ActivityLogService(new InMemoryRepository<ProjectActivityLog>(), members, _tasks, users, unitOfWork),
            new NotificationService(new InMemoryRepository<UserNotification>(), users, unitOfWork, _realtime),
            _realtime)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", _owner.Id.ToString()) }, "Test"))
                }
            }
        };
    }

    [Theory]
    [InlineData(SystemRole.User, true)]
    [InlineData(SystemRole.Admin, false)]
    public async Task RemoveMember_NotifiesOpenPagesThenCutsOnlyThoseWhoLostAccess(SystemRole systemRole, bool expectsCut)
    {
        _member.SystemRole = systemRole;

        Assert.IsType<NoContentResult>(await CreateProjectsController().RemoveMember(_project.Id, _member.Id, CancellationToken.None));

        var expected = new List<string> { $"changed:{_project.Id}" };
        if (expectsCut)
        {
            expected.Add($"removed:{_project.Id}:{_member.Id}");
        }
        Assert.Equal(expected, _realtime.Calls);
    }

    [Fact]
    public async Task MembershipAndRoleChanges_NotifyOpenPages()
    {
        var controller = CreateProjectsController();

        Assert.IsType<OkObjectResult>(await controller.UpdateMemberRole(
            _project.Id, _member.Id, new UpdateMemberRoleRequestDto(ProjectRole.Viewer), CancellationToken.None));
        Assert.Equal(new[] { $"changed:{_project.Id}" }, _realtime.Calls);

        await controller.RemoveMember(_project.Id, _member.Id, CancellationToken.None);
        _realtime.Calls.Clear();
        Assert.IsType<OkObjectResult>(await controller.AddMember(_project.Id, _member.Email, ProjectRole.Member, CancellationToken.None));
        Assert.Equal(new[] { $"changed:{_project.Id}" }, _realtime.Calls);
    }

    [Fact]
    public async Task DependencyChanges_NotifyOpenPages()
    {
        var first = new ProjectTask { ProjectId = _project.Id, TaskCode = "PRJ-A-1", Title = "Trước" };
        var second = new ProjectTask { ProjectId = _project.Id, TaskCode = "PRJ-A-2", Title = "Sau" };
        await _tasks.AddAsync(first);
        await _tasks.AddAsync(second);
        var dependencies = new InMemoryRepository<TaskDependency>();
        var controller = new ScheduleController(
            new ScheduleService(dependencies, _tasks, new InMemoryRepository<Project>(new[] { _project }), new InMemoryRepository<User>(), new FakeUnitOfWork()),
            _realtime);

        Assert.IsType<OkObjectResult>(await controller.AddDependency(
            _project.Id, new CreateTaskDependencyRequestDto(first.Id, second.Id), CancellationToken.None));
        Assert.Single(_realtime.Calls);

        var dependency = Assert.Single(await dependencies.GetAllAsync());
        Assert.IsType<NoContentResult>(await controller.RemoveDependency(_project.Id, dependency.Id, CancellationToken.None));
        Assert.Equal(new[] { $"changed:{_project.Id}", $"changed:{_project.Id}" }, _realtime.Calls);
    }

    [Fact]
    public async Task RemoveUserFromProject_RemovesEveryLiveConnectionOfThatUserOnly()
    {
        var tracker = new ProjectConnectionTracker();
        var hub = new RecordingHubContext();
        var projectId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        tracker.Add("tab-1", userId);
        tracker.Add("tab-2", userId);
        tracker.Add("closed", userId);
        tracker.Add("other", Guid.NewGuid());
        tracker.Remove("closed");

        await new SignalRRealtimeNotificationService(hub, tracker).RemoveUserFromProjectAsync(projectId, userId);

        Assert.Equal(
            new[] { ("tab-1", projectId.ToString()), ("tab-2", projectId.ToString()) },
            hub.Removed.OrderBy(r => r.Connection));
    }

    [Fact]
    public void EveryDateTimeColumn_IsReadBackAsUtcWithoutShiftingTheValue()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer("Server=unused").Options;
        using var context = new ApplicationDbContext(options);
        var stored = new DateTime(2026, 1, 10, 9, 30, 0, DateTimeKind.Unspecified);

        var columns = context.Model.GetEntityTypes().SelectMany(t => t.GetProperties())
            .Where(p => p.ClrType == typeof(DateTime) || p.ClrType == typeof(DateTime?)).ToList();

        Assert.NotEmpty(columns);
        Assert.All(columns, column =>
        {
            var read = Assert.IsType<DateTime>(column.GetTypeMapping().Converter?.ConvertFromProvider(stored));
            Assert.Equal(DateTimeKind.Utc, read.Kind);
            Assert.Equal(stored.Ticks, read.Ticks);
        });
    }
}
