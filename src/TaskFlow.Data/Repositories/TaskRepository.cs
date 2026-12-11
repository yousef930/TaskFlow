using Microsoft.EntityFrameworkCore;
using TaskFlow.Core.Common;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;
using TaskFlow.Core.Interfaces;
using TaskFlow.Data.Context;

namespace TaskFlow.Data.Repositories;

public class TaskRepository : GenericRepository<TaskItem>, ITaskRepository
{
    public TaskRepository(TaskFlowDbContext context) : base(context) { }

    public async Task<TaskItem?> GetWithDetailsAsync(int taskId, CancellationToken ct = default)
    {
        return await Context.Tasks
            .Include(t => t.Project)
                .ThenInclude(p => p.Members)
                    .ThenInclude(m => m.User)
            .Include(t => t.AssignedTo)
            .Include(t => t.CreatedBy)
            .Include(t => t.Comments.OrderByDescending(c => c.CreatedAt))
                .ThenInclude(c => c.User)
            .Include(t => t.Attachments.OrderByDescending(a => a.UploadedAt))
                .ThenInclude(a => a.UploadedBy)
            .AsSplitQuery()
            .FirstOrDefaultAsync(t => t.Id == taskId, ct);
    }

    public async Task<PagedResult<TaskItem>> GetFilteredTasksForUserAsync(string userId, TaskFilterCriteria criteria, CancellationToken ct = default)
    {
        var accessibleProjectIds = Context.ProjectMembers
            .Where(pm => pm.UserId == userId)
            .Select(pm => pm.ProjectId);

        var query = Context.Tasks
            .AsNoTracking()
            .Include(t => t.Project)
            .Include(t => t.AssignedTo)
            .Include(t => t.CreatedBy)
            .Include(t => t.Comments)
            .Include(t => t.Attachments)
            .AsSplitQuery()
            .Where(t => accessibleProjectIds.Contains(t.ProjectId));

        if (criteria.ProjectId.HasValue)
        {
            query = query.Where(t => t.ProjectId == criteria.ProjectId.Value);
        }

        if (!string.IsNullOrWhiteSpace(criteria.SearchTerm))
        {
            var term = criteria.SearchTerm.Trim().ToLower();
            query = query.Where(t =>
                t.Title.ToLower().Contains(term) ||
                (t.Description != null && t.Description.ToLower().Contains(term)) ||
                t.Project.Name.ToLower().Contains(term));
        }

        if (criteria.Status.HasValue)
        {
            query = query.Where(t => t.Status == criteria.Status.Value);
        }

        if (criteria.Priority.HasValue)
        {
            query = query.Where(t => t.Priority == criteria.Priority.Value);
        }

        if (!string.IsNullOrWhiteSpace(criteria.AssignedToId))
        {
            if (criteria.AssignedToId == "__unassigned__")
                query = query.Where(t => t.AssignedToId == null);
            else if (criteria.AssignedToId == "__me__")
                query = query.Where(t => t.AssignedToId == userId);
            else
                query = query.Where(t => t.AssignedToId == criteria.AssignedToId);
        }

        var now = DateTime.UtcNow;
        var todayStart = now.Date;
        var todayEnd = todayStart.AddDays(1);

        if (!string.IsNullOrWhiteSpace(criteria.DueDateFilter))
        {
            query = criteria.DueDateFilter.ToLowerInvariant() switch
            {
                "overdue" => query.Where(t => t.DueDate.HasValue && t.DueDate.Value < now && t.Status != TaskItemStatus.Done),
                "today" => query.Where(t => t.DueDate.HasValue && t.DueDate.Value >= todayStart && t.DueDate.Value < todayEnd),
                "week" => query.Where(t => t.DueDate.HasValue && t.DueDate.Value >= todayStart && t.DueDate.Value < todayStart.AddDays(7)),
                "upcoming" => query.Where(t => t.DueDate.HasValue && t.DueDate.Value >= now && t.Status != TaskItemStatus.Done),
                "nodate" => query.Where(t => !t.DueDate.HasValue),
                _ => query
            };
        }

        if (criteria.DueDateFrom.HasValue)
        {
            query = query.Where(t => t.DueDate.HasValue && t.DueDate.Value >= criteria.DueDateFrom.Value.Date);
        }

        if (criteria.DueDateTo.HasValue)
        {
            var end = criteria.DueDateTo.Value.Date.AddDays(1);
            query = query.Where(t => t.DueDate.HasValue && t.DueDate.Value < end);
        }

        query = criteria.SortBy switch
        {
            "created_asc" => query.OrderBy(t => t.CreatedAt),
            "due_asc" => query.OrderBy(t => t.DueDate == null).ThenBy(t => t.DueDate),
            "due_desc" => query.OrderBy(t => t.DueDate == null).ThenByDescending(t => t.DueDate),
            "priority_desc" => query.OrderByDescending(t => t.Priority).ThenBy(t => t.DueDate == null).ThenBy(t => t.DueDate),
            _ => query.OrderByDescending(t => t.CreatedAt)
        };

        var totalCount = await query.CountAsync(ct);
        var page = Math.Max(1, criteria.PageNumber);
        var pageSize = Math.Clamp(criteria.PageSize, 1, 50);

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedResult<TaskItem>
        {
            Items = items,
            PageNumber = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<IReadOnlyList<TaskItem>> GetTasksForKanbanAsync(string userId, int? projectId = null, CancellationToken ct = default)
    {
        var accessibleProjectIds = Context.ProjectMembers
            .Where(pm => pm.UserId == userId)
            .Select(pm => pm.ProjectId);

        var query = Context.Tasks
            .AsNoTracking()
            .Include(t => t.Project)
            .Include(t => t.AssignedTo)
            .Include(t => t.Comments)
            .Include(t => t.Attachments)
            .AsSplitQuery()
            .Where(t => accessibleProjectIds.Contains(t.ProjectId));

        if (projectId.HasValue)
        {
            query = query.Where(t => t.ProjectId == projectId.Value);
        }

        return await query
            .OrderBy(t => t.Status)
            .ThenBy(t => t.OrderIndex)
            .ThenByDescending(t => t.Priority)
            .ThenBy(t => t.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TaskItem>> GetUserAccessibleTasksAsync(string userId, CancellationToken ct = default)
    {
        var accessibleProjectIds = Context.ProjectMembers
            .Where(pm => pm.UserId == userId)
            .Select(pm => pm.ProjectId);

        return await Context.Tasks
            .AsNoTracking()
            .Include(t => t.Project)
            .Include(t => t.AssignedTo)
            .Where(t => accessibleProjectIds.Contains(t.ProjectId))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TaskItem>> GetUpcomingDeadlineTasksAsync(string userId, DateTime nowUtc, DateTime thresholdUtc, CancellationToken ct = default)
    {
        return await Context.Tasks
            .AsNoTracking()
            .Include(t => t.Project)
            .Where(t =>
                t.AssignedToId == userId &&
                t.Status != TaskItemStatus.Done &&
                t.DueDate.HasValue &&
                t.DueDate.Value >= nowUtc &&
                t.DueDate.Value <= thresholdUtc)
            .OrderBy(t => t.DueDate)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TaskItem>> GetTasksWithApproachingDeadlinesGlobalAsync(DateTime nowUtc, DateTime maxThresholdUtc, CancellationToken ct = default)
    {
        return await Context.Tasks
            .AsNoTracking()
            .Include(t => t.Project)
            .Include(t => t.AssignedTo)
            .Where(t =>
                t.AssignedToId != null &&
                t.Status != TaskItemStatus.Done &&
                t.DueDate.HasValue &&
                t.DueDate.Value >= nowUtc &&
                t.DueDate.Value <= maxThresholdUtc)
            .ToListAsync(ct);
    }

    public async Task<int> GetNextOrderIndexAsync(int projectId, TaskItemStatus status, CancellationToken ct = default)
    {
        var max = await Context.Tasks
            .Where(t => t.ProjectId == projectId && t.Status == status)
            .Select(t => (int?)t.OrderIndex)
            .MaxAsync(ct);
        return (max ?? -1) + 1;
    }

    public async Task<TaskComment?> GetCommentByIdAsync(int commentId, CancellationToken ct = default)
    {
        return await Context.TaskComments
            .Include(c => c.Task)
            .Include(c => c.User)
            .FirstOrDefaultAsync(c => c.Id == commentId, ct);
    }

    public async Task AddCommentAsync(TaskComment comment, CancellationToken ct = default)
        => await Context.TaskComments.AddAsync(comment, ct);

    public void RemoveComment(TaskComment comment)
        => Context.TaskComments.Remove(comment);

    public async Task<TaskAttachment?> GetAttachmentByIdAsync(int attachmentId, CancellationToken ct = default)
    {
        return await Context.TaskAttachments
            .Include(a => a.Task)
            .Include(a => a.UploadedBy)
            .FirstOrDefaultAsync(a => a.Id == attachmentId, ct);
    }

    public async Task AddAttachmentAsync(TaskAttachment attachment, CancellationToken ct = default)
        => await Context.TaskAttachments.AddAsync(attachment, ct);

    public void RemoveAttachment(TaskAttachment attachment)
        => Context.TaskAttachments.Remove(attachment);

    public async Task ClearActivityLogTaskReferenceAsync(int taskId, CancellationToken ct = default)
    {
        var logs = await Context.ActivityLogs
            .Where(a => a.TaskId == taskId)
            .ToListAsync(ct);
        foreach (var log in logs)
        {
            log.TaskId = null;
        }
    }
}
