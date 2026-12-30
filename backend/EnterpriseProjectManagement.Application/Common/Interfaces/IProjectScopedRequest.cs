namespace EnterpriseProjectManagement.Application.Common.Interfaces;

public interface IProjectScopedRequest
{
    Guid ProjectId { get; }
}
