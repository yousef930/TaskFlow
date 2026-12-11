using Microsoft.EntityFrameworkCore;
using TaskFlow.Business.DTOs;
using TaskFlow.Core.Common;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;
using TaskFlow.Tests.Unit;
using Xunit;

namespace TaskFlow.Tests.Repository;

public class RepositoryTests
{
    [Fact]
    public async Task ProjectMember_EnforcesUniqueProjectUserConstraint()
    {
        using var fixture = new TestDatabaseFixture();
        var user = await fixture.SeedUserAsync("repo-u1", "Repo User", "repo@taskflow.test");
        var projRes = await fixture.ProjectService.CreateProjectAsync(new CreateProjectDto { Name = "Unique Test" }, user.Id);

        fixture.Context.ProjectMembers.Add(new ProjectMember
        {
            ProjectId = projRes.Data,
            UserId = user.Id,
            Role = ProjectRole.Member
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => fixture.Context.SaveChangesAsync());
    }

    [Fact]
    public async Task TaskRepository_FiltersBySearchStatusPriorityAssigneeAndDueDate()
    {
        using var fixture = new TestDatabaseFixture();
        var owner = await fixture.SeedUserAsync("r-u1", "Sarah", "sarah@taskflow.test");
        var teammate = await fixture.SeedUserAsync("r-u2", "Marcus", "marcus@taskflow.test");

        var proj = await fixture.ProjectService.CreateProjectAsync(new CreateProjectDto { Name = "Search Suite", Status = ProjectStatus.Active }, owner.Id);
        await fixture.ProjectService.AddMemberAsync(new AddProjectMemberDto { ProjectId = proj.Data, Email = teammate.Email!, Role = ProjectRole.Member }, owner.Id);

        await fixture.TaskService.CreateTaskAsync(new CreateTaskDto
        {
            Title = "Fix OAuth Redirect",
            ProjectId = proj.Data,
            AssignedToId = owner.Id,
            Priority = TaskPriority.Urgent,
            Status = TaskItemStatus.InProgress,
            DueDate = DateTime.UtcNow.AddDays(-1)
        }, owner.Id);

        await fixture.TaskService.CreateTaskAsync(new CreateTaskDto
        {
            Title = "Write Documentation",
            ProjectId = proj.Data,
            AssignedToId = teammate.Id,
            Priority = TaskPriority.Low,
            Status = TaskItemStatus.ToDo,
            DueDate = DateTime.UtcNow.AddDays(5)
        }, owner.Id);

        // Search case-insensitively
        var searchResult = await fixture.UnitOfWork.Tasks.GetFilteredTasksForUserAsync(owner.Id, new TaskFilterCriteria { SearchTerm = "oauth" });
        Assert.Single(searchResult.Items);
        Assert.Equal("Fix OAuth Redirect", searchResult.Items[0].Title);

        // Filter overdue
        var overdueResult = await fixture.UnitOfWork.Tasks.GetFilteredTasksForUserAsync(owner.Id, new TaskFilterCriteria { DueDateFilter = "overdue" });
        Assert.Single(overdueResult.Items);

        // Filter assigned to teammate + priority
        var mateResult = await fixture.UnitOfWork.Tasks.GetFilteredTasksForUserAsync(owner.Id, new TaskFilterCriteria
        {
            AssignedToId = teammate.Id,
            Priority = TaskPriority.Low
        });
        Assert.Single(mateResult.Items);
        Assert.Equal("Write Documentation", mateResult.Items[0].Title);
    }

    [Fact]
    public async Task NotificationRepository_MarkAllAsRead_ClearsUnreadCount()
    {
        using var fixture = new TestDatabaseFixture();
        var user = await fixture.SeedUserAsync("n-u1", "Notify User", "notify@taskflow.test");

        await fixture.NotificationService.CreateNotificationAsync(user.Id, "N1", "Msg 1", NotificationType.TaskAssigned);
        await fixture.NotificationService.CreateNotificationAsync(user.Id, "N2", "Msg 2", NotificationType.TaskUpdated);

        Assert.Equal(2, await fixture.UnitOfWork.Notifications.GetUnreadCountAsync(user.Id));

        await fixture.NotificationService.MarkAllAsReadAsync(user.Id);
        Assert.Equal(0, await fixture.UnitOfWork.Notifications.GetUnreadCountAsync(user.Id));
    }
}
