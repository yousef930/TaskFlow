using TaskFlow.Business.DTOs;
using TaskFlow.Business.Interfaces;
using TaskFlow.Core.Common;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;
using TaskFlow.Core.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace TaskFlow.Business.Services;

public class ActivityLogService : IActivityLogService
{
    private readonly IUnitOfWork _unitOfWork;

    public ActivityLogService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task LogAsync(string userId, ActivityActionType actionType, string description, int? projectId = null, int? taskId = null, CancellationToken ct = default)
    {
        var entry = new ActivityLog
        {
            UserId = userId,
            ActionType = actionType,
            Description = description.Length > 500 ? description[..500] : description,
            ProjectId = projectId,
            TaskId = taskId,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.ActivityLogs.AddAsync(entry, ct);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ActivityLogDto>> GetRecentForUserAsync(string userId, int count = 15, CancellationToken ct = default)
    {
        var logs = await _unitOfWork.ActivityLogs.GetRecentForUserAsync(userId, count, ct);
        return logs.Select(MapToDto).ToList();
    }

    public async Task<IReadOnlyList<ActivityLogDto>> GetForProjectAsync(int projectId, int count = 25, CancellationToken ct = default)
    {
        var logs = await _unitOfWork.ActivityLogs.GetForProjectAsync(projectId, count, ct);
        return logs.Select(MapToDto).ToList();
    }

    public async Task<IReadOnlyList<ActivityLogDto>> GetForTaskAsync(int taskId, int count = 25, CancellationToken ct = default)
    {
        var logs = await _unitOfWork.ActivityLogs.GetForTaskAsync(taskId, count, ct);
        return logs.Select(MapToDto).ToList();
    }

    private static ActivityLogDto MapToDto(ActivityLog log) => new()
    {
        Id = log.Id,
        ProjectId = log.ProjectId,
        ProjectName = log.Project?.Name,
        TaskId = log.TaskId,
        TaskTitle = log.Task?.Title,
        UserId = log.UserId,
        UserFullName = log.User?.FullName ?? "Unknown User",
        UserAvatar = log.User?.ProfileImage,
        ActionType = log.ActionType,
        Description = log.Description,
        CreatedAt = log.CreatedAt
    };
}

public class NotificationService : INotificationService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly UserManager<ApplicationUser> _userManager;

    public NotificationService(IUnitOfWork unitOfWork, UserManager<ApplicationUser> userManager)
    {
        _unitOfWork = unitOfWork;
        _userManager = userManager;
    }

    public async Task<PagedResult<NotificationDto>> GetNotificationsPagedAsync(string userId, bool unreadOnly, int pageNumber = 1, int pageSize = 15, CancellationToken ct = default)
    {
        var paged = await _unitOfWork.Notifications.GetUserNotificationsPagedAsync(userId, unreadOnly, pageNumber, pageSize, ct);
        return new PagedResult<NotificationDto>
        {
            Items = paged.Items.Select(MapToDto).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount
        };
    }

    public async Task<NotificationFeedDto> GetRecentFeedAsync(string userId, int count = 8, CancellationToken ct = default)
    {
        var items = await _unitOfWork.Notifications.GetRecentUserNotificationsAsync(userId, count, ct);
        var unreadCount = await _unitOfWork.Notifications.GetUnreadCountAsync(userId, ct);

        return new NotificationFeedDto
        {
            UnreadCount = unreadCount,
            Items = items.Select(MapToDto).ToList()
        };
    }

    public async Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default)
        => await _unitOfWork.Notifications.GetUnreadCountAsync(userId, ct);

    public async Task CreateNotificationAsync(string userId, string title, string message, NotificationType type, int? relatedEntityId = null, string? actionUrl = null, CancellationToken ct = default)
    {
        var notification = new Notification
        {
            UserId = userId,
            Title = title.Length > 150 ? title[..150] : title,
            Message = message.Length > 500 ? message[..500] : message,
            Type = type,
            RelatedEntityId = relatedEntityId,
            ActionUrl = actionUrl,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.Notifications.AddAsync(notification, ct);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<ServiceResult> MarkAsReadAsync(int notificationId, string userId, CancellationToken ct = default)
    {
        var notification = await _unitOfWork.Notifications.GetByIdAsync(notificationId, ct);
        if (notification is null)
            return ServiceResult.NotFound("Notification not found.");

        if (notification.UserId != userId)
            return ServiceResult.Forbidden();

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            _unitOfWork.Notifications.Update(notification);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        return ServiceResult.Success();
    }

    public async Task MarkAllAsReadAsync(string userId, CancellationToken ct = default)
    {
        await _unitOfWork.Notifications.MarkAllAsReadAsync(userId, ct);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<int> GenerateApproachingDeadlineNotificationsForUserAsync(string userId, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null) return 0;

        var reminderHours = Math.Clamp(user.DeadlineReminderHours, 1, 168);
        var now = DateTime.UtcNow;
        var threshold = now.AddHours(reminderHours);

        var upcomingTasks = await _unitOfWork.Tasks.GetUpcomingDeadlineTasksAsync(userId, now, threshold, ct);
        var created = 0;

        foreach (var task in upcomingTasks)
        {
            var alreadySent = await _unitOfWork.Notifications.ExistsRecentNotificationAsync(
                userId,
                NotificationType.DeadlineApproaching,
                task.Id,
                TimeSpan.FromHours(24),
                ct);

            if (alreadySent) continue;

            var hoursLeft = Math.Max(1, (int)Math.Ceiling((task.DueDate!.Value - now).TotalHours));
            var timeLabel = hoursLeft <= 24 ? $"{hoursLeft} hour(s)" : $"{Math.Ceiling(hoursLeft / 24.0)} day(s)";

            await _unitOfWork.Notifications.AddAsync(new Notification
            {
                UserId = userId,
                Title = "Deadline Approaching",
                Message = $"Task \"{task.Title}\" in project \"{task.Project.Name}\" is due in {timeLabel}.",
                Type = NotificationType.DeadlineApproaching,
                RelatedEntityId = task.Id,
                ActionUrl = $"/Tasks/Details/{task.Id}",
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            }, ct);
            created++;
        }

        if (created > 0)
            await _unitOfWork.SaveChangesAsync(ct);

        return created;
    }

    public async Task<int> GenerateApproachingDeadlineNotificationsGlobalAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var maxThreshold = now.AddHours(168);
        var tasks = await _unitOfWork.Tasks.GetTasksWithApproachingDeadlinesGlobalAsync(now, maxThreshold, ct);
        var created = 0;

        foreach (var task in tasks)
        {
            if (task.AssignedTo is null || string.IsNullOrEmpty(task.AssignedToId) || !task.DueDate.HasValue)
                continue;

            var reminderHours = Math.Clamp(task.AssignedTo.DeadlineReminderHours, 1, 168);
            if (task.DueDate.Value > now.AddHours(reminderHours))
                continue;

            var alreadySent = await _unitOfWork.Notifications.ExistsRecentNotificationAsync(
                task.AssignedToId,
                NotificationType.DeadlineApproaching,
                task.Id,
                TimeSpan.FromHours(24),
                ct);

            if (alreadySent) continue;

            var hoursLeft = Math.Max(1, (int)Math.Ceiling((task.DueDate.Value - now).TotalHours));
            var timeLabel = hoursLeft <= 24 ? $"{hoursLeft} hour(s)" : $"{Math.Ceiling(hoursLeft / 24.0)} day(s)";

            await _unitOfWork.Notifications.AddAsync(new Notification
            {
                UserId = task.AssignedToId,
                Title = "Deadline Approaching",
                Message = $"Task \"{task.Title}\" in project \"{task.Project.Name}\" is due in {timeLabel}.",
                Type = NotificationType.DeadlineApproaching,
                RelatedEntityId = task.Id,
                ActionUrl = $"/Tasks/Details/{task.Id}",
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            }, ct);
            created++;
        }

        if (created > 0)
            await _unitOfWork.SaveChangesAsync(ct);

        return created;
    }

    private static NotificationDto MapToDto(Notification n) => new()
    {
        Id = n.Id,
        Title = n.Title,
        Message = n.Message,
        Type = n.Type,
        RelatedEntityId = n.RelatedEntityId,
        ActionUrl = n.ActionUrl,
        IsRead = n.IsRead,
        CreatedAt = n.CreatedAt
    };
}
