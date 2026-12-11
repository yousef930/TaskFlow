using TaskFlow.Core.Common;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;

namespace TaskFlow.Core.Interfaces;

public interface ITaskRepository : IGenericRepository<TaskItem>
{
    Task<TaskItem?> GetWithDetailsAsync(int taskId, CancellationToken ct = default);
    Task<PagedResult<TaskItem>> GetFilteredTasksForUserAsync(string userId, TaskFilterCriteria criteria, CancellationToken ct = default);
    Task<IReadOnlyList<TaskItem>> GetTasksForKanbanAsync(string userId, int? projectId = null, CancellationToken ct = default);
    Task<IReadOnlyList<TaskItem>> GetUserAccessibleTasksAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<TaskItem>> GetUpcomingDeadlineTasksAsync(string userId, DateTime nowUtc, DateTime thresholdUtc, CancellationToken ct = default);
    Task<IReadOnlyList<TaskItem>> GetTasksWithApproachingDeadlinesGlobalAsync(DateTime nowUtc, DateTime maxThresholdUtc, CancellationToken ct = default);
    Task<int> GetNextOrderIndexAsync(int projectId, TaskItemStatus status, CancellationToken ct = default);
    Task<TaskComment?> GetCommentByIdAsync(int commentId, CancellationToken ct = default);
    Task AddCommentAsync(TaskComment comment, CancellationToken ct = default);
    void RemoveComment(TaskComment comment);
    Task<TaskAttachment?> GetAttachmentByIdAsync(int attachmentId, CancellationToken ct = default);
    Task AddAttachmentAsync(TaskAttachment attachment, CancellationToken ct = default);
    void RemoveAttachment(TaskAttachment attachment);
    Task ClearActivityLogTaskReferenceAsync(int taskId, CancellationToken ct = default);
}
