using System.Reflection;
using EnterpriseProjectManagement.Api.Authorization;
using EnterpriseProjectManagement.Application.Common.Interfaces;
using EnterpriseProjectManagement.Application.Features.Projects.Services;
using EnterpriseProjectManagement.Domain.Entities;
using EnterpriseProjectManagement.Domain.Enums;
using EnterpriseProjectManagement.Tests.TestDoubles;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace EnterpriseProjectManagement.Tests;

public class ProjectAccessTests
{
    private static readonly HashSet<string> EndpointsWithoutProjectScope = new()
    {
        "AuthController.Register",
        "AuthController.Login",
        "AuthController.ForgotPassword",
        "AuthController.VerifyOtp",
        "AuthController.ResetPassword",
        "AuthController.GoogleLogin",
        "NotificationsController.GetMyNotifications",
        "NotificationsController.MarkAsRead",
        "NotificationsController.MarkAllAsRead",
        "ProjectsController.GetMyProjects",
        "ProjectsController.CreateProject",
        "SearchController.Search",
        "TasksController.GetMyTasks",
        "UsersController.GetAllUsers",
        "UsersController.GetMyProfile",
        "UsersController.UpdateMyProfile",
        "UsersController.UpdateUserRole",
        "UsersController.ToggleUserActive"
    };

    private static readonly HashSet<string> ManagerEndpoints = new()
    {
        "ProjectsController.UpdateProject",
        "ProjectsController.DeleteProject",
        "ProjectsController.AddMember",
        "ProjectsController.UpdateMemberRole",
        "ProjectsController.RemoveMember"
    };

    private static readonly HashSet<string> MemberWriteEndpoints = new()
    {
        "AiAssistantController.GetProjectInsight",
        "ProjectChatController.SendMessage",
        "TasksController.AddComment"
    };

    private readonly User _viewer = new() { Email = "viewer@epms.vn", FullName = "Viewer" };
    private readonly User _admin = new() { Email = "admin@epms.vn", FullName = "Admin", SystemRole = SystemRole.Admin };
    private readonly User _manager = new() { Email = "pm@epms.vn", FullName = "Manager" };
    private readonly User _member = new() { Email = "member@epms.vn", FullName = "Member" };
    private readonly User _lockedMember = new() { Email = "locked@epms.vn", FullName = "Locked", IsActive = false };
    private readonly User _outsider = new() { Email = "outsider@epms.vn", FullName = "Outsider" };
    private readonly Project _project = new() { Name = "Dự án A", Code = "PRJ-A" };
    private readonly Project _otherProject = new() { Name = "Dự án B", Code = "PRJ-B" };

    private static IEnumerable<MethodInfo> GetEndpoints() =>
        typeof(ProjectAccessAttribute).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

    private static string NameOf(MethodInfo method) => $"{method.DeclaringType!.Name}.{method.Name}";

    private ProjectService CreateProjectService(InMemoryRepository<Project> projects, InMemoryRepository<ProjectTask> tasks) =>
        new(
            projects,
            new InMemoryRepository<ProjectMember>(new[]
            {
                new ProjectMember { ProjectId = _project.Id, UserId = _manager.Id, Role = ProjectRole.ProjectManager },
                new ProjectMember { ProjectId = _project.Id, UserId = _member.Id, Role = ProjectRole.Member },
                new ProjectMember { ProjectId = _project.Id, UserId = _lockedMember.Id, Role = ProjectRole.Member },
                new ProjectMember { ProjectId = _project.Id, UserId = _viewer.Id, Role = ProjectRole.Viewer },
                new ProjectMember { ProjectId = _otherProject.Id, UserId = _outsider.Id, Role = ProjectRole.Owner }
            }),
            new InMemoryRepository<User>(new[] { _admin, _manager, _member, _lockedMember, _outsider, _viewer }),
            tasks,
            new FakeUnitOfWork());

    [Fact]
    public void EveryProjectEndpoint_DeclaresProjectAccess()
    {
        var unprotected = GetEndpoints()
            .Where(m => m.GetCustomAttribute<ProjectAccessAttribute>() == null)
            .Select(NameOf)
            .ToHashSet();

        Assert.Equal(EndpointsWithoutProjectScope.Order(), unprotected.Order());
    }

    [Fact]
    public void ProjectAccess_PointsToAnArgumentHoldingTheResourceId()
    {
        foreach (var endpoint in GetEndpoints())
        {
            var access = endpoint.GetCustomAttribute<ProjectAccessAttribute>();
            if (access == null) continue;

            var parameter = endpoint.GetParameters().SingleOrDefault(p => p.Name == access.ArgumentName);
            Assert.True(parameter != null, NameOf(endpoint));
            Assert.True(
                parameter!.ParameterType == typeof(Guid) ||
                (access.Resource == ProjectResource.Project && typeof(IProjectScopedRequest).IsAssignableFrom(parameter.ParameterType)),
                NameOf(endpoint));

            var changesData = endpoint.GetCustomAttributes<HttpMethodAttribute>().Any(a => a.HttpMethods.Any(m => m != "GET"));
            var expectedLevel = ManagerEndpoints.Contains(NameOf(endpoint)) ? ProjectAccessLevel.Manager
                : changesData && !MemberWriteEndpoints.Contains(NameOf(endpoint)) ? ProjectAccessLevel.Contributor
                : ProjectAccessLevel.Member;
            Assert.True(expectedLevel == access.Level, $"{NameOf(endpoint)}: {access.Level}");
        }
    }

    [Fact]
    public async Task EnsureAccess_AllowsOnlyActiveMembersAndAdminForEveryResource()
    {
        var task = new ProjectTask { ProjectId = _project.Id, TaskCode = "PRJ-A-1", Title = "Việc A" };
        var note = new MeetingNote { ProjectId = _project.Id, Title = "Họp A" };
        var report = new ProjectStatusReport { ProjectId = _project.Id, Title = "Báo cáo A" };
        var projects = new InMemoryRepository<Project>(new[] { _project, _otherProject });
        var tasks = new InMemoryRepository<ProjectTask>(new[] { task });
        var service = new ProjectAccessService(
            CreateProjectService(projects, tasks),
            projects,
            tasks,
            new InMemoryRepository<MeetingNote>(new[] { note }),
            new InMemoryRepository<ProjectStatusReport>(new[] { report }));

        var resources = new[]
        {
            (ProjectResource.Project, _project.Id),
            (ProjectResource.Task, task.Id),
            (ProjectResource.MeetingNote, note.Id),
            (ProjectResource.StatusReport, report.Id)
        };

        foreach (var (resource, id) in resources)
        {
            await service.EnsureAccessAsync(resource, id, _member.Id);
            await service.EnsureAccessAsync(resource, id, _manager.Id);
            await service.EnsureAccessAsync(resource, id, _viewer.Id);
            await service.EnsureAccessAsync(resource, id, _member.Id, ProjectAccessLevel.Contributor);
            await service.EnsureAccessAsync(resource, id, _manager.Id, ProjectAccessLevel.Contributor);
            await service.EnsureAccessAsync(resource, id, _admin.Id, ProjectAccessLevel.Contributor);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.EnsureAccessAsync(resource, id, _viewer.Id, ProjectAccessLevel.Contributor));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.EnsureAccessAsync(resource, id, _lockedMember.Id, ProjectAccessLevel.Contributor));
            await service.EnsureAccessAsync(resource, id, _admin.Id);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.EnsureAccessAsync(resource, id, _outsider.Id));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.EnsureAccessAsync(resource, id, _lockedMember.Id));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => service.EnsureAccessAsync(resource, Guid.NewGuid(), _admin.Id));
        }

        await service.EnsureAccessAsync(ProjectResource.Project, _project.Id, _manager.Id, ProjectAccessLevel.Manager);
        await service.EnsureAccessAsync(ProjectResource.Project, _project.Id, _admin.Id, ProjectAccessLevel.Manager);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.EnsureAccessAsync(ProjectResource.Project, _project.Id, _member.Id, ProjectAccessLevel.Manager));

        _project.IsDeleted = true;
        foreach (var (resource, id) in resources)
        {
            await Assert.ThrowsAsync<KeyNotFoundException>(() => service.EnsureAccessAsync(resource, id, _member.Id));
        }
    }

    [Theory]
    [InlineData(ProjectRole.Owner)]
    [InlineData((ProjectRole)99)]
    public async Task AddMember_RejectsOwnerAndUnknownRoles(ProjectRole role)
    {
        var service = CreateProjectService(
            new InMemoryRepository<Project>(new[] { _project }),
            new InMemoryRepository<ProjectTask>());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AddMemberAsync(_project.Id, _outsider.Email, role));
        Assert.False(await service.CanUserAccessProjectAsync(_project.Id, _outsider.Id));
    }
}
