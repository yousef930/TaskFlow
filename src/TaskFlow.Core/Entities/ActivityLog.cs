using System.ComponentModel.DataAnnotations;
using TaskFlow.Core.Enums;

namespace TaskFlow.Core.Entities;

public class ActivityLog
{
    public int Id { get; set; }

    public int? ProjectId { get; set; }

    public int? TaskId { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    public ActivityActionType ActionType { get; set; }

    [Required]
    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Project? Project { get; set; }
    public TaskItem? Task { get; set; }
    public ApplicationUser User { get; set; } = null!;
}
