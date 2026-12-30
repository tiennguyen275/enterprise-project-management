using EnterpriseProjectManagement.Application.Common.Exceptions;
using EnterpriseProjectManagement.Application.Common.Interfaces;
using EnterpriseProjectManagement.Application.Features.Activities.Services;
using EnterpriseProjectManagement.Application.Features.AiAssistant.Services;
using EnterpriseProjectManagement.Application.Features.Tasks.DTOs;
using EnterpriseProjectManagement.Domain.Entities;
using EnterpriseProjectManagement.Domain.Enums;
using EnterpriseProjectManagement.Tests.TestDoubles;

namespace EnterpriseProjectManagement.Tests;

public class TaskActivityAndAiDescriptionTests
{
    private static readonly TaskResponseDto BaseTask = new(
        Guid.NewGuid(), Guid.NewGuid(), "PRJ-2", "Viết API", "Mô tả", ProjectTaskStatus.Todo, TaskPriority.Medium,
        new DateTime(2026, 1, 15), 4.00m, 1, null, null, null, DateTime.UtcNow,
        new List<SubTaskSummaryDto>(), new List<TaskCommentDto>(), null);

    [Fact]
    public void DescribeTaskUpdate_ListsOnlyChangedFields()
    {
        var updated = BaseTask with
        {
            Status = ProjectTaskStatus.InProgress,
            DueDate = new DateTime(2026, 1, 20),
            EstimatedHours = 8
        };

        Assert.Equal(
            "Đổi trạng thái: Cần làm (Todo) → Đang làm (In Progress); Đổi hạn hoàn thành: 15/01/2026 → 20/01/2026; Đổi giờ ước lượng: 4h → 8h",
            TaskActivityFormatter.DescribeTaskUpdate(BaseTask, updated));
        Assert.Equal("Lưu cập nhật công việc \"Viết API\"", TaskActivityFormatter.DescribeTaskUpdate(BaseTask, BaseTask));
    }

    [Fact]
    public void DescribeSubTaskUpdate_ReportsDoneOnlyWhenStatusCrossesDone()
    {
        var done = BaseTask with { Status = ProjectTaskStatus.Done };

        Assert.StartsWith("Đánh dấu hoàn thành việc con [PRJ-2]", TaskActivityFormatter.DescribeSubTaskUpdate(BaseTask, done));
        Assert.StartsWith("Mở lại việc con [PRJ-2]", TaskActivityFormatter.DescribeSubTaskUpdate(done, BaseTask));
        Assert.Equal(
            "Cập nhật việc con [PRJ-2] \"Viết API\": Đổi độ ưu tiên: Trung bình → Cao",
            TaskActivityFormatter.DescribeSubTaskUpdate(BaseTask, BaseTask with { Priority = TaskPriority.High }));
        Assert.EndsWith("Cập nhật mô tả công việc", TaskActivityFormatter.DescribeSubTaskUpdate(done, done with { Description = "Mới" }));
    }

    [Fact]
    public async Task GetTaskActivities_SkipsLogsOfDeletedTaskWithSameCode_AndIncludesSubTaskLogs()
    {
        var admin = new User { Email = "a@epms.vn", FullName = "Admin", SystemRole = SystemRole.Admin, IsActive = true };
        var projectId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var parent = new ProjectTask { ProjectId = projectId, TaskCode = "PRJ-1", CreatedAt = now };
        var child = new ProjectTask { ProjectId = projectId, TaskCode = "PRJ-2", ParentTaskId = parent.Id, CreatedAt = now };
        ProjectActivityLog Log(string action, string code, string description, int minutes) => new()
        {
            ProjectId = projectId, Action = action, TargetCode = code, Description = description, CreatedAt = now.AddMinutes(minutes)
        };

        var service = new ActivityLogService(
            new InMemoryRepository<ProjectActivityLog>(new[]
            {
                Log("task_updated", "PRJ-1", "Công việc đã xóa", -5),
                Log("task_updated", "PRJ-1", "Đổi trạng thái", 1),
                Log("subtask_updated", "PRJ-1", "Mở lại việc con [PRJ-2] \"B\"", 2),
                Log("subtask_updated", "PRJ-1", "Mở lại việc con [PRJ-20] \"C\"", 3)
            }),
            new InMemoryRepository<ProjectMember>(),
            new InMemoryRepository<ProjectTask>(new[] { parent, child }),
            new InMemoryRepository<User>(new[] { admin }),
            new FakeUnitOfWork());

        Assert.Equal(3, (await service.GetTaskActivitiesAsync(parent.Id, admin.Id)).Count);
        var childLog = Assert.Single(await service.GetTaskActivitiesAsync(child.Id, admin.Id));
        Assert.Contains("[PRJ-2]", childLog.Description);
    }

    [Fact]
    public async Task SuggestTaskDescription_EnforcesMembership_AndFallbackIsStable()
    {
        var member = new User { Email = "m@epms.vn", FullName = "Member", IsActive = true };
        var locked = new User { Email = "l@epms.vn", FullName = "Locked", SystemRole = SystemRole.Admin, IsActive = false };
        var outsider = new User { Email = "o@epms.vn", FullName = "Outsider", IsActive = true };
        var project = new Project { Name = "Dự án", Code = "PRJ" };
        var task = new ProjectTask { ProjectId = project.Id, TaskCode = "PRJ-1", Title = "Viết API" };
        var service = new AiAssistantService(
            new UnavailableTextGenerator(),
            null!,
            new InMemoryRepository<Project>(new[] { project }),
            new InMemoryRepository<ProjectTask>(new[] { task }),
            new InMemoryRepository<ProjectMember>(new[] { new ProjectMember { ProjectId = project.Id, UserId = member.Id } }),
            new InMemoryRepository<User>(new[] { member, locked, outsider }));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SuggestTaskDescriptionAsync(task.Id, outsider.Id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SuggestTaskDescriptionAsync(task.Id, locked.Id));

        var first = await service.SuggestTaskDescriptionAsync(task.Id, member.Id, "Bản nháp");
        var second = await service.SuggestTaskDescriptionAsync(task.Id, member.Id, first.Description);
        Assert.Contains("- Bản nháp", first.Description);
        Assert.Equal(first.Description, second.Description);
    }

    private sealed class UnavailableTextGenerator : IAiTextGenerator
    {
        public Task<string> GenerateAsync(string systemInstruction, string prompt, bool expectJson = false, CancellationToken cancellationToken = default) =>
            throw new AiUnavailableException("Chưa cấu hình khóa API.");
    }
}
