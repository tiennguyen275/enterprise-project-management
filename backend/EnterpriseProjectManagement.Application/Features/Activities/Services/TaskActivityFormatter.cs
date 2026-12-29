using EnterpriseProjectManagement.Application.Features.Tasks.DTOs;
using EnterpriseProjectManagement.Domain.Enums;

namespace EnterpriseProjectManagement.Application.Features.Activities.Services;

public static class TaskActivityFormatter
{
    public static string SubTaskMarker(string taskCode) => $"[{taskCode}]";

    public static string DescribeSubTaskUpdate(TaskResponseDto? previous, TaskResponseDto current)
    {
        var label = $"việc con {SubTaskMarker(current.TaskCode)} \"{current.Title}\"";
        var wasDone = previous?.Status == ProjectTaskStatus.Done;
        var isDone = current.Status == ProjectTaskStatus.Done;

        if (previous != null && !wasDone && isDone) return $"Đánh dấu hoàn thành {label}";
        if (previous != null && wasDone && !isDone) return $"Mở lại {label}";
        return $"Cập nhật {label}: {DescribeTaskUpdate(previous, current)}";
    }

    public static string DescribeTaskUpdate(TaskResponseDto? previous, TaskResponseDto current)
    {
        if (previous == null) return $"Cập nhật công việc \"{current.Title}\"";

        var changes = new List<string>();
        if (!string.Equals(previous.Title, current.Title, StringComparison.Ordinal))
        {
            changes.Add($"Đổi tiêu đề: \"{previous.Title}\" → \"{current.Title}\"");
        }
        if (previous.Status != current.Status)
        {
            changes.Add($"Đổi trạng thái: {FormatStatus(previous.Status)} → {FormatStatus(current.Status)}");
        }
        if (previous.Priority != current.Priority)
        {
            changes.Add($"Đổi độ ưu tiên: {FormatPriority(previous.Priority)} → {FormatPriority(current.Priority)}");
        }
        if (previous.AssigneeId != current.AssigneeId)
        {
            changes.Add($"Đổi người thực hiện: {previous.AssigneeName ?? "Chưa chỉ định"} → {current.AssigneeName ?? "Chưa chỉ định"}");
        }
        if (previous.DueDate?.Date != current.DueDate?.Date)
        {
            changes.Add($"Đổi hạn hoàn thành: {FormatDate(previous.DueDate)} → {FormatDate(current.DueDate)}");
        }
        if (previous.EstimatedHours != current.EstimatedHours)
        {
            changes.Add($"Đổi giờ ước lượng: {previous.EstimatedHours ?? 0:0.##}h → {current.EstimatedHours ?? 0:0.##}h");
        }
        if (previous.ActualHours != current.ActualHours)
        {
            changes.Add($"Cập nhật giờ thực tế: {previous.ActualHours ?? 0:0.##}h → {current.ActualHours ?? 0:0.##}h");
        }
        if (!string.Equals(previous.Description ?? string.Empty, current.Description ?? string.Empty, StringComparison.Ordinal))
        {
            changes.Add("Cập nhật mô tả công việc");
        }

        return changes.Count > 0
            ? string.Join("; ", changes)
            : $"Lưu cập nhật công việc \"{current.Title}\"";
    }

    private static string FormatDate(DateTime? value) => value.HasValue ? value.Value.ToString("dd/MM/yyyy") : "Chưa đặt";

    private static string FormatStatus(ProjectTaskStatus status) => status switch
    {
        ProjectTaskStatus.Todo => "Cần làm (Todo)",
        ProjectTaskStatus.InProgress => "Đang làm (In Progress)",
        ProjectTaskStatus.InReview => "Chờ duyệt (In Review)",
        ProjectTaskStatus.Done => "Hoàn thành (Done)",
        _ => status.ToString()
    };

    private static string FormatPriority(TaskPriority priority) => priority switch
    {
        TaskPriority.Low => "Thấp",
        TaskPriority.Medium => "Trung bình",
        TaskPriority.High => "Cao",
        TaskPriority.Urgent => "Khẩn cấp",
        _ => priority.ToString()
    };
}
