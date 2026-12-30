namespace EnterpriseProjectManagement.Application.Common.Interfaces;

public interface IRealtimeNotificationService
{
    Task NotifyProjectMessageReceivedAsync(Guid projectId, object message, CancellationToken cancellationToken = default);
    Task NotifyTaskUpdatedAsync(Guid projectId, object task, string action, CancellationToken cancellationToken = default);
    Task NotifyProjectDataChangedAsync(Guid projectId, string reason, CancellationToken cancellationToken = default);
    Task RemoveUserFromProjectAsync(Guid projectId, Guid userId, CancellationToken cancellationToken = default);
    Task NotifyUserNotificationAsync(Guid userId, object notification, CancellationToken cancellationToken = default);
}

