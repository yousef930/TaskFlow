using System.ComponentModel.DataAnnotations;
using TaskFlow.Core.Enums;

namespace TaskFlow.Business.DTOs;

public class KanbanBoardDto
{
    public int? SelectedProjectId { get; set; }
    public string? SelectedProjectName { get; set; }
    public List<ProjectSelectItemDto> Projects { get; set; } = new();
    public List<KanbanColumnDto> Columns { get; set; } = new();
    public int TotalTasks { get; set; }
    public int OverdueTasks { get; set; }
}

public class KanbanColumnDto
{
    public TaskItemStatus Status { get; set; }
    public string Title { get; set; } = string.Empty;
    public List<KanbanCardDto> Cards { get; set; } = new();
}

public class KanbanCardDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public int ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public string? AssignedToId { get; set; }
    public string? AssignedToName { get; set; }
    public string? AssignedToAvatar { get; set; }
    public TaskPriority Priority { get; set; }
    public TaskItemStatus Status { get; set; }
    public int OrderIndex { get; set; }
    public DateTime? DueDate { get; set; }
    public bool IsOverdue => DueDate.HasValue && DueDate.Value < DateTime.UtcNow && Status != TaskItemStatus.Done;
    public int CommentCount { get; set; }
    public int AttachmentCount { get; set; }
    public bool CanMove { get; set; }
}

public class MoveKanbanTaskDto
{
    [Range(1, int.MaxValue)]
    public int TaskId { get; set; }

    public TaskItemStatus TargetStatus { get; set; }

    [Range(0, 10000)]
    public int TargetOrderIndex { get; set; }
}

public class DashboardDto
{
    public int TotalProjects { get; set; }
    public int ActiveProjects { get; set; }
    public int CompletedProjects { get; set; }
    public int PlanningProjects { get; set; }
    public int OnHoldProjects { get; set; }

    public int TotalTasks { get; set; }
    public int CompletedTasks { get; set; }
    public int PendingTasks { get; set; }
    public int OverdueTasks { get; set; }
    public int TasksAssignedToMe { get; set; }

    public int CompletionRatePercent => TotalTasks == 0 ? 0 : (int)Math.Round((double)CompletedTasks * 100 / TotalTasks);

    public List<ChartDataPointDto> StatusDistribution { get; set; } = new();
    public List<ChartDataPointDto> PriorityDistribution { get; set; } = new();
    public List<ProjectListItemDto> ProjectProgressList { get; set; } = new();
    public List<ProjectListItemDto> RecentProjects { get; set; } = new();
    public List<TaskListItemDto> UpcomingDeadlines { get; set; } = new();
    public List<ActivityLogDto> RecentActivities { get; set; } = new();
    public List<NotificationDto> RecentNotifications { get; set; } = new();
}

public class ChartDataPointDto
{
    public string Label { get; set; } = string.Empty;
    public int Value { get; set; }
    public string Color { get; set; } = "#4f46e5";
}

public class NotificationDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public NotificationType Type { get; set; }
    public int? RelatedEntityId { get; set; }
    public string? ActionUrl { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class NotificationFeedDto
{
    public int UnreadCount { get; set; }
    public List<NotificationDto> Items { get; set; } = new();
}

public class ActivityLogDto
{
    public int Id { get; set; }
    public int? ProjectId { get; set; }
    public string? ProjectName { get; set; }
    public int? TaskId { get; set; }
    public string? TaskTitle { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string UserFullName { get; set; } = string.Empty;
    public string? UserAvatar { get; set; }
    public ActivityActionType ActionType { get; set; }
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class UserProfileDto
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? JobTitle { get; set; }
    public string? Bio { get; set; }
    public string? ProfileImage { get; set; }
    public string PreferredTheme { get; set; } = "light";
    public bool EmailNotificationsEnabled { get; set; } = true;
    public int DeadlineReminderHours { get; set; } = 48;
    public DateTime CreatedAt { get; set; }
    public int OwnedProjectsCount { get; set; }
    public int ParticipatedProjectsCount { get; set; }
    public int AssignedTasksCount { get; set; }
    public int CompletedTasksCount { get; set; }
}

public class UpdateProfileDto
{
    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(100, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [StringLength(100)]
    public string? JobTitle { get; set; }

    [StringLength(500)]
    public string? Bio { get; set; }
}

public class UpdateSettingsDto
{
    [Required]
    [RegularExpression("^(light|dark)$", ErrorMessage = "Theme must be light or dark.")]
    public string PreferredTheme { get; set; } = "light";

    public bool EmailNotificationsEnabled { get; set; } = true;

    [Range(1, 168, ErrorMessage = "Reminder window must be between 1 and 168 hours.")]
    public int DeadlineReminderHours { get; set; } = 48;
}
