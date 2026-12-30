using System.Collections.Concurrent;

namespace EnterpriseProjectManagement.Api.Hubs;

public class ProjectConnectionTracker
{
    private readonly ConcurrentDictionary<string, Guid> _userByConnection = new();

    public void Add(string connectionId, Guid userId) => _userByConnection[connectionId] = userId;

    public void Remove(string connectionId) => _userByConnection.TryRemove(connectionId, out _);

    public IReadOnlyList<string> GetConnections(Guid userId) =>
        _userByConnection.Where(c => c.Value == userId).Select(c => c.Key).ToList();
}
