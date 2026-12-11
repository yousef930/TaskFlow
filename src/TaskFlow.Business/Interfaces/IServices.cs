using TaskFlow.Business.DTOs;
using TaskFlow.Core.Common;
using TaskFlow.Core.Enums;

namespace TaskFlow.Business.Interfaces;

public interface IProjectService
{
    Task<PagedResult<ProjectListItemDto>> GetUserProjectsAsync(string userId, ProjectFilterCriteria criteria, CancellationToken ct = default);
    Task<IReadOnlyList<ProjectSelectItemDto>> GetUserProjectSelectListAsync(string userId, CancellationToken ct = default);
    Task<ServiceResult<ProjectDetailDto>> GetProjectDetailsAsync(int projectId, string userId, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateProjectAsync(CreateProjectDto dto, string ownerId, CancellationToken ct = default);
    Task<ServiceResult> UpdateProjectAsync(UpdateProjectDto dto, string userId, CancellationToken ct = default);
    Task<ServiceResult> DeleteProjectAsync(int projectId, string userId, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<ProjectMemberDto>>> GetProjectMembersAsync(int projectId, string userId, CancellationToken ct = default);
    Task<ServiceResult> AddMemberAsync(AddProjectMemberDto dto, string actorUserId, CancellationToken ct = default);
    Task<ServiceResult> UpdateMemberRoleAsync(UpdateMemberRoleDto dto, string actorUserId, CancellationToken ct = default);
    Task<ServiceResult> RemoveMemberAsync(int projectId, string targetUserId, string actorUserId, CancellationToken ct = default);
    Task<IReadOnlyList<TeamProjectGroupDto>> GetTeamOverviewAsync(string userId, CancellationToken ct = default);
}

public interface ITaskService
{
    Task<PagedResult<TaskListItemDto>> GetFilteredTasksAsync(string userId, TaskFilterCriteria criteria, CancellationToken ct = default);
    Task<ServiceResult<TaskDetailDto>> GetTaskDetailsAsync(int taskId, string userId, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateTaskAsync(CreateTaskDto dto, string actorUserId, CancellationToken ct = default);
    Task<ServiceResult> UpdateTaskAsync(UpdateTaskDto dto, string actorUserId, CancellationToken ct = default);
    Task<ServiceResult> UpdateTaskStatusAsync(int taskId, TaskItemStatus newStatus, string actorUserId, CancellationToken ct = default);
    Task<ServiceResult> DeleteTaskAsync(int taskId, string actorUserId, CancellationToken ct = default);
    Task<ServiceResult<TaskCommentDto>> AddCommentAsync(int taskId, string content, string actorUserId, CancellationToken ct = default);
    Task<ServiceResult> DeleteCommentAsync(int commentId, string actorUserId, CancellationToken ct = default);
    Task<ServiceResult<TaskAttachmentDto>> AddAttachmentAsync(int taskId, UploadedFilePayload file, string actorUserId, CancellationToken ct = default);
    Task<ServiceResult<FileDownloadDto>> GetAttachmentDownloadAsync(int attachmentId, string actorUserId, CancellationToken ct = default);
    Task<ServiceResult> DeleteAttachmentAsync(int attachmentId, string actorUserId, CancellationToken ct = default);
}

public interface IKanbanService
{
    Task<ServiceResult<KanbanBoardDto>> GetBoardAsync(string userId, int? projectId = null, CancellationToken ct = default);
    Task<ServiceResult<KanbanCardDto>> MoveTaskAsync(MoveKanbanTaskDto dto, string actorUserId, CancellationToken ct = default);
}

public interface IDashboardService
{
    Task<DashboardDto> GetDashboardAsync(string userId, CancellationToken ct = default);
}

public interface INotificationService
{
    Task<PagedResult<NotificationDto>> GetNotificationsPagedAsync(string userId, bool unreadOnly, int pageNumber = 1, int pageSize = 15, CancellationToken ct = default);
    Task<NotificationFeedDto> GetRecentFeedAsync(string userId, int count = 8, CancellationToken ct = default);
    Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default);
    Task CreateNotificationAsync(string userId, string title, string message, NotificationType type, int? relatedEntityId = null, string? actionUrl = null, CancellationToken ct = default);
    Task<ServiceResult> MarkAsReadAsync(int notificationId, string userId, CancellationToken ct = default);
    Task MarkAllAsReadAsync(string userId, CancellationToken ct = default);
    Task<int> GenerateApproachingDeadlineNotificationsForUserAsync(string userId, CancellationToken ct = default);
    Task<int> GenerateApproachingDeadlineNotificationsGlobalAsync(CancellationToken ct = default);
}

public interface IActivityLogService
{
    Task LogAsync(string userId, ActivityActionType actionType, string description, int? projectId = null, int? taskId = null, CancellationToken ct = default);
    Task<IReadOnlyList<ActivityLogDto>> GetRecentForUserAsync(string userId, int count = 15, CancellationToken ct = default);
    Task<IReadOnlyList<ActivityLogDto>> GetForProjectAsync(int projectId, int count = 25, CancellationToken ct = default);
    Task<IReadOnlyList<ActivityLogDto>> GetForTaskAsync(int taskId, int count = 25, CancellationToken ct = default);
}

public interface IUserService
{
    Task<ServiceResult<UserProfileDto>> GetProfileAsync(string userId, CancellationToken ct = default);
    Task<ServiceResult> UpdateProfileAsync(string userId, UpdateProfileDto dto, CancellationToken ct = default);
    Task<ServiceResult<string>> UpdateAvatarAsync(string userId, UploadedFilePayload file, CancellationToken ct = default);
    Task<ServiceResult> UpdateSettingsAsync(string userId, UpdateSettingsDto dto, CancellationToken ct = default);
}

public interface IFileStorageService
{
    Task<ServiceResult<string>> SaveTaskAttachmentAsync(UploadedFilePayload file, CancellationToken ct = default);
    Task<ServiceResult<string>> SaveProfileAvatarAsync(UploadedFilePayload file, CancellationToken ct = default);
    string ResolveAttachmentPhysicalPath(string storedRelativePath);
    void DeleteFileIfExists(string relativePath, bool isPublicWebRoot);
}
