using Microsoft.EntityFrameworkCore;
using TaskFlow.Core.Common;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;
using TaskFlow.Core.Interfaces;
using TaskFlow.Data.Context;

namespace TaskFlow.Data.Repositories;

public class ProjectRepository : GenericRepository<Project>, IProjectRepository
{
    public ProjectRepository(TaskFlowDbContext context) : base(context) { }

    public async Task<Project?> GetWithDetailsAsync(int projectId, CancellationToken ct = default)
    {
        return await Context.Projects
            .Include(p => p.Owner)
            .Include(p => p.Members)
                .ThenInclude(m => m.User)
            .Include(p => p.Tasks)
                .ThenInclude(t => t.AssignedTo)
            .Include(p => p.Tasks)
                .ThenInclude(t => t.CreatedBy)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == projectId, ct);
    }

    public async Task<Project?> GetWithMembersAsync(int projectId, CancellationToken ct = default)
    {
        return await Context.Projects
            .Include(p => p.Owner)
            .Include(p => p.Members)
                .ThenInclude(m => m.User)
            .FirstOrDefaultAsync(p => p.Id == projectId, ct);
    }

    public async Task<PagedResult<Project>> GetUserProjectsPagedAsync(string userId, ProjectFilterCriteria criteria, CancellationToken ct = default)
    {
        var query = Context.Projects
            .AsNoTracking()
            .Include(p => p.Owner)
            .Include(p => p.Members)
                .ThenInclude(m => m.User)
            .Include(p => p.Tasks)
            .AsSplitQuery()
            .Where(p => p.OwnerId == userId || p.Members.Any(m => m.UserId == userId));

        if (!string.IsNullOrWhiteSpace(criteria.SearchTerm))
        {
            var term = criteria.SearchTerm.Trim().ToLower();
            query = query.Where(p =>
                p.Name.ToLower().Contains(term) ||
                (p.Description != null && p.Description.ToLower().Contains(term)));
        }

        if (criteria.Status.HasValue)
        {
            query = query.Where(p => p.Status == criteria.Status.Value);
        }

        query = criteria.SortBy switch
        {
            "name_asc" => query.OrderBy(p => p.Name),
            "name_desc" => query.OrderByDescending(p => p.Name),
            "oldest" => query.OrderBy(p => p.CreatedAt),
            "deadline" => query.OrderBy(p => p.EndDate == null).ThenBy(p => p.EndDate),
            _ => query.OrderByDescending(p => p.CreatedAt)
        };

        var totalCount = await query.CountAsync(ct);
        var page = Math.Max(1, criteria.PageNumber);
        var pageSize = Math.Clamp(criteria.PageSize, 1, 50);

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedResult<Project>
        {
            Items = items,
            PageNumber = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<IReadOnlyList<Project>> GetAllUserProjectsAsync(string userId, CancellationToken ct = default)
    {
        return await Context.Projects
            .AsNoTracking()
            .Include(p => p.Owner)
            .Include(p => p.Members)
                .ThenInclude(m => m.User)
            .Include(p => p.Tasks)
            .AsSplitQuery()
            .Where(p => p.OwnerId == userId || p.Members.Any(m => m.UserId == userId))
            .OrderByDescending(p => p.UpdatedAt)
            .ToListAsync(ct);
    }

    public async Task<ProjectMember?> GetMemberAsync(int projectId, string userId, CancellationToken ct = default)
    {
        return await Context.ProjectMembers
            .Include(m => m.User)
            .Include(m => m.Project)
            .FirstOrDefaultAsync(m => m.ProjectId == projectId && m.UserId == userId, ct);
    }

    public async Task<IReadOnlyList<ProjectMember>> GetProjectMembersAsync(int projectId, CancellationToken ct = default)
    {
        return await Context.ProjectMembers
            .AsNoTracking()
            .Include(m => m.User)
            .Where(m => m.ProjectId == projectId)
            .OrderByDescending(m => m.Role)
            .ThenBy(m => m.User.FullName)
            .ToListAsync(ct);
    }

    public async Task<bool> IsUserMemberAsync(int projectId, string userId, CancellationToken ct = default)
    {
        return await Context.ProjectMembers
            .AnyAsync(m => m.ProjectId == projectId && m.UserId == userId, ct);
    }

    public async Task<ProjectRole?> GetUserRoleAsync(int projectId, string userId, CancellationToken ct = default)
    {
        var member = await Context.ProjectMembers
            .AsNoTracking()
            .Where(m => m.ProjectId == projectId && m.UserId == userId)
            .Select(m => (ProjectRole?)m.Role)
            .FirstOrDefaultAsync(ct);
        return member;
    }

    public async Task AddMemberAsync(ProjectMember member, CancellationToken ct = default)
        => await Context.ProjectMembers.AddAsync(member, ct);

    public void RemoveMember(ProjectMember member)
        => Context.ProjectMembers.Remove(member);

    public async Task<IReadOnlyList<ProjectMember>> GetMembershipsAcrossUserProjectsAsync(string userId, CancellationToken ct = default)
    {
        var userProjectIds = await Context.ProjectMembers
            .Where(pm => pm.UserId == userId)
            .Select(pm => pm.ProjectId)
            .Distinct()
            .ToListAsync(ct);

        if (userProjectIds.Count == 0)
            return Array.Empty<ProjectMember>();

        return await Context.ProjectMembers
            .AsNoTracking()
            .Include(pm => pm.User)
            .Include(pm => pm.Project)
            .Where(pm => userProjectIds.Contains(pm.ProjectId))
            .OrderBy(pm => pm.Project.Name)
            .ThenByDescending(pm => pm.Role)
            .ThenBy(pm => pm.User.FullName)
            .ToListAsync(ct);
    }
}
