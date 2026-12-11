using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Core.Entities;

public class TaskAttachment
{
    public int Id { get; set; }

    public int TaskId { get; set; }

    [Required]
    [MaxLength(255)]
    public string FileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string FilePath { get; set; } = string.Empty;

    [MaxLength(100)]
    public string ContentType { get; set; } = "application/octet-stream";

    public long FileSizeBytes { get; set; }

    [Required]
    public string UploadedById { get; set; } = string.Empty;

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public TaskItem Task { get; set; } = null!;
    public ApplicationUser UploadedBy { get; set; } = null!;
}
