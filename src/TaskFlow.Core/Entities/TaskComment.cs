using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Core.Entities;

public class TaskComment
{
    public int Id { get; set; }

    public int TaskId { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [MaxLength(2000)]
    public string Content { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public TaskItem Task { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
}
