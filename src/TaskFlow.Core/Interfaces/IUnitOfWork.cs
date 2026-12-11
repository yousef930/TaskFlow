using TaskFlow.Core.Common;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;

namespace TaskFlow.Core.Interfaces;

public interface INotificationRepository : IGenericRepository<Notification>
{
    Task<PagedResult<Notification>> GetUserNotificationsPagedAsync(string userId, bool unreadOnly, int pageNumber, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<Notification>> GetRecentUserNotificationsAsync(string userId, int count = 10, CancellationToken ct = default);
    Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default);
    Task<bool> ExistsRecentNotificationAsync(string userId, NotificationType type, int relatedEntityId, TimeSpan window, CancellationToken ct = default);
    Task MarkAllAsReadAsync(string userId, CancellationToken ct = default);
}

public interface IActivityLogRepository : IGenericRepository<ActivityLog>
{
    Task<IReadOnlyList<ActivityLog>> GetRecentForUserAsync(string userId, int count = 15, CancellationToken ct = default);
    Task<IReadOnlyList<ActivityLog>> GetForProjectAsync(int projectId, int count = 25, CancellationToken ct = default);
    Task<IReadOnlyList<ActivityLog>> GetForTaskAsync(int taskId, int count = 25, CancellationToken ct = default);
}

public interface IUnitOfWork : IDisposable
{
    IProjectRepository Projects { get; }
    ITaskRepository Tasks { get; }
    INotificationRepository Notifications { get; }
    IActivityLogRepository ActivityLogs { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
