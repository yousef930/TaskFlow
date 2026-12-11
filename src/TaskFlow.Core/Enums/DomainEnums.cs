using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Core.Enums;

public enum ProjectStatus
{
    [Display(Name = "Planning")]
    Planning = 0,

    [Display(Name = "Active")]
    Active = 1,

    [Display(Name = "On Hold")]
    OnHold = 2,

    [Display(Name = "Completed")]
    Completed = 3
}

public enum ProjectRole
{
    [Display(Name = "Member")]
    Member = 0,

    [Display(Name = "Admin")]
    Admin = 1,

    [Display(Name = "Owner")]
    Owner = 2
}

public enum TaskPriority
{
    [Display(Name = "Low")]
    Low = 0,

    [Display(Name = "Medium")]
    Medium = 1,

    [Display(Name = "High")]
    High = 2,

    [Display(Name = "Urgent")]
    Urgent = 3
}

public enum TaskItemStatus
{
    [Display(Name = "To Do")]
    ToDo = 0,

    [Display(Name = "In Progress")]
    InProgress = 1,

    [Display(Name = "Review")]
    Review = 2,

    [Display(Name = "Done")]
    Done = 3
}

public enum NotificationType
{
    ProjectMembership = 0,
    TaskAssigned = 1,
    TaskUpdated = 2,
    DeadlineApproaching = 3,
    TaskCompleted = 4,
    TaskCommented = 5
}

public enum ActivityActionType
{
    ProjectCreated = 0,
    ProjectUpdated = 1,
    MemberAdded = 2,
    MemberRoleChanged = 3,
    MemberRemoved = 4,
    TaskCreated = 5,
    TaskUpdated = 6,
    TaskStatusChanged = 7,
    TaskAssigned = 8,
    TaskDeleted = 9,
    CommentAdded = 10,
    AttachmentUploaded = 11
}
