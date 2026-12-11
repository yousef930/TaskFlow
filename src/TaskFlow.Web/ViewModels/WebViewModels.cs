using System.ComponentModel.DataAnnotations;
using TaskFlow.Business.DTOs;
using TaskFlow.Core.Common;
using TaskFlow.Core.Enums;

namespace TaskFlow.Web.ViewModels;

public class RegisterViewModel
{
    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Full name must be between 2 and 100 characters.")]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email address is required.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [Display(Name = "Work Email")]
    public string Email { get; set; } = string.Empty;

    [StringLength(100)]
    [Display(Name = "Role / Job Title")]
    public string? JobTitle { get; set; }

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters long.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm your password.")]
    [DataType(DataType.Password)]
    [Compare("Password", ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class LoginViewModel
{
    [Required(ErrorMessage = "Email address is required.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Keep me signed in")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Current password is required.")]
    [DataType(DataType.Password)]
    [Display(Name = "Current Password")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "New password is required.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters long.")]
    [DataType(DataType.Password)]
    [Display(Name = "New Password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm your new password.")]
    [DataType(DataType.Password)]
    [Compare("NewPassword", ErrorMessage = "New passwords do not match.")]
    [Display(Name = "Confirm New Password")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}

public class ProjectIndexViewModel
{
    public PagedResult<ProjectListItemDto> Projects { get; set; } = new();
    public ProjectFilterCriteria Filter { get; set; } = new();
}

public class ProjectMembersViewModel
{
    public int ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public ProjectStatus ProjectStatus { get; set; }
    public bool CanManageMembers { get; set; }
    public ProjectRole CurrentUserRole { get; set; }
    public List<ProjectMemberDto> Members { get; set; } = new();
    public AddProjectMemberDto AddMember { get; set; } = new();
}

public class TaskIndexViewModel
{
    public PagedResult<TaskListItemDto> Tasks { get; set; } = new();
    public TaskFilterCriteria Filter { get; set; } = new();
    public List<ProjectSelectItemDto> Projects { get; set; } = new();
    public List<ProjectMemberDto> Assignees { get; set; } = new();
}

public class TaskFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Task title is required.")]
    [StringLength(200, MinimumLength = 2)]
    public string Title { get; set; } = string.Empty;

    [StringLength(4000)]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Please select a project.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a project.")]
    [Display(Name = "Project")]
    public int ProjectId { get; set; }

    [Display(Name = "Assignee")]
    public string? AssignedToId { get; set; }

    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public TaskItemStatus Status { get; set; } = TaskItemStatus.ToDo;

    [DataType(DataType.Date)]
    [Display(Name = "Start Date")]
    public DateTime? StartDate { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Due Date")]
    public DateTime? DueDate { get; set; }

    public List<ProjectSelectItemDto> AvailableProjects { get; set; } = new();
    public List<ProjectMemberDto> AvailableMembers { get; set; } = new();
}

public class NotificationIndexViewModel
{
    public PagedResult<NotificationDto> Notifications { get; set; } = new();
    public bool UnreadOnly { get; set; }
    public int UnreadCount { get; set; }
}

public class ProfilePageViewModel
{
    public UserProfileDto Profile { get; set; } = new();
    public UpdateProfileDto EditProfile { get; set; } = new();
    public ChangePasswordViewModel ChangePassword { get; set; } = new();
}

public class SettingsPageViewModel
{
    public UserProfileDto Profile { get; set; } = new();
    public UpdateSettingsDto Settings { get; set; } = new();
}

public class StatusCodeErrorViewModel
{
    public int StatusCode { get; set; }
    public string Title { get; set; } = "Something went wrong";
    public string Message { get; set; } = "An error occurred while processing your request.";
    public string? RequestId { get; set; }
}
