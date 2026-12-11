using Microsoft.AspNetCore.Identity;
using TaskFlow.Business.DTOs;
using TaskFlow.Business.Interfaces;
using TaskFlow.Core.Common;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;
using TaskFlow.Core.Interfaces;

namespace TaskFlow.Business.Services;

public class KanbanService : IKanbanService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly INotificationService _notificationService;
    private readonly IActivityLogService _activityLogService;

    public KanbanService(
        IUnitOfWork unitOfWork,
        INotificationService notificationService,
        IActivityLogService activityLogService)
    {
        _unitOfWork = unitOfWork;
        _notificationService = notificationService;
        _activityLogService = activityLogService;
    }

    public async Task<ServiceResult<KanbanBoardDto>> GetBoardAsync(string userId, int? projectId = null, CancellationToken ct = default)
    {
        var projects = await _unitOfWork.Projects.GetAllUserProjectsAsync(userId, ct);

        if (projectId.HasValue && projects.All(p => p.Id != projectId.Value))
            return ServiceResult<KanbanBoardDto>.Forbidden("You do not have access to this project's board.");

        var roleLookup = projects.ToDictionary(
            p => p.Id,
            p => p.Members.FirstOrDefault(m => m.UserId == userId)?.Role ?? ProjectRole.Member);

        var tasks = await _unitOfWork.Tasks.GetTasksForKanbanAsync(userId, projectId, ct);

        var columns = Enum.GetValues<TaskItemStatus>()
            .Select(status => new KanbanColumnDto
            {
                Status = status,
                Title = status.GetDisplayName(),
                Cards = tasks
                    .Where(t => t.Status == status)
                    .OrderBy(t => t.OrderIndex)
                    .ThenByDescending(t => t.Priority)
                    .Select(t =>
                    {
                        var role = roleLookup.GetValueOrDefault(t.ProjectId, ProjectRole.Member);
                        var canMove = role is ProjectRole.Owner or ProjectRole.Admin || t.AssignedToId == userId || t.CreatedById == userId;

                        return new KanbanCardDto
                        {
                            Id = t.Id,
                            Title = t.Title,
                            ProjectId = t.ProjectId,
                            ProjectName = t.Project.Name,
                            AssignedToId = t.AssignedToId,
                            AssignedToName = t.AssignedTo?.FullName,
                            AssignedToAvatar = t.AssignedTo?.ProfileImage,
                            Priority = t.Priority,
                            Status = t.Status,
                            OrderIndex = t.OrderIndex,
                            DueDate = t.DueDate,
                            CommentCount = t.Comments.Count,
                            AttachmentCount = t.Attachments.Count,
                            CanMove = canMove
                        };
                    }).ToList()
            }).ToList();

        var selectedProject = projectId.HasValue ? projects.FirstOrDefault(p => p.Id == projectId.Value) : null;
        var now = DateTime.UtcNow;

        return ServiceResult<KanbanBoardDto>.Success(new KanbanBoardDto
        {
            SelectedProjectId = projectId,
            SelectedProjectName = selectedProject?.Name,
            Projects = projects.Select(p => new ProjectSelectItemDto
            {
                Id = p.Id,
                Name = p.Name,
                UserRole = roleLookup[p.Id]
            }).ToList(),
            Columns = columns,
            TotalTasks = tasks.Count,
            OverdueTasks = tasks.Count(t => t.DueDate.HasValue && t.DueDate.Value < now && t.Status != TaskItemStatus.Done)
        });
    }

    public async Task<ServiceResult<KanbanCardDto>> MoveTaskAsync(MoveKanbanTaskDto dto, string actorUserId, CancellationToken ct = default)
    {
        var task = await _unitOfWork.Tasks.GetWithDetailsAsync(dto.TaskId, ct);
        if (task is null)
            return ServiceResult<KanbanCardDto>.NotFound("Task not found.");

        var member = task.Project.Members.FirstOrDefault(m => m.UserId == actorUserId);
        if (member is null)
            return ServiceResult<KanbanCardDto>.Forbidden("You do not have access to this task.");

        var isManager = member.Role is ProjectRole.Owner or ProjectRole.Admin;
        if (!isManager && task.AssignedToId != actorUserId && task.CreatedById != actorUserId)
            return ServiceResult<KanbanCardDto>.Forbidden("You can only move tasks assigned to you, created by you, or within projects you manage.");

        var previousStatus = task.Status;
        task.Status = dto.TargetStatus;
        task.OrderIndex = Math.Max(0, dto.TargetOrderIndex);
        task.UpdatedAt = DateTime.UtcNow;
        task.Project.UpdatedAt = DateTime.UtcNow;

        _unitOfWork.Tasks.Update(task);
        await _unitOfWork.SaveChangesAsync(ct);

        if (previousStatus != dto.TargetStatus)
        {
            await _activityLogService.LogAsync(
                actorUserId,
                ActivityActionType.TaskStatusChanged,
                $"Moved \"{task.Title}\" on Kanban board from {previousStatus.GetDisplayName()} to {dto.TargetStatus.GetDisplayName()}.",
                projectId: task.ProjectId,
                taskId: task.Id,
                ct: ct);

            if (dto.TargetStatus == TaskItemStatus.Done)
            {
                var recipients = new[] { task.Project.OwnerId, task.CreatedById, task.AssignedToId }
                    .Where(id => !string.IsNullOrEmpty(id) && id != actorUserId)
                    .Select(id => id!)
                    .Distinct();

                foreach (var recipientId in recipients)
                {
                    await _notificationService.CreateNotificationAsync(
                        recipientId,
                        "Task Completed",
                        $"Task \"{task.Title}\" in \"{task.Project.Name}\" was moved to Done.",
                        NotificationType.TaskCompleted,
                        relatedEntityId: task.Id,
                        actionUrl: $"/Tasks/Details/{task.Id}",
                        ct: ct);
                }
            }
            else if (!string.IsNullOrEmpty(task.AssignedToId) && task.AssignedToId != actorUserId)
            {
                await _notificationService.CreateNotificationAsync(
                    task.AssignedToId,
                    "Task Status Updated",
                    $"Task \"{task.Title}\" was moved to {dto.TargetStatus.GetDisplayName()}.",
                    NotificationType.TaskUpdated,
                    relatedEntityId: task.Id,
                    actionUrl: $"/Tasks/Details/{task.Id}",
                    ct: ct);
            }
        }

        return ServiceResult<KanbanCardDto>.Success(new KanbanCardDto
        {
            Id = task.Id,
            Title = task.Title,
            ProjectId = task.ProjectId,
            ProjectName = task.Project.Name,
            AssignedToId = task.AssignedToId,
            AssignedToName = task.AssignedTo?.FullName,
            AssignedToAvatar = task.AssignedTo?.ProfileImage,
            Priority = task.Priority,
            Status = task.Status,
            OrderIndex = task.OrderIndex,
            DueDate = task.DueDate,
            CommentCount = task.Comments.Count,
            AttachmentCount = task.Attachments.Count,
            CanMove = true
        });
    }
}

public class DashboardService : IDashboardService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly INotificationService _notificationService;
    private readonly IActivityLogService _activityLogService;

    public DashboardService(
        IUnitOfWork unitOfWork,
        INotificationService notificationService,
        IActivityLogService activityLogService)
    {
        _unitOfWork = unitOfWork;
        _notificationService = notificationService;
        _activityLogService = activityLogService;
    }

    public async Task<DashboardDto> GetDashboardAsync(string userId, CancellationToken ct = default)
    {
        // Keep approaching deadline notifications fresh
        await _notificationService.GenerateApproachingDeadlineNotificationsForUserAsync(userId, ct);

        var projects = await _unitOfWork.Projects.GetAllUserProjectsAsync(userId, ct);
        var tasks = await _unitOfWork.Tasks.GetUserAccessibleTasksAsync(userId, ct);
        var activities = await _activityLogService.GetRecentForUserAsync(userId, 10, ct);
        var notificationFeed = await _notificationService.GetRecentFeedAsync(userId, 6, ct);

        var now = DateTime.UtcNow;

        var projectDtos = projects.Select(p => new ProjectListItemDto
        {
            Id = p.Id,
            Name = p.Name,
            Description = p.Description,
            StartDate = p.StartDate,
            EndDate = p.EndDate,
            Status = p.Status,
            OwnerId = p.OwnerId,
            OwnerName = p.Owner?.FullName ?? string.Empty,
            CurrentUserRole = p.Members.FirstOrDefault(m => m.UserId == userId)?.Role ?? ProjectRole.Member,
            MemberCount = p.Members.Count,
            TotalTasks = p.Tasks.Count,
            CompletedTasks = p.Tasks.Count(t => t.Status == TaskItemStatus.Done),
            CreatedAt = p.CreatedAt,
            UpdatedAt = p.UpdatedAt
        }).ToList();

        var upcomingDeadlines = tasks
            .Where(t => t.Status != TaskItemStatus.Done && t.DueDate.HasValue)
            .OrderBy(t => t.DueDate)
            .Take(6)
            .Select(t => new TaskListItemDto
            {
                Id = t.Id,
                Title = t.Title,
                ProjectId = t.ProjectId,
                ProjectName = t.Project.Name,
                AssignedToId = t.AssignedToId,
                AssignedToName = t.AssignedTo?.FullName,
                AssignedToAvatar = t.AssignedTo?.ProfileImage,
                Priority = t.Priority,
                Status = t.Status,
                DueDate = t.DueDate,
                CreatedAt = t.CreatedAt,
                UpdatedAt = t.UpdatedAt
            }).ToList();

        return new DashboardDto
        {
            TotalProjects = projects.Count,
            ActiveProjects = projects.Count(p => p.Status == ProjectStatus.Active),
            CompletedProjects = projects.Count(p => p.Status == ProjectStatus.Completed),
            PlanningProjects = projects.Count(p => p.Status == ProjectStatus.Planning),
            OnHoldProjects = projects.Count(p => p.Status == ProjectStatus.OnHold),

            TotalTasks = tasks.Count,
            CompletedTasks = tasks.Count(t => t.Status == TaskItemStatus.Done),
            PendingTasks = tasks.Count(t => t.Status != TaskItemStatus.Done),
            OverdueTasks = tasks.Count(t => t.DueDate.HasValue && t.DueDate.Value < now && t.Status != TaskItemStatus.Done),
            TasksAssignedToMe = tasks.Count(t => t.AssignedToId == userId && t.Status != TaskItemStatus.Done),

            StatusDistribution = new List<ChartDataPointDto>
            {
                new() { Label = "To Do", Value = tasks.Count(t => t.Status == TaskItemStatus.ToDo), Color = "#64748b" },
                new() { Label = "In Progress", Value = tasks.Count(t => t.Status == TaskItemStatus.InProgress), Color = "#3b82f6" },
                new() { Label = "Review", Value = tasks.Count(t => t.Status == TaskItemStatus.Review), Color = "#f59e0b" },
                new() { Label = "Done", Value = tasks.Count(t => t.Status == TaskItemStatus.Done), Color = "#10b981" }
            },
            PriorityDistribution = new List<ChartDataPointDto>
            {
                new() { Label = "Low", Value = tasks.Count(t => t.Priority == TaskPriority.Low), Color = "#64748b" },
                new() { Label = "Medium", Value = tasks.Count(t => t.Priority == TaskPriority.Medium), Color = "#3b82f6" },
                new() { Label = "High", Value = tasks.Count(t => t.Priority == TaskPriority.High), Color = "#f97316" },
                new() { Label = "Urgent", Value = tasks.Count(t => t.Priority == TaskPriority.Urgent), Color = "#ef4444" }
            },
            ProjectProgressList = projectDtos.Take(6).ToList(),
            RecentProjects = projectDtos.OrderByDescending(p => p.CreatedAt).Take(5).ToList(),
            UpcomingDeadlines = upcomingDeadlines,
            RecentActivities = activities.ToList(),
            RecentNotifications = notificationFeed.Items
        };
    }
}

public class UserService : IUserService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFileStorageService _fileStorageService;

    public UserService(
        UserManager<ApplicationUser> userManager,
        IUnitOfWork unitOfWork,
        IFileStorageService fileStorageService)
    {
        _userManager = userManager;
        _unitOfWork = unitOfWork;
        _fileStorageService = fileStorageService;
    }

    public async Task<ServiceResult<UserProfileDto>> GetProfileAsync(string userId, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return ServiceResult<UserProfileDto>.NotFound("User account not found.");

        var projects = await _unitOfWork.Projects.GetAllUserProjectsAsync(userId, ct);
        var tasks = await _unitOfWork.Tasks.GetUserAccessibleTasksAsync(userId, ct);

        return ServiceResult<UserProfileDto>.Success(new UserProfileDto
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            JobTitle = user.JobTitle,
            Bio = user.Bio,
            ProfileImage = user.ProfileImage,
            PreferredTheme = user.PreferredTheme,
            EmailNotificationsEnabled = user.EmailNotificationsEnabled,
            DeadlineReminderHours = user.DeadlineReminderHours,
            CreatedAt = user.CreatedAt,
            OwnedProjectsCount = projects.Count(p => p.OwnerId == userId),
            ParticipatedProjectsCount = projects.Count,
            AssignedTasksCount = tasks.Count(t => t.AssignedToId == userId),
            CompletedTasksCount = tasks.Count(t => t.AssignedToId == userId && t.Status == TaskItemStatus.Done)
        });
    }

    public async Task<ServiceResult> UpdateProfileAsync(string userId, UpdateProfileDto dto, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return ServiceResult.NotFound("User not found.");

        if (string.IsNullOrWhiteSpace(dto.FullName) || dto.FullName.Trim().Length < 2)
            return ServiceResult.Failure("Full name must be at least 2 characters.");

        user.FullName = dto.FullName.Trim();
        user.JobTitle = string.IsNullOrWhiteSpace(dto.JobTitle) ? null : dto.JobTitle.Trim();
        user.Bio = string.IsNullOrWhiteSpace(dto.Bio) ? null : dto.Bio.Trim();

        var result = await _userManager.UpdateAsync(user);
        return result.Succeeded
            ? ServiceResult.Success()
            : ServiceResult.Failure(string.Join(" ", result.Errors.Select(e => e.Description)));
    }

    public async Task<ServiceResult<string>> UpdateAvatarAsync(string userId, UploadedFilePayload file, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return ServiceResult<string>.NotFound("User not found.");

        var saveResult = await _fileStorageService.SaveProfileAvatarAsync(file, ct);
        if (!saveResult.Succeeded)
            return ServiceResult<string>.Failure(saveResult.ErrorMessage!);

        var oldAvatar = user.ProfileImage;
        user.ProfileImage = saveResult.Data;

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            _fileStorageService.DeleteFileIfExists(saveResult.Data!, isPublicWebRoot: true);
            return ServiceResult<string>.Failure(string.Join(" ", updateResult.Errors.Select(e => e.Description)));
        }

        if (!string.IsNullOrWhiteSpace(oldAvatar))
        {
            _fileStorageService.DeleteFileIfExists(oldAvatar, isPublicWebRoot: true);
        }

        return ServiceResult<string>.Success(user.ProfileImage!);
    }

    public async Task<ServiceResult> UpdateSettingsAsync(string userId, UpdateSettingsDto dto, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            return ServiceResult.NotFound("User not found.");

        user.PreferredTheme = dto.PreferredTheme is "dark" ? "dark" : "light";
        user.EmailNotificationsEnabled = dto.EmailNotificationsEnabled;
        user.DeadlineReminderHours = Math.Clamp(dto.DeadlineReminderHours, 1, 168);

        var result = await _userManager.UpdateAsync(user);
        return result.Succeeded
            ? ServiceResult.Success()
            : ServiceResult.Failure(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
