using TaskFlow.Core.Common;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;

namespace TaskFlow.Core.Interfaces;

public interface IProjectRepository : IGenericRepository<Project>
{
    Task<Project?> GetWithDetailsAsync(int projectId, CancellationToken ct = default);
    Task<Project?> GetWithMembersAsync(int projectId, CancellationToken ct = default);
    Task<PagedResult<Project>> GetUserProjectsPagedAsync(string userId, ProjectFilterCriteria criteria, CancellationToken ct = default);
    Task<IReadOnlyList<Project>> GetAllUserProjectsAsync(string userId, CancellationToken ct = default);
    Task<ProjectMember?> GetMemberAsync(int projectId, string userId, CancellationToken ct = default);
    Task<IReadOnlyList<ProjectMember>> GetProjectMembersAsync(int projectId, CancellationToken ct = default);
    Task<bool> IsUserMemberAsync(int projectId, string userId, CancellationToken ct = default);
    Task<ProjectRole?> GetUserRoleAsync(int projectId, string userId, CancellationToken ct = default);
    Task AddMemberAsync(ProjectMember member, CancellationToken ct = default);
    void RemoveMember(ProjectMember member);
    Task<IReadOnlyList<ProjectMember>> GetMembershipsAcrossUserProjectsAsync(string userId, CancellationToken ct = default);
}
