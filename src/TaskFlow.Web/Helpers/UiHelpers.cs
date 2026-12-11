using TaskFlow.Core.Enums;

namespace TaskFlow.Web.Helpers;

public static class UiHelpers
{
    public static string GetInitials(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName)) return "?";
        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1) return parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant();
        return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
    }

    public static string FormatRelativeTime(DateTime utcDate)
    {
        var span = DateTime.UtcNow - utcDate;
        if (span.TotalSeconds < 60) return "Just now";
        if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes}m ago";
        if (span.TotalHours < 24) return $"{(int)span.TotalHours}h ago";
        if (span.TotalDays < 7) return $"{(int)span.TotalDays}d ago";
        return utcDate.ToString("MMM dd, yyyy");
    }

    public static string FormatFileSize(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB" };
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.#} {sizes[order]}";
    }

    public static string ProjectStatusBadgeClass(ProjectStatus status) => status switch
    {
        ProjectStatus.Planning => "tf-badge tf-badge-slate",
        ProjectStatus.Active => "tf-badge tf-badge-indigo",
        ProjectStatus.OnHold => "tf-badge tf-badge-amber",
        ProjectStatus.Completed => "tf-badge tf-badge-emerald",
        _ => "tf-badge tf-badge-slate"
    };

    public static string TaskStatusBadgeClass(TaskItemStatus status) => status switch
    {
        TaskItemStatus.ToDo => "tf-badge tf-badge-slate",
        TaskItemStatus.InProgress => "tf-badge tf-badge-blue",
        TaskItemStatus.Review => "tf-badge tf-badge-amber",
        TaskItemStatus.Done => "tf-badge tf-badge-emerald",
        _ => "tf-badge tf-badge-slate"
    };

    public static string PriorityBadgeClass(TaskPriority priority) => priority switch
    {
        TaskPriority.Low => "tf-badge tf-badge-slate",
        TaskPriority.Medium => "tf-badge tf-badge-blue",
        TaskPriority.High => "tf-badge tf-badge-orange",
        TaskPriority.Urgent => "tf-badge tf-badge-rose",
        _ => "tf-badge tf-badge-slate"
    };

    public static string RoleBadgeClass(ProjectRole role) => role switch
    {
        ProjectRole.Owner => "tf-badge tf-badge-indigo",
        ProjectRole.Admin => "tf-badge tf-badge-purple",
        _ => "tf-badge tf-badge-slate"
    };

    public static string NotificationIcon(NotificationType type) => type switch
    {
        NotificationType.ProjectMembership => "bi-folder-plus text-primary",
        NotificationType.TaskAssigned => "bi-person-check text-info",
        NotificationType.TaskUpdated => "bi-pencil-square text-warning",
        NotificationType.DeadlineApproaching => "bi-alarm text-danger",
        NotificationType.TaskCompleted => "bi-check-circle-fill text-success",
        NotificationType.TaskCommented => "bi-chat-dots text-primary",
        _ => "bi-bell text-secondary"
    };
}
