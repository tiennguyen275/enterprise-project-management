using EnterpriseProjectManagement.Api.Hubs;
using EnterpriseProjectManagement.Application.Common.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace EnterpriseProjectManagement.Api.Services;

public class SignalRRealtimeNotificationService : IRealtimeNotificationService
{
    private readonly IHubContext<ProjectHub> _hubContext;
    private readonly ProjectConnectionTracker _connectionTracker;

    public SignalRRealtimeNotificationService(IHubContext<ProjectHub> hubContext, ProjectConnectionTracker connectionTracker)
    {
        _hubContext = hubContext;
        _connectionTracker = connectionTracker;
    }

    public async Task NotifyProjectMessageReceivedAsync(Guid projectId, object message, CancellationToken cancellationToken = default)
    {
        await _hubContext.Clients.Group(projectId.ToString()).SendAsync("ReceiveProjectMessage", message, cancellationToken);
    }

    public async Task NotifyTaskUpdatedAsync(Guid projectId, object task, string action, CancellationToken cancellationToken = default)
    {
        await _hubContext.Clients.Group(projectId.ToString()).SendAsync("ReceiveTaskUpdate", new { Task = task, Action = action }, cancellationToken);
    }

    public async Task NotifyProjectDataChangedAsync(Guid projectId, string reason, CancellationToken cancellationToken = default)
    {
        await _hubContext.Clients.Group(projectId.ToString()).SendAsync("ReceiveProjectDataChanged", new { Reason = reason }, cancellationToken);
    }

    public async Task RemoveUserFromProjectAsync(Guid projectId, Guid userId, CancellationToken cancellationToken = default)
    {
        foreach (var connectionId in _connectionTracker.GetConnections(userId))
        {
            await _hubContext.Groups.RemoveFromGroupAsync(connectionId, projectId.ToString(), cancellationToken);
        }
    }

    public async Task NotifyUserNotificationAsync(Guid userId, object notification, CancellationToken cancellationToken = default)
    {
        await _hubContext.Clients.Group($"user-{userId}").SendAsync("ReceiveUserNotification", notification, cancellationToken);
    }
}

