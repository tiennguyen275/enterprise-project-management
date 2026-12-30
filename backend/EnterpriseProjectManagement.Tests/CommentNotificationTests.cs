using System.Security.Claims;
using EnterpriseProjectManagement.Api.Controllers;
using EnterpriseProjectManagement.Application.Common.Interfaces;
using EnterpriseProjectManagement.Application.Features.Activities.Services;
using EnterpriseProjectManagement.Application.Features.Notifications.Services;
using EnterpriseProjectManagement.Application.Features.Projects.Services;
using EnterpriseProjectManagement.Application.Features.Tasks.DTOs;
using EnterpriseProjectManagement.Application.Features.Tasks.Services;
using EnterpriseProjectManagement.Domain.Entities;
using EnterpriseProjectManagement.Domain.Enums;
using EnterpriseProjectManagement.Tests.TestDoubles;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseProjectManagement.Tests;

public class CommentNotificationTests
{
    private sealed class SilentRealtimeService : IRealtimeNotificationService
    {
        public Task NotifyProjectMessageReceivedAsync(Guid projectId, object message, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyTaskUpdatedAsync(Guid projectId, object task, string action, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyProjectDataChangedAsync(Guid projectId, string reason, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RemoveUserFromProjectAsync(Guid projectId, Guid userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyUserNotificationAsync(Guid userId, object notification, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task AddComment_NotifiesTheAssigneeOnlyWhileTheyBelongToTheProject(bool isMember, int expectedCount)
    {
        var author = new User { Email = "author@epms.vn", FullName = "Author" };
        var assignee = new User { Email = "assignee@epms.vn", FullName = "Assignee" };
        var project = new Project { Name = "Dự án A", Code = "PRJ-A" };
        var task = new ProjectTask { ProjectId = project.Id, TaskCode = "PRJ-A-1", Title = "Việc", AssigneeId = assignee.Id };
        var memberships = new List<ProjectMember> { new() { ProjectId = project.Id, UserId = author.Id, Role = ProjectRole.Member } };
        if (isMember)
        {
            memberships.Add(new ProjectMember { ProjectId = project.Id, UserId = assignee.Id, Role = ProjectRole.Member });
        }

        var users = new InMemoryRepository<User>(new[] { author, assignee });
        var projects = new InMemoryRepository<Project>(new[] { project });
        var tasks = new InMemoryRepository<ProjectTask>(new[] { task });
        var members = new InMemoryRepository<ProjectMember>(memberships);
        var notifications = new InMemoryRepository<UserNotification>();
        var unitOfWork = new FakeUnitOfWork();
        var realtime = new SilentRealtimeService();
        var controller = new TasksController(
            new TaskService(tasks, projects, users, new InMemoryRepository<TaskComment>(), members, unitOfWork),
            null!,
            realtime,
            new NotificationService(notifications, users, unitOfWork, realtime),
            new ActivityLogService(new InMemoryRepository<ProjectActivityLog>(), members, tasks, users, unitOfWork),
            new ProjectService(projects, members, users, tasks, unitOfWork))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", author.Id.ToString()) }, "Test"))
                }
            }
        };

        Assert.IsType<OkObjectResult>(await controller.AddComment(task.Id, new CreateCommentRequestDto("Nội dung nội bộ"), CancellationToken.None));
        Assert.Equal(expectedCount, (await notifications.FindAsync(n => n.UserId == assignee.Id)).Count);
    }
}
