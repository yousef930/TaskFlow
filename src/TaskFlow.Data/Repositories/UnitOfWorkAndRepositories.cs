using Microsoft.EntityFrameworkCore;
using TaskFlow.Core.Common;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;
using TaskFlow.Core.Interfaces;
using TaskFlow.Data.Context;

namespace TaskFlow.Data.Repositories;

public class NotificationRepository : GenericRepository<Notification>, INotificationRepository
{
    public NotificationRepository(TaskFlowDbContext context) : base(context) { }

    public async Task<PagedResult<Notification>> GetUserNotificationsPagedAsync(string userId, bool unreadOnly, int pageNumber, int pageSize, CancellationToken ct = default)
    {
        var query = Context.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId);

        if (unreadOnly)
            query = query.Where(n => !n.IsRead);

        query = query.OrderByDescending(n => n.CreatedAt);

        var totalCount = await query.CountAsync(ct);
        var page = Math.Max(1, pageNumber);
        var size = Math.Clamp(pageSize, 1, 50);

        var items = await query
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        return new PagedResult<Notification>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        };
    }

    public async Task<IReadOnlyList<Notification>> GetRecentUserNotificationsAsync(string userId, int count = 10, CancellationToken ct = default)
    {
        return await Context.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(count)
            .ToListAsync(ct);
    }

    public async Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default)
    {
        return await Context.Notifications
            .CountAsync(n => n.UserId == userId && !n.IsRead, ct);
    }

    public async Task<bool> ExistsRecentNotificationAsync(string userId, NotificationType type, int relatedEntityId, TimeSpan window, CancellationToken ct = default)
    {
        var since = DateTime.UtcNow.Subtract(window);
        return await Context.Notifications.AnyAsync(n =>
            n.UserId == userId &&
            n.Type == type &&
            n.RelatedEntityId == relatedEntityId &&
            n.CreatedAt >= since, ct);
    }

    public async Task MarkAllAsReadAsync(string userId, CancellationToken ct = default)
    {
        var unread = await Context.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ToListAsync(ct);

        foreach (var item in unread)
        {
            item.IsRead = true;
        }
    }
}

public class ActivityLogRepository : GenericRepository<ActivityLog>, IActivityLogRepository
{
    public ActivityLogRepository(TaskFlowDbContext context) : base(context) { }

    public async Task<IReadOnlyList<ActivityLog>> GetRecentForUserAsync(string userId, int count = 15, CancellationToken ct = default)
    {
        var accessibleProjectIds = Context.ProjectMembers
            .Where(pm => pm.UserId == userId)
            .Select(pm => pm.ProjectId);

        return await Context.ActivityLogs
            .AsNoTracking()
            .Include(a => a.User)
            .Include(a => a.Project)
            .Include(a => a.Task)
            .Where(a => (a.ProjectId.HasValue && accessibleProjectIds.Contains(a.ProjectId.Value)) || a.UserId == userId)
            .OrderByDescending(a => a.CreatedAt)
            .Take(count)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ActivityLog>> GetForProjectAsync(int projectId, int count = 25, CancellationToken ct = default)
    {
        return await Context.ActivityLogs
            .AsNoTracking()
            .Include(a => a.User)
            .Include(a => a.Task)
            .Where(a => a.ProjectId == projectId)
            .OrderByDescending(a => a.CreatedAt)
            .Take(count)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ActivityLog>> GetForTaskAsync(int taskId, int count = 25, CancellationToken ct = default)
    {
        return await Context.ActivityLogs
            .AsNoTracking()
            .Include(a => a.User)
            .Where(a => a.TaskId == taskId)
            .OrderByDescending(a => a.CreatedAt)
            .Take(count)
            .ToListAsync(ct);
    }
}

public class UnitOfWork : IUnitOfWork
{
    private readonly TaskFlowDbContext _context;

    public UnitOfWork(TaskFlowDbContext context)
    {
        _context = context;
        Projects = new ProjectRepository(context);
        Tasks = new TaskRepository(context);
        Notifications = new NotificationRepository(context);
        ActivityLogs = new ActivityLogRepository(context);
    }

    public IProjectRepository Projects { get; }
    public ITaskRepository Tasks { get; }
    public INotificationRepository Notifications { get; }
    public IActivityLogRepository ActivityLogs { get; }

    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
        => await _context.SaveChangesAsync(ct);

    public void Dispose()
    {
        _context.Dispose();
        GC.SuppressFinalize(this);
    }
}
