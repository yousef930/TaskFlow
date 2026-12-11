using System.ComponentModel.DataAnnotations;
using TaskFlow.Core.Enums;

namespace TaskFlow.Business.DTOs;

public class ProjectListItemDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public ProjectStatus Status { get; set; }
    public string OwnerId { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public ProjectRole CurrentUserRole { get; set; }
    public int MemberCount { get; set; }
    public int TotalTasks { get; set; }
    public int CompletedTasks { get; set; }
    public int ProgressPercent => TotalTasks == 0 ? 0 : (int)Math.Round((double)CompletedTasks * 100 / TotalTasks);
    public bool IsOverdue => EndDate.HasValue && EndDate.Value.Date < DateTime.UtcNow.Date && Status != ProjectStatus.Completed;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class ProjectDetailDto : ProjectListItemDto
{
    public int OverdueTasksCount { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanManageMembers { get; set; }
    public List<ProjectMemberDto> Members { get; set; } = new();
    public List<TaskListItemDto> Tasks { get; set; } = new();
    public List<ActivityLogDto> RecentActivities { get; set; } = new();
}

public class ProjectMemberDto
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? JobTitle { get; set; }
    public string? ProfileImage { get; set; }
    public ProjectRole Role { get; set; }
    public DateTime JoinedAt { get; set; }
    public int AssignedTaskCount { get; set; }
    public bool CanChangeRole { get; set; }
    public bool CanRemove { get; set; }
}

public class CreateProjectDto
{
    [Required(ErrorMessage = "Project name is required.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Project name must be between 2 and 150 characters.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(2000, ErrorMessage = "Description cannot exceed 2000 characters.")]
    public string? Description { get; set; }

    [DataType(DataType.Date)]
    public DateTime? StartDate { get; set; }

    [DataType(DataType.Date)]
    public DateTime? EndDate { get; set; }

    public ProjectStatus Status { get; set; } = ProjectStatus.Planning;
}

public class UpdateProjectDto : CreateProjectDto
{
    public int Id { get; set; }
}

public class AddProjectMemberDto
{
    public int ProjectId { get; set; }

    [Required(ErrorMessage = "Member email is required.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    public ProjectRole Role { get; set; } = ProjectRole.Member;
}

public class UpdateMemberRoleDto
{
    public int ProjectId { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    public ProjectRole Role { get; set; }
}

public class ProjectSelectItemDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public ProjectRole UserRole { get; set; }
}

public class TeamProjectGroupDto
{
    public int ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public ProjectStatus ProjectStatus { get; set; }
    public ProjectRole CurrentUserRole { get; set; }
    public bool CanManageMembers => CurrentUserRole is ProjectRole.Owner or ProjectRole.Admin;
    public List<ProjectMemberDto> Members { get; set; } = new();
}
