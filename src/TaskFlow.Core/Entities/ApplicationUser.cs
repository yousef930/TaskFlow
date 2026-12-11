using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace TaskFlow.Core.Entities;

public class ApplicationUser : IdentityUser
{
    [Required]
    [MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? ProfileImage { get; set; }

    [MaxLength(100)]
    public string? JobTitle { get; set; }

    [MaxLength(500)]
    public string? Bio { get; set; }

    [MaxLength(20)]
    public string PreferredTheme { get; set; } = "light";

    public bool EmailNotificationsEnabled { get; set; } = true;

    [Range(1, 168)]
    public int DeadlineReminderHours { get; set; } = 48;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public ICollection<Project> OwnedProjects { get; set; } = new List<Project>();
    public ICollection<ProjectMember> ProjectMemberships { get; set; } = new List<ProjectMember>();
    public ICollection<TaskItem> AssignedTasks { get; set; } = new List<TaskItem>();
    public ICollection<TaskItem> CreatedTasks { get; set; } = new List<TaskItem>();
    public ICollection<TaskComment> TaskComments { get; set; } = new List<TaskComment>();
    public ICollection<TaskAttachment> UploadedAttachments { get; set; } = new List<TaskAttachment>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
    public ICollection<ActivityLog> ActivityLogs { get; set; } = new List<ActivityLog>();
}
