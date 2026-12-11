using TaskFlow.Business.DTOs;
using TaskFlow.Business.Interfaces;
using TaskFlow.Business.Validation;
using TaskFlow.Core.Common;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;
using TaskFlow.Core.Interfaces;

namespace TaskFlow.Business.Services;

public class TaskService : ITaskService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly INotificationService _notificationService;
    private readonly IActivityLogService _activityLogService;
    private readonly IFileStorageService _fileStorageService;

    public TaskService(
        IUnitOfWork unitOfWork,
        INotificationService notificationService,
        IActivityLogService activityLogService,
        IFileStorageService fileStorageService)
    {
        _unitOfWork = unitOfWork;
        _notificationService = notificationService;
        _activityLogService = activityLogService;
        _fileStorageService = fileStorageService;
    }

    public async Task<PagedResult<TaskListItemDto>> GetFilteredTasksAsync(string userId, TaskFilterCriteria criteria, CancellationToken ct = default)
    {
        var paged = await _unitOfWork.Tasks.GetFilteredTasksForUserAsync(userId, criteria, ct);
        return new PagedResult<TaskListItemDto>
        {
            Items = paged.Items.Select(MapToListItem).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount
        };
    }

    public async Task<ServiceResult<TaskDetailDto>> GetTaskDetailsAsync(int taskId, string userId, CancellationToken ct = default)
    {
        var task = await _unitOfWork.Tasks.GetWithDetailsAsync(taskId, ct);
        if (task is null)
            return ServiceResult<TaskDetailDto>.NotFound("Task not found.");

        var member = task.Project.Members.FirstOrDefault(m => m.UserId == userId);
        if (member is null)
            return ServiceResult<TaskDetailDto>.Forbidden("You do not have access to this task.");

        var role = member.Role;
        var isManager = role is ProjectRole.Owner or ProjectRole.Admin;
        var canEdit = isManager || task.CreatedById == userId || task.AssignedToId == userId;
        var canDelete = isManager || task.CreatedById == userId;

        var activities = await _activityLogService.GetForTaskAsync(taskId, 20, ct);

        var dto = new TaskDetailDto
        {
            Id = task.Id,
            Title = task.Title,
            Description = task.Description,
            ProjectId = task.ProjectId,
            ProjectName = task.Project.Name,
            AssignedToId = task.AssignedToId,
            AssignedToName = task.AssignedTo?.FullName,
            AssignedToAvatar = task.AssignedTo?.ProfileImage,
            CreatedById = task.CreatedById,
            CreatedByName = task.CreatedBy.FullName,
            Priority = task.Priority,
            Status = task.Status,
            OrderIndex = task.OrderIndex,
            StartDate = task.StartDate,
            DueDate = task.DueDate,
            CommentCount = task.Comments.Count,
            AttachmentCount = task.Attachments.Count,
            CreatedAt = task.CreatedAt,
            UpdatedAt = task.UpdatedAt,
            CanEdit = canEdit,
            CanDelete = canDelete,
            CanChangeStatus = canEdit,
            Comments = task.Comments
                .OrderByDescending(c => c.CreatedAt)
                .Select(c => new TaskCommentDto
                {
                    Id = c.Id,
                    TaskId = c.TaskId,
                    UserId = c.UserId,
                    UserFullName = c.User.FullName,
                    UserAvatar = c.User.ProfileImage,
                    Content = c.Content,
                    CreatedAt = c.CreatedAt,
                    CanDelete = isManager || c.UserId == userId
                }).ToList(),
            Attachments = task.Attachments
                .OrderByDescending(a => a.UploadedAt)
                .Select(a => new TaskAttachmentDto
                {
                    Id = a.Id,
                    TaskId = a.TaskId,
                    FileName = a.FileName,
                    ContentType = a.ContentType,
                    FileSizeBytes = a.FileSizeBytes,
                    UploadedById = a.UploadedById,
                    UploadedByName = a.UploadedBy.FullName,
                    UploadedAt = a.UploadedAt,
                    CanDelete = isManager || a.UploadedById == userId
                }).ToList(),
            Activities = activities.ToList(),
            ProjectMembers = task.Project.Members
                .OrderByDescending(m => m.Role)
                .ThenBy(m => m.User.FullName)
                .Select(m => new ProjectMemberDto
                {
                    Id = m.Id,
                    ProjectId = m.ProjectId,
                    ProjectName = task.Project.Name,
                    UserId = m.UserId,
                    FullName = m.User.FullName,
                    Email = m.User.Email ?? string.Empty,
                    ProfileImage = m.User.ProfileImage,
                    Role = m.Role,
                    JoinedAt = m.JoinedAt
                }).ToList()
        };

        return ServiceResult<TaskDetailDto>.Success(dto);
    }

    public async Task<ServiceResult<int>> CreateTaskAsync(CreateTaskDto dto, string actorUserId, CancellationToken ct = default)
    {
        var validation = DomainValidator.ValidateTaskInput(dto);
        if (!validation.Succeeded)
            return ServiceResult<int>.Failure(validation.ErrorMessage!);

        var project = await _unitOfWork.Projects.GetWithMembersAsync(dto.ProjectId, ct);
        if (project is null)
            return ServiceResult<int>.NotFound("Selected project does not exist.");

        var actorRole = project.Members.FirstOrDefault(m => m.UserId == actorUserId)?.Role;
        if (actorRole is null)
            return ServiceResult<int>.Forbidden("You are not a member of the selected project.");

        var assignedToId = string.IsNullOrWhiteSpace(dto.AssignedToId) ? null : dto.AssignedToId.Trim();
        if (assignedToId is not null)
        {
            var isAssigneeMember = project.Members.Any(m => m.UserId == assignedToId);
            if (!isAssigneeMember)
                return ServiceResult<int>.Failure("Assigned user must be a member of the selected project.");
        }

        var nextOrder = await _unitOfWork.Tasks.GetNextOrderIndexAsync(dto.ProjectId, dto.Status, ct);
        var now = DateTime.UtcNow;

        var task = new TaskItem
        {
            Title = dto.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            ProjectId = dto.ProjectId,
            AssignedToId = assignedToId,
            CreatedById = actorUserId,
            Priority = dto.Priority,
            Status = dto.Status,
            OrderIndex = nextOrder,
            StartDate = dto.StartDate,
            DueDate = dto.DueDate,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _unitOfWork.Tasks.AddAsync(task, ct);
        project.UpdatedAt = now;
        await _unitOfWork.SaveChangesAsync(ct);

        await _activityLogService.LogAsync(
            actorUserId,
            ActivityActionType.TaskCreated,
            $"Created task \"{task.Title}\" in \"{project.Name}\".",
            projectId: project.Id,
            taskId: task.Id,
            ct: ct);

        if (assignedToId is not null && assignedToId != actorUserId)
        {
            await _notificationService.CreateNotificationAsync(
                assignedToId,
                "New Task Assigned",
                $"You have been assigned to task \"{task.Title}\" in project \"{project.Name}\".",
                NotificationType.TaskAssigned,
                relatedEntityId: task.Id,
                actionUrl: $"/Tasks/Details/{task.Id}",
                ct: ct);
        }

        return ServiceResult<int>.Success(task.Id);
    }

    public async Task<ServiceResult> UpdateTaskAsync(UpdateTaskDto dto, string actorUserId, CancellationToken ct = default)
    {
        var validation = DomainValidator.ValidateTaskInput(dto);
        if (!validation.Succeeded)
            return validation;

        var task = await _unitOfWork.Tasks.GetWithDetailsAsync(dto.Id, ct);
        if (task is null)
            return ServiceResult.NotFound("Task not found.");

        var actorMember = task.Project.Members.FirstOrDefault(m => m.UserId == actorUserId);
        if (actorMember is null)
            return ServiceResult.Forbidden("You do not have access to this task.");

        var isManager = actorMember.Role is ProjectRole.Owner or ProjectRole.Admin;
        if (!isManager && task.CreatedById != actorUserId && task.AssignedToId != actorUserId)
            return ServiceResult.Forbidden("You can only edit tasks you created or are assigned to.");

        // Keep task within same project unless actor is manager of target project too
        if (dto.ProjectId != task.ProjectId)
        {
            var targetRole = await _unitOfWork.Projects.GetUserRoleAsync(dto.ProjectId, actorUserId, ct);
            if (targetRole is not (ProjectRole.Owner or ProjectRole.Admin))
                return ServiceResult.Forbidden("You do not have permission to move this task to the selected project.");
        }

        var targetProject = dto.ProjectId == task.ProjectId
            ? task.Project
            : await _unitOfWork.Projects.GetWithMembersAsync(dto.ProjectId, ct);

        if (targetProject is null)
            return ServiceResult.NotFound("Target project not found.");

        var assignedToId = string.IsNullOrWhiteSpace(dto.AssignedToId) ? null : dto.AssignedToId.Trim();
        if (assignedToId is not null && !targetProject.Members.Any(m => m.UserId == assignedToId))
            return ServiceResult.Failure("Assigned user must belong to the task's project.");

        var previousAssigneeId = task.AssignedToId;
        var previousStatus = task.Status;

        task.Title = dto.Title.Trim();
        task.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        task.ProjectId = dto.ProjectId;
        task.AssignedToId = assignedToId;
        task.Priority = dto.Priority;
        if (task.Status != dto.Status)
        {
            task.Status = dto.Status;
            task.OrderIndex = await _unitOfWork.Tasks.GetNextOrderIndexAsync(dto.ProjectId, dto.Status, ct);
        }
        task.StartDate = dto.StartDate;
        task.DueDate = dto.DueDate;
        task.UpdatedAt = DateTime.UtcNow;
        targetProject.UpdatedAt = DateTime.UtcNow;

        _unitOfWork.Tasks.Update(task);
        await _unitOfWork.SaveChangesAsync(ct);

        var actionType = previousStatus != task.Status ? ActivityActionType.TaskStatusChanged : ActivityActionType.TaskUpdated;
        var activityDesc = previousStatus != task.Status
            ? $"Updated task \"{task.Title}\" and changed status from {previousStatus.GetDisplayName()} to {task.Status.GetDisplayName()}."
            : $"Updated task \"{task.Title}\".";

        await _activityLogService.LogAsync(
            actorUserId,
            actionType,
            activityDesc,
            projectId: targetProject.Id,
            taskId: task.Id,
            ct: ct);

        await SendTaskUpdateNotificationsAsync(task, targetProject, actorUserId, previousAssigneeId, previousStatus, ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult> UpdateTaskStatusAsync(int taskId, TaskItemStatus newStatus, string actorUserId, CancellationToken ct = default)
    {
        var task = await _unitOfWork.Tasks.GetWithDetailsAsync(taskId, ct);
        if (task is null)
            return ServiceResult.NotFound("Task not found.");

        var actorMember = task.Project.Members.FirstOrDefault(m => m.UserId == actorUserId);
        if (actorMember is null)
            return ServiceResult.Forbidden("You do not have access to this task.");

        var isManager = actorMember.Role is ProjectRole.Owner or ProjectRole.Admin;
        if (!isManager && task.CreatedById != actorUserId && task.AssignedToId != actorUserId)
            return ServiceResult.Forbidden("You can only update status for tasks you created or are assigned to.");

        if (task.Status == newStatus)
            return ServiceResult.Success();

        var previousStatus = task.Status;
        task.Status = newStatus;
        task.OrderIndex = await _unitOfWork.Tasks.GetNextOrderIndexAsync(task.ProjectId, newStatus, ct);
        task.UpdatedAt = DateTime.UtcNow;
        task.Project.UpdatedAt = DateTime.UtcNow;

        _unitOfWork.Tasks.Update(task);
        await _unitOfWork.SaveChangesAsync(ct);

        await _activityLogService.LogAsync(
            actorUserId,
            ActivityActionType.TaskStatusChanged,
            $"Moved task \"{task.Title}\" from {previousStatus.GetDisplayName()} to {newStatus.GetDisplayName()}.",
            projectId: task.ProjectId,
            taskId: task.Id,
            ct: ct);

        await SendTaskUpdateNotificationsAsync(task, task.Project, actorUserId, task.AssignedToId, previousStatus, ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult> DeleteTaskAsync(int taskId, string actorUserId, CancellationToken ct = default)
    {
        var task = await _unitOfWork.Tasks.GetWithDetailsAsync(taskId, ct);
        if (task is null)
            return ServiceResult.NotFound("Task not found.");

        var actorMember = task.Project.Members.FirstOrDefault(m => m.UserId == actorUserId);
        if (actorMember is null)
            return ServiceResult.Forbidden("You do not have access to this task.");

        var isManager = actorMember.Role is ProjectRole.Owner or ProjectRole.Admin;
        if (!isManager && task.CreatedById != actorUserId)
            return ServiceResult.Forbidden("Only project Owners, Admins, or the task creator can delete this task.");

        var projectId = task.ProjectId;
        var taskTitle = task.Title;

        foreach (var attachment in task.Attachments)
        {
            _fileStorageService.DeleteFileIfExists(attachment.FilePath, isPublicWebRoot: false);
        }

        await _unitOfWork.Tasks.ClearActivityLogTaskReferenceAsync(taskId, ct);
        _unitOfWork.Tasks.Remove(task);
        await _unitOfWork.SaveChangesAsync(ct);

        await _activityLogService.LogAsync(
            actorUserId,
            ActivityActionType.TaskDeleted,
            $"Deleted task \"{taskTitle}\".",
            projectId: projectId,
            ct: ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult<TaskCommentDto>> AddCommentAsync(int taskId, string content, string actorUserId, CancellationToken ct = default)
    {
        var trimmed = content?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return ServiceResult<TaskCommentDto>.Failure("Comment cannot be empty.");

        if (trimmed.Length > 2000)
            return ServiceResult<TaskCommentDto>.Failure("Comment cannot exceed 2000 characters.");

        var task = await _unitOfWork.Tasks.GetWithDetailsAsync(taskId, ct);
        if (task is null)
            return ServiceResult<TaskCommentDto>.NotFound("Task not found.");

        var member = task.Project.Members.FirstOrDefault(m => m.UserId == actorUserId);
        if (member is null)
            return ServiceResult<TaskCommentDto>.Forbidden("You do not have access to this task.");

        var comment = new TaskComment
        {
            TaskId = taskId,
            UserId = actorUserId,
            Content = trimmed,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.Tasks.AddCommentAsync(comment, ct);
        task.UpdatedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        await _activityLogService.LogAsync(
            actorUserId,
            ActivityActionType.CommentAdded,
            $"Commented on task \"{task.Title}\".",
            projectId: task.ProjectId,
            taskId: task.Id,
            ct: ct);

        if (!string.IsNullOrEmpty(task.AssignedToId) && task.AssignedToId != actorUserId)
        {
            await _notificationService.CreateNotificationAsync(
                task.AssignedToId,
                "New Comment on Your Task",
                $"{member.User.FullName} commented on \"{task.Title}\".",
                NotificationType.TaskCommented,
                relatedEntityId: task.Id,
                actionUrl: $"/Tasks/Details/{task.Id}",
                ct: ct);
        }

        return ServiceResult<TaskCommentDto>.Success(new TaskCommentDto
        {
            Id = comment.Id,
            TaskId = comment.TaskId,
            UserId = comment.UserId,
            UserFullName = member.User.FullName,
            UserAvatar = member.User.ProfileImage,
            Content = comment.Content,
            CreatedAt = comment.CreatedAt,
            CanDelete = true
        });
    }

    public async Task<ServiceResult> DeleteCommentAsync(int commentId, string actorUserId, CancellationToken ct = default)
    {
        var comment = await _unitOfWork.Tasks.GetCommentByIdAsync(commentId, ct);
        if (comment is null)
            return ServiceResult.NotFound("Comment not found.");

        var role = await _unitOfWork.Projects.GetUserRoleAsync(comment.Task.ProjectId, actorUserId, ct);
        if (role is null)
            return ServiceResult.Forbidden();

        if (comment.UserId != actorUserId && role is not (ProjectRole.Owner or ProjectRole.Admin))
            return ServiceResult.Forbidden("You can only delete your own comments.");

        _unitOfWork.Tasks.RemoveComment(comment);
        await _unitOfWork.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult<TaskAttachmentDto>> AddAttachmentAsync(int taskId, UploadedFilePayload file, string actorUserId, CancellationToken ct = default)
    {
        var task = await _unitOfWork.Tasks.GetWithDetailsAsync(taskId, ct);
        if (task is null)
            return ServiceResult<TaskAttachmentDto>.NotFound("Task not found.");

        var member = task.Project.Members.FirstOrDefault(m => m.UserId == actorUserId);
        if (member is null)
            return ServiceResult<TaskAttachmentDto>.Forbidden("You do not have access to this task.");

        var storageResult = await _fileStorageService.SaveTaskAttachmentAsync(file, ct);
        if (!storageResult.Succeeded)
            return ServiceResult<TaskAttachmentDto>.Failure(storageResult.ErrorMessage!);

        var attachment = new TaskAttachment
        {
            TaskId = taskId,
            FileName = Path.GetFileName(file.FileName),
            FilePath = storageResult.Data!,
            ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            FileSizeBytes = file.FileSizeBytes,
            UploadedById = actorUserId,
            UploadedAt = DateTime.UtcNow
        };

        await _unitOfWork.Tasks.AddAttachmentAsync(attachment, ct);
        task.UpdatedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        await _activityLogService.LogAsync(
            actorUserId,
            ActivityActionType.AttachmentUploaded,
            $"Uploaded attachment \"{attachment.FileName}\" to task \"{task.Title}\".",
            projectId: task.ProjectId,
            taskId: task.Id,
            ct: ct);

        return ServiceResult<TaskAttachmentDto>.Success(new TaskAttachmentDto
        {
            Id = attachment.Id,
            TaskId = attachment.TaskId,
            FileName = attachment.FileName,
            ContentType = attachment.ContentType,
            FileSizeBytes = attachment.FileSizeBytes,
            UploadedById = attachment.UploadedById,
            UploadedByName = member.User.FullName,
            UploadedAt = attachment.UploadedAt,
            CanDelete = true
        });
    }

    public async Task<ServiceResult<FileDownloadDto>> GetAttachmentDownloadAsync(int attachmentId, string actorUserId, CancellationToken ct = default)
    {
        var attachment = await _unitOfWork.Tasks.GetAttachmentByIdAsync(attachmentId, ct);
        if (attachment is null)
            return ServiceResult<FileDownloadDto>.NotFound("Attachment not found.");

        var isMember = await _unitOfWork.Projects.IsUserMemberAsync(attachment.Task.ProjectId, actorUserId, ct);
        if (!isMember)
            return ServiceResult<FileDownloadDto>.Forbidden("You do not have access to download this attachment.");

        var physicalPath = _fileStorageService.ResolveAttachmentPhysicalPath(attachment.FilePath);
        if (!File.Exists(physicalPath))
            return ServiceResult<FileDownloadDto>.NotFound("Attachment file is missing from storage.");

        return ServiceResult<FileDownloadDto>.Success(new FileDownloadDto
        {
            FileName = attachment.FileName,
            ContentType = attachment.ContentType,
            PhysicalPath = physicalPath
        });
    }

    public async Task<ServiceResult> DeleteAttachmentAsync(int attachmentId, string actorUserId, CancellationToken ct = default)
    {
        var attachment = await _unitOfWork.Tasks.GetAttachmentByIdAsync(attachmentId, ct);
        if (attachment is null)
            return ServiceResult.NotFound("Attachment not found.");

        var role = await _unitOfWork.Projects.GetUserRoleAsync(attachment.Task.ProjectId, actorUserId, ct);
        if (role is null)
            return ServiceResult.Forbidden();

        if (attachment.UploadedById != actorUserId && role is not (ProjectRole.Owner or ProjectRole.Admin))
            return ServiceResult.Forbidden("Only the uploader or a project manager can delete this attachment.");

        var filePath = attachment.FilePath;
        _unitOfWork.Tasks.RemoveAttachment(attachment);
        await _unitOfWork.SaveChangesAsync(ct);

        _fileStorageService.DeleteFileIfExists(filePath, isPublicWebRoot: false);
        return ServiceResult.Success();
    }

    private async Task SendTaskUpdateNotificationsAsync(
        TaskItem task,
        Project project,
        string actorUserId,
        string? previousAssigneeId,
        TaskItemStatus previousStatus,
        CancellationToken ct)
    {
        var notifiedUsers = new HashSet<string> { actorUserId };

        if (!string.IsNullOrEmpty(task.AssignedToId) && task.AssignedToId != previousAssigneeId && notifiedUsers.Add(task.AssignedToId))
        {
            await _notificationService.CreateNotificationAsync(
                task.AssignedToId,
                "Task Assigned to You",
                $"You were assigned to \"{task.Title}\" in project \"{project.Name}\".",
                NotificationType.TaskAssigned,
                relatedEntityId: task.Id,
                actionUrl: $"/Tasks/Details/{task.Id}",
                ct: ct);
        }

        if (previousStatus != TaskItemStatus.Done && task.Status == TaskItemStatus.Done)
        {
            var recipients = new[] { project.OwnerId, task.CreatedById, task.AssignedToId }
                .Where(id => !string.IsNullOrEmpty(id))
                .Select(id => id!)
                .Distinct();

            foreach (var recipientId in recipients)
            {
                if (notifiedUsers.Add(recipientId))
                {
                    await _notificationService.CreateNotificationAsync(
                        recipientId,
                        "Task Completed",
                        $"Task \"{task.Title}\" in project \"{project.Name}\" has been marked as Done.",
                        NotificationType.TaskCompleted,
                        relatedEntityId: task.Id,
                        actionUrl: $"/Tasks/Details/{task.Id}",
                        ct: ct);
                }
            }
        }
        else if (!string.IsNullOrEmpty(task.AssignedToId) && notifiedUsers.Add(task.AssignedToId))
        {
            await _notificationService.CreateNotificationAsync(
                task.AssignedToId,
                "Task Updated",
                $"Task \"{task.Title}\" assigned to you in \"{project.Name}\" was updated.",
                NotificationType.TaskUpdated,
                relatedEntityId: task.Id,
                actionUrl: $"/Tasks/Details/{task.Id}",
                ct: ct);
        }
    }

    private static TaskListItemDto MapToListItem(TaskItem t) => new()
    {
        Id = t.Id,
        Title = t.Title,
        Description = t.Description,
        ProjectId = t.ProjectId,
        ProjectName = t.Project?.Name ?? string.Empty,
        AssignedToId = t.AssignedToId,
        AssignedToName = t.AssignedTo?.FullName,
        AssignedToAvatar = t.AssignedTo?.ProfileImage,
        CreatedById = t.CreatedById,
        CreatedByName = t.CreatedBy?.FullName ?? string.Empty,
        Priority = t.Priority,
        Status = t.Status,
        OrderIndex = t.OrderIndex,
        StartDate = t.StartDate,
        DueDate = t.DueDate,
        CommentCount = t.Comments?.Count ?? 0,
        AttachmentCount = t.Attachments?.Count ?? 0,
        CreatedAt = t.CreatedAt,
        UpdatedAt = t.UpdatedAt
    };
}
