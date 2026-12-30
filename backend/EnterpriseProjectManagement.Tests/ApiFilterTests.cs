using System.Reflection;
using System.Security.Claims;
using EnterpriseProjectManagement.Api.Authorization;
using EnterpriseProjectManagement.Api.Controllers;
using EnterpriseProjectManagement.Application.Features.Projects.Services;
using EnterpriseProjectManagement.Application.Features.Tasks.DTOs;
using EnterpriseProjectManagement.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace EnterpriseProjectManagement.Tests;

public class ApiFilterTests
{
    private sealed class StubAccessService : IProjectAccessService
    {
        public Exception? Failure { get; init; }

        public (ProjectResource Resource, Guid Id, Guid UserId, ProjectAccessLevel Level)? Call { get; private set; }

        public Task EnsureAccessAsync(
            ProjectResource resource,
            Guid resourceId,
            Guid userId,
            ProjectAccessLevel level = ProjectAccessLevel.Member,
            CancellationToken cancellationToken = default)
        {
            Call = (resource, resourceId, userId, level);
            return Failure == null ? Task.CompletedTask : Task.FromException(Failure);
        }
    }

    private sealed class StubEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "EPMS";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static ActionContext CreateActionContext(Action<IServiceCollection> configure, Guid? userId = null)
    {
        var services = new ServiceCollection();
        configure(services);
        var identity = userId.HasValue
            ? new ClaimsIdentity(new[] { new Claim("sub", userId.Value.ToString()) }, "Test")
            : new ClaimsIdentity();
        var httpContext = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider(),
            User = new ClaimsPrincipal(identity)
        };
        return new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
    }

    private static async Task<(int? StatusCode, bool ReachedAction)> RunAsync(
        ProjectAccessAttribute filter,
        StubAccessService access,
        Guid? userId,
        object? argument)
    {
        var actionContext = CreateActionContext(s => s.AddSingleton<IProjectAccessService>(access), userId);
        var context = new ActionExecutingContext(
            actionContext,
            new List<IFilterMetadata>(),
            new Dictionary<string, object?> { ["id"] = argument },
            new object());
        var reached = false;

        await filter.OnActionExecutionAsync(context, () =>
        {
            reached = true;
            return Task.FromResult(new ActionExecutedContext(actionContext, new List<IFilterMetadata>(), new object()));
        });

        return ((context.Result as ObjectResult)?.StatusCode, reached);
    }

    [Fact]
    public async Task ProjectAccess_StopsTheRequestWithTheMatchingStatus()
    {
        var filter = new ProjectAccessAttribute(ProjectResource.Task, "id");
        var userId = Guid.NewGuid();

        Assert.Equal((401, false), await RunAsync(filter, new StubAccessService(), null, Guid.NewGuid()));
        Assert.Equal((400, false), await RunAsync(filter, new StubAccessService(), userId, null));
        Assert.Equal((403, false), await RunAsync(
            filter, new StubAccessService { Failure = new UnauthorizedAccessException() }, userId, Guid.NewGuid()));
        Assert.Equal((404, false), await RunAsync(
            filter, new StubAccessService { Failure = new KeyNotFoundException() }, userId, Guid.NewGuid()));
    }

    [Fact]
    public async Task ProjectAccess_PassesResourceUserAndLevelToTheService()
    {
        var userId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var request = new CreateTaskRequestDto(projectId, "Việc", null, TaskPriority.Medium, null, null, null, null);
        var byRequest = new StubAccessService();
        var byId = new StubAccessService();
        var filter = new ProjectAccessAttribute(ProjectResource.Project, "id") { Level = ProjectAccessLevel.Manager };

        Assert.Equal((null, true), await RunAsync(filter, byRequest, userId, request));
        Assert.Equal((null, true), await RunAsync(filter, byId, userId, projectId));

        Assert.Equal((ProjectResource.Project, projectId, userId, ProjectAccessLevel.Manager), byRequest.Call);
        Assert.Equal(byRequest.Call, byId.Call);
    }

    [Theory]
    [InlineData("Production", 503)]
    [InlineData("Development", null)]
    public void DemoSignInEndpoints_OnlyRunInDevelopment(string environmentName, int? expectedStatus)
    {
        foreach (var action in new[] { nameof(AuthController.GoogleLogin), nameof(AuthController.ForgotPassword) })
        {
            var filter = typeof(AuthController).GetMethod(action)!.GetCustomAttribute<DevelopmentOnlyAttribute>();
            Assert.NotNull(filter);

            var context = new ResourceExecutingContext(
                CreateActionContext(s => s.AddSingleton<IHostEnvironment>(new StubEnvironment { EnvironmentName = environmentName })),
                new List<IFilterMetadata>(),
                new List<IValueProviderFactory>());
            filter!.OnResourceExecuting(context);

            Assert.Equal(expectedStatus, (context.Result as ObjectResult)?.StatusCode);
        }
    }
}
