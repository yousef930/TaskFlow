using TaskFlow.Core.Enums;

namespace TaskFlow.Core.Common;

public class ProjectFilterCriteria
{
    public string? SearchTerm { get; set; }
    public ProjectStatus? Status { get; set; }
    public string SortBy { get; set; } = "newest";
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 9;
}

public class TaskFilterCriteria
{
    public int? ProjectId { get; set; }
    public string? SearchTerm { get; set; }
    public TaskItemStatus? Status { get; set; }
    public TaskPriority? Priority { get; set; }
    public string? AssignedToId { get; set; }
    public string? DueDateFilter { get; set; } // overdue, today, week, upcoming, nodate
    public DateTime? DueDateFrom { get; set; }
    public DateTime? DueDateTo { get; set; }
    public string SortBy { get; set; } = "created_desc"; // created_desc, created_asc, due_asc, due_desc, priority_desc
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 12;
}
