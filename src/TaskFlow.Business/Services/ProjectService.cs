using Microsoft.AspNetCore.Identity;
using TaskFlow.Business.DTOs;
using TaskFlow.Business.Interfaces;
using TaskFlow.Business.Validation;
using TaskFlow.Core.Common;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;
using TaskFlow.Core.Interfaces;

namespace TaskFlow.Business.Services;

public class ProjectService : IProjectService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly INotificationService _notificationService;
    private readonly IActivityLogService _activityLogService;
    private readonly IFileStorageService _fileStorageService;

    public ProjectService(
        IUnitOfWork unitOfWork,
        UserManager<ApplicationUser> userManager,
        INotificationService notificationService,
        IActivityLogService activityLogService,
        IFileStorageService fileStorageService)
    {
        _unitOfWork = unitOfWork;
        _userManager = userManager;
        _notificationService = notificationService;
        _activityLogService = activityLogService;
        _fileStorageService = fileStorageService;
    }

    public async Task<PagedResult<ProjectListItemDto>> GetUserProjectsAsync(string userId, ProjectFilterCriteria criteria, CancellationToken ct = default)
    {
        var paged = await _unitOfWork.Projects.GetUserProjectsPagedAsync(userId, criteria, ct);

        return new PagedResult<ProjectListItemDto>
        {
            Items = paged.Items.Select(p => MapToListItem(p, userId)).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount
        };
    }

    public async Task<IReadOnlyList<ProjectSelectItemDto>> GetUserProjectSelectListAsync(string userId, CancellationToken ct = default)
    {
        var projects = await _unitOfWork.Projects.GetAllUserProjectsAsync(userId, ct);
        return projects.Select(p => new ProjectSelectItemDto
        {
            Id = p.Id,
            Name = p.Name,
            UserRole = p.Members.FirstOrDefault(m => m.UserId == userId)?.Role
                       ?? (p.OwnerId == userId ? ProjectRole.Owner : ProjectRole.Member)
        }).ToList();
    }

    public async Task<ServiceResult<ProjectDetailDto>> GetProjectDetailsAsync(int projectId, string userId, CancellationToken ct = default)
    {
        var project = await _unitOfWork.Projects.GetWithDetailsAsync(projectId, ct);
        if (project is null)
            return ServiceResult<ProjectDetailDto>.NotFound("Project not found.");

        var member = project.Members.FirstOrDefault(m => m.UserId == userId);
        if (member is null && project.OwnerId != userId)
            return ServiceResult<ProjectDetailDto>.Forbidden("You do not have access to this project.");

        var role = member?.Role ?? ProjectRole.Owner;
        var activities = await _activityLogService.GetForProjectAsync(projectId, 20, ct);
        var now = DateTime.UtcNow;

        var taskCountsByUser = project.Tasks
            .Where(t => !string.IsNullOrEmpty(t.AssignedToId))
            .GroupBy(t => t.AssignedToId!)
            .ToDictionary(g => g.Key, g => g.Count());

        var dto = new ProjectDetailDto
        {
            Id = project.Id,
            Name = project.Name,
            Description = project.Description,
            StartDate = project.StartDate,
            EndDate = project.EndDate,
            Status = project.Status,
            OwnerId = project.OwnerId,
            OwnerName = project.Owner.FullName,
            CurrentUserRole = role,
            MemberCount = project.Members.Count,
            TotalTasks = project.Tasks.Count,
            CompletedTasks = project.Tasks.Count(t => t.Status == TaskItemStatus.Done),
            OverdueTasksCount = project.Tasks.Count(t => t.DueDate.HasValue && t.DueDate.Value < now && t.Status != TaskItemStatus.Done),
            CreatedAt = project.CreatedAt,
            UpdatedAt = project.UpdatedAt,
            CanEdit = role is ProjectRole.Owner or ProjectRole.Admin,
            CanDelete = role == ProjectRole.Owner,
            CanManageMembers = role is ProjectRole.Owner or ProjectRole.Admin,
            Members = project.Members
                .OrderByDescending(m => m.Role)
                .ThenBy(m => m.User.FullName)
                .Select(m => MapMember(m, project.Name, role, taskCountsByUser.GetValueOrDefault(m.UserId, 0)))
                .ToList(),
            Tasks = project.Tasks
                .OrderBy(t => t.Status)
                .ThenByDescending(t => t.Priority)
                .ThenBy(t => t.DueDate ?? DateTime.MaxValue)
                .Select(t => new TaskListItemDto
                {
                    Id = t.Id,
                    Title = t.Title,
                    Description = t.Description,
                    ProjectId = project.Id,
                    ProjectName = project.Name,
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
                    CreatedAt = t.CreatedAt,
                    UpdatedAt = t.UpdatedAt
                })
                .ToList(),
            RecentActivities = activities.ToList()
        };

        return ServiceResult<ProjectDetailDto>.Success(dto);
    }

    public async Task<ServiceResult<int>> CreateProjectAsync(CreateProjectDto dto, string ownerId, CancellationToken ct = default)
    {
        var validation = DomainValidator.ValidateProjectInput(dto);
        if (!validation.Succeeded)
            return ServiceResult<int>.Failure(validation.ErrorMessage!);

        var now = DateTime.UtcNow;
        var project = new Project
        {
            Name = dto.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            Status = dto.Status,
            OwnerId = ownerId,
            CreatedAt = now,
            UpdatedAt = now
        };

        project.Members.Add(new ProjectMember
        {
            UserId = ownerId,
            Role = ProjectRole.Owner,
            JoinedAt = now
        });

        await _unitOfWork.Projects.AddAsync(project, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        await _activityLogService.LogAsync(
            ownerId,
            ActivityActionType.ProjectCreated,
            $"Created project \"{project.Name}\".",
            projectId: project.Id,
            ct: ct);

        return ServiceResult<int>.Success(project.Id);
    }

    public async Task<ServiceResult> UpdateProjectAsync(UpdateProjectDto dto, string userId, CancellationToken ct = default)
    {
        var validation = DomainValidator.ValidateProjectInput(dto);
        if (!validation.Succeeded)
            return validation;

        var project = await _unitOfWork.Projects.GetByIdAsync(dto.Id, ct);
        if (project is null)
            return ServiceResult.NotFound("Project not found.");

        var role = await _unitOfWork.Projects.GetUserRoleAsync(dto.Id, userId, ct);
        if (role is not (ProjectRole.Owner or ProjectRole.Admin))
            return ServiceResult.Forbidden("Only project Owners and Admins can edit project settings.");

        project.Name = dto.Name.Trim();
        project.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        project.StartDate = dto.StartDate;
        project.EndDate = dto.EndDate;
        project.Status = dto.Status;
        project.UpdatedAt = DateTime.UtcNow;

        _unitOfWork.Projects.Update(project);
        await _unitOfWork.SaveChangesAsync(ct);

        await _activityLogService.LogAsync(
            userId,
            ActivityActionType.ProjectUpdated,
            $"Updated project \"{project.Name}\" (Status: {project.Status.GetDisplayName()}).",
            projectId: project.Id,
            ct: ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult> DeleteProjectAsync(int projectId, string userId, CancellationToken ct = default)
    {
        var project = await _unitOfWork.Projects.GetWithDetailsAsync(projectId, ct);
        if (project is null)
            return ServiceResult.NotFound("Project not found.");

        var role = await _unitOfWork.Projects.GetUserRoleAsync(projectId, userId, ct);
        if (role != ProjectRole.Owner && project.OwnerId != userId)
            return ServiceResult.Forbidden("Only the project Owner can delete a project.");

        // Clean up any physical task attachments before cascading delete
        foreach (var task in project.Tasks)
        {
            var detailedTask = await _unitOfWork.Tasks.GetWithDetailsAsync(task.Id, ct);
            if (detailedTask is not null)
            {
                foreach (var attachment in detailedTask.Attachments)
                {
                    _fileStorageService.DeleteFileIfExists(attachment.FilePath, isPublicWebRoot: false);
                }
            }
        }

        _unitOfWork.Projects.Remove(project);
        await _unitOfWork.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult<IReadOnlyList<ProjectMemberDto>>> GetProjectMembersAsync(int projectId, string userId, CancellationToken ct = default)
    {
        var project = await _unitOfWork.Projects.GetWithDetailsAsync(projectId, ct);
        if (project is null)
            return ServiceResult<IReadOnlyList<ProjectMemberDto>>.NotFound("Project not found.");

        var actorRole = project.Members.FirstOrDefault(m => m.UserId == userId)?.Role;
        if (actorRole is null)
            return ServiceResult<IReadOnlyList<ProjectMemberDto>>.Forbidden("You do not have access to this project.");

        var taskCountsByUser = project.Tasks
            .Where(t => !string.IsNullOrEmpty(t.AssignedToId))
            .GroupBy(t => t.AssignedToId!)
            .ToDictionary(g => g.Key, g => g.Count());

        var members = project.Members
            .OrderByDescending(m => m.Role)
            .ThenBy(m => m.User.FullName)
            .Select(m => MapMember(m, project.Name, actorRole.Value, taskCountsByUser.GetValueOrDefault(m.UserId, 0)))
            .ToList();

        return ServiceResult<IReadOnlyList<ProjectMemberDto>>.Success(members);
    }

    public async Task<ServiceResult> AddMemberAsync(AddProjectMemberDto dto, string actorUserId, CancellationToken ct = default)
    {
        var project = await _unitOfWork.Projects.GetWithMembersAsync(dto.ProjectId, ct);
        if (project is null)
            return ServiceResult.NotFound("Project not found.");

        var actorRole = project.Members.FirstOrDefault(m => m.UserId == actorUserId)?.Role;
        if (actorRole is not (ProjectRole.Owner or ProjectRole.Admin))
            return ServiceResult.Forbidden("Only project Owners and Admins can add team members.");

        if (dto.Role == ProjectRole.Owner)
            return ServiceResult.Failure("You cannot assign the Owner role to another member.");

        var normalizedEmail = dto.Email?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedEmail))
            return ServiceResult.Failure("Please provide a valid user email address.");

        var targetUser = await _userManager.FindByEmailAsync(normalizedEmail);
        if (targetUser is null)
            return ServiceResult.Failure($"No registered TaskFlow user was found with email \"{normalizedEmail}\".");

        if (project.Members.Any(m => m.UserId == targetUser.Id))
            return ServiceResult.Failure($"{targetUser.FullName} is already a member of this project.");

        var member = new ProjectMember
        {
            ProjectId = project.Id,
            UserId = targetUser.Id,
            Role = dto.Role,
            JoinedAt = DateTime.UtcNow
        };

        await _unitOfWork.Projects.AddMemberAsync(member, ct);
        project.UpdatedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        await _activityLogService.LogAsync(
            actorUserId,
            ActivityActionType.MemberAdded,
            $"Added {targetUser.FullName} to \"{project.Name}\" as {dto.Role.GetDisplayName()}.",
            projectId: project.Id,
            ct: ct);

        if (targetUser.Id != actorUserId)
        {
            await _notificationService.CreateNotificationAsync(
                targetUser.Id,
                "Added to Project",
                $"You were added to project \"{project.Name}\" as {dto.Role.GetDisplayName()}.",
                NotificationType.ProjectMembership,
                relatedEntityId: project.Id,
                actionUrl: $"/Projects/Details/{project.Id}",
                ct: ct);
        }

        return ServiceResult.Success();
    }

    public async Task<ServiceResult> UpdateMemberRoleAsync(UpdateMemberRoleDto dto, string actorUserId, CancellationToken ct = default)
    {
        var project = await _unitOfWork.Projects.GetWithMembersAsync(dto.ProjectId, ct);
        if (project is null)
            return ServiceResult.NotFound("Project not found.");

        var actorRole = project.Members.FirstOrDefault(m => m.UserId == actorUserId)?.Role;
        if (actorRole is not (ProjectRole.Owner or ProjectRole.Admin))
            return ServiceResult.Forbidden("Only project Owners and Admins can change member roles.");

        if (dto.Role == ProjectRole.Owner)
            return ServiceResult.Failure("Ownership cannot be assigned through role update.");

        var targetMember = project.Members.FirstOrDefault(m => m.UserId == dto.UserId);
        if (targetMember is null)
            return ServiceResult.NotFound("Project member not found.");

        if (targetMember.Role == ProjectRole.Owner)
            return ServiceResult.Failure("The project Owner's role cannot be changed.");

        if (actorRole == ProjectRole.Admin && targetMember.Role == ProjectRole.Admin)
            return ServiceResult.Forbidden("Only the project Owner can modify another Admin's role.");

        var previousRole = targetMember.Role;
        targetMember.Role = dto.Role;
        project.UpdatedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        await _activityLogService.LogAsync(
            actorUserId,
            ActivityActionType.MemberRoleChanged,
            $"Changed {targetMember.User.FullName}'s role from {previousRole.GetDisplayName()} to {dto.Role.GetDisplayName()}.",
            projectId: project.Id,
            ct: ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult> RemoveMemberAsync(int projectId, string targetUserId, string actorUserId, CancellationToken ct = default)
    {
        var project = await _unitOfWork.Projects.GetWithDetailsAsync(projectId, ct);
        if (project is null)
            return ServiceResult.NotFound("Project not found.");

        var actorRole = project.Members.FirstOrDefault(m => m.UserId == actorUserId)?.Role;
        if (actorRole is not (ProjectRole.Owner or ProjectRole.Admin))
            return ServiceResult.Forbidden("Only project Owners and Admins can remove members.");

        var targetMember = project.Members.FirstOrDefault(m => m.UserId == targetUserId);
        if (targetMember is null)
            return ServiceResult.NotFound("Member not found in this project.");

        if (targetMember.Role == ProjectRole.Owner)
            return ServiceResult.Failure("The project Owner cannot be removed from the project.");

        if (actorRole == ProjectRole.Admin && targetMember.Role == ProjectRole.Admin)
            return ServiceResult.Forbidden("Only the project Owner can remove an Admin.");

        // Unassign tasks in this project that were assigned to the removed member
        foreach (var task in project.Tasks.Where(t => t.AssignedToId == targetUserId))
        {
            task.AssignedToId = null;
            task.UpdatedAt = DateTime.UtcNow;
        }

        var removedName = targetMember.User.FullName;
        _unitOfWork.Projects.RemoveMember(targetMember);
        project.UpdatedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        await _activityLogService.LogAsync(
            actorUserId,
            ActivityActionType.MemberRemoved,
            $"Removed {removedName} from project \"{project.Name}\".",
            projectId: project.Id,
            ct: ct);

        return ServiceResult.Success();
    }

    public async Task<IReadOnlyList<TeamProjectGroupDto>> GetTeamOverviewAsync(string userId, CancellationToken ct = default)
    {
        var projects = await _unitOfWork.Projects.GetAllUserProjectsAsync(userId, ct);

        return projects.Select(p =>
        {
            var myRole = p.Members.FirstOrDefault(m => m.UserId == userId)?.Role ?? ProjectRole.Member;
            var taskCounts = p.Tasks
                .Where(t => !string.IsNullOrEmpty(t.AssignedToId))
                .GroupBy(t => t.AssignedToId!)
                .ToDictionary(g => g.Key, g => g.Count());

            return new TeamProjectGroupDto
            {
                ProjectId = p.Id,
                ProjectName = p.Name,
                ProjectStatus = p.Status,
                CurrentUserRole = myRole,
                Members = p.Members
                    .OrderByDescending(m => m.Role)
                    .ThenBy(m => m.User.FullName)
                    .Select(m => MapMember(m, p.Name, myRole, taskCounts.GetValueOrDefault(m.UserId, 0)))
                    .ToList()
            };
        }).ToList();
    }

    private static ProjectListItemDto MapToListItem(Project project, string userId)
    {
        var role = project.Members.FirstOrDefault(m => m.UserId == userId)?.Role
                   ?? (project.OwnerId == userId ? ProjectRole.Owner : ProjectRole.Member);

        return new ProjectListItemDto
        {
            Id = project.Id,
            Name = project.Name,
            Description = project.Description,
            StartDate = project.StartDate,
            EndDate = project.EndDate,
            Status = project.Status,
            OwnerId = project.OwnerId,
            OwnerName = project.Owner?.FullName ?? string.Empty,
            CurrentUserRole = role,
            MemberCount = project.Members.Count,
            TotalTasks = project.Tasks.Count,
            CompletedTasks = project.Tasks.Count(t => t.Status == TaskItemStatus.Done),
            CreatedAt = project.CreatedAt,
            UpdatedAt = project.UpdatedAt
        };
    }

    private static ProjectMemberDto MapMember(ProjectMember member, string projectName, ProjectRole actorRole, int assignedTasks)
    {
        var isOwner = member.Role == ProjectRole.Owner;
        var canModify = !isOwner && (actorRole == ProjectRole.Owner || (actorRole == ProjectRole.Admin && member.Role == ProjectRole.Member));

        return new ProjectMemberDto
        {
            Id = member.Id,
            ProjectId = member.ProjectId,
            ProjectName = projectName,
            UserId = member.UserId,
            FullName = member.User.FullName,
            Email = member.User.Email ?? string.Empty,
            JobTitle = member.User.JobTitle,
            ProfileImage = member.User.ProfileImage,
            Role = member.Role,
            JoinedAt = member.JoinedAt,
            AssignedTaskCount = assignedTasks,
            CanChangeRole = canModify,
            CanRemove = canModify
        };
    }
}
