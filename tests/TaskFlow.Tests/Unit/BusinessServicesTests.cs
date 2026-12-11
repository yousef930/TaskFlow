using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using TaskFlow.Business.DTOs;
using TaskFlow.Business.Interfaces;
using TaskFlow.Business.Services;
using TaskFlow.Core.Common;
using TaskFlow.Core.Entities;
using TaskFlow.Core.Enums;
using TaskFlow.Data.Context;
using TaskFlow.Data.Repositories;
using Xunit;

namespace TaskFlow.Tests.Unit;

public class TestDatabaseFixture : IDisposable
{
    private readonly SqliteConnection _connection;
    public TaskFlowDbContext Context { get; }
    public UnitOfWork UnitOfWork { get; }
    public Mock<UserManager<ApplicationUser>> UserManagerMock { get; }
    public Mock<IFileStorageService> FileStorageMock { get; }

    public ActivityLogService ActivityLogService { get; }
    public NotificationService NotificationService { get; }
    public ProjectService ProjectService { get; }
    public TaskService TaskService { get; }
    public KanbanService KanbanService { get; }
    public DashboardService DashboardService { get; }

    private readonly Dictionary<string, ApplicationUser> _users = new();

    public TestDatabaseFixture()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<TaskFlowDbContext>()
            .UseSqlite(_connection)
            .Options;

        Context = new TaskFlowDbContext(options);
        Context.Database.EnsureCreated();
        Context.Database.ExecuteSqlRaw("PRAGMA foreign_keys = ON;");

        UnitOfWork = new UnitOfWork(Context);

        var store = new Mock<IUserStore<ApplicationUser>>();
        UserManagerMock = new Mock<UserManager<ApplicationUser>>(
            store.Object, null!, null!, null!, null!, null!, null!, null!, null!);

        UserManagerMock
            .Setup(m => m.FindByEmailAsync(It.IsAny<string>()))
            .ReturnsAsync((string email) => _users.Values.FirstOrDefault(u =>
                string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase)));

        UserManagerMock
            .Setup(m => m.FindByIdAsync(It.IsAny<string>()))
            .ReturnsAsync((string id) => _users.GetValueOrDefault(id));

        FileStorageMock = new Mock<IFileStorageService>();
        FileStorageMock
            .Setup(f => f.SaveTaskAttachmentAsync(It.IsAny<UploadedFilePayload>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult<string>.Success("App_Data/uploads/attachments/test.pdf"));

        ActivityLogService = new ActivityLogService(UnitOfWork);
        NotificationService = new NotificationService(UnitOfWork, UserManagerMock.Object);
        ProjectService = new ProjectService(UnitOfWork, UserManagerMock.Object, NotificationService, ActivityLogService, FileStorageMock.Object);
        TaskService = new TaskService(UnitOfWork, NotificationService, ActivityLogService, FileStorageMock.Object);
        KanbanService = new KanbanService(UnitOfWork, NotificationService, ActivityLogService);
        DashboardService = new DashboardService(UnitOfWork, NotificationService, ActivityLogService);
    }

    public async Task<ApplicationUser> SeedUserAsync(string id, string fullName, string email)
    {
        var user = new ApplicationUser
        {
            Id = id,
            FullName = fullName,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            DeadlineReminderHours = 48,
            CreatedAt = DateTime.UtcNow
        };
        Context.Users.Add(user);
        await Context.SaveChangesAsync();
        _users[id] = user;
        return user;
    }

    public void Dispose()
    {
        UnitOfWork.Dispose();
        _connection.Dispose();
    }
}

public class BusinessServicesTests
{
    [Fact]
    public async Task CreateProject_AddsOwnerMembership_AndEnforcesRoleAuthorization()
    {
        using var fixture = new TestDatabaseFixture();
        var owner = await fixture.SeedUserAsync("u-owner", "Alice Owner", "alice@taskflow.test");
        var member = await fixture.SeedUserAsync("u-member", "Bob Member", "bob@taskflow.test");
        var outsider = await fixture.SeedUserAsync("u-outsider", "Eve Outsider", "eve@taskflow.test");

        var createResult = await fixture.ProjectService.CreateProjectAsync(new CreateProjectDto
        {
            Name = "Core Platform",
            Description = "Main backend rewrite",
            Status = ProjectStatus.Active
        }, owner.Id);

        Assert.True(createResult.Succeeded);
        var projectId = createResult.Data;

        // Add member
        var addRes = await fixture.ProjectService.AddMemberAsync(new AddProjectMemberDto
        {
            ProjectId = projectId,
            Email = member.Email!,
            Role = ProjectRole.Member
        }, owner.Id);
        Assert.True(addRes.Succeeded);

        // Notification sent to added member
        var unread = await fixture.NotificationService.GetUnreadCountAsync(member.Id);
        Assert.Equal(1, unread);

        // Member can view project
        var memberDetails = await fixture.ProjectService.GetProjectDetailsAsync(projectId, member.Id);
        Assert.True(memberDetails.Succeeded);
        Assert.False(memberDetails.Data!.CanEdit);
        Assert.False(memberDetails.Data!.CanDelete);

        // Outsider is forbidden
        var outsiderDetails = await fixture.ProjectService.GetProjectDetailsAsync(projectId, outsider.Id);
        Assert.True(outsiderDetails.IsForbidden);

        // Member cannot edit or delete project
        var memberEdit = await fixture.ProjectService.UpdateProjectAsync(new UpdateProjectDto
        {
            Id = projectId,
            Name = "Hacked Name",
            Status = ProjectStatus.Active
        }, member.Id);
        Assert.True(memberEdit.IsForbidden);

        var memberDelete = await fixture.ProjectService.DeleteProjectAsync(projectId, member.Id);
        Assert.True(memberDelete.IsForbidden);

        // Promote member to Admin -> can edit, still cannot delete
        var promote = await fixture.ProjectService.UpdateMemberRoleAsync(new UpdateMemberRoleDto
        {
            ProjectId = projectId,
            UserId = member.Id,
            Role = ProjectRole.Admin
        }, owner.Id);
        Assert.True(promote.Succeeded);

        var adminEdit = await fixture.ProjectService.UpdateProjectAsync(new UpdateProjectDto
        {
            Id = projectId,
            Name = "Core Platform v2",
            Status = ProjectStatus.Active
        }, member.Id);
        Assert.True(adminEdit.Succeeded);

        var adminDelete = await fixture.ProjectService.DeleteProjectAsync(projectId, member.Id);
        Assert.True(adminDelete.IsForbidden);

        // Owner CAN delete
        var ownerDelete = await fixture.ProjectService.DeleteProjectAsync(projectId, owner.Id);
        Assert.True(ownerDelete.Succeeded);
    }

    [Fact]
    public async Task TaskService_RejectsNonMemberAssignment_AndNotifiesOnAssignAndComplete()
    {
        using var fixture = new TestDatabaseFixture();
        var owner = await fixture.SeedUserAsync("u1", "Owner One", "owner@taskflow.test");
        var dev = await fixture.SeedUserAsync("u2", "Dev Two", "dev@taskflow.test");
        var stranger = await fixture.SeedUserAsync("u3", "Stranger Three", "stranger@taskflow.test");

        var proj = await fixture.ProjectService.CreateProjectAsync(new CreateProjectDto
        {
            Name = "Billing Service",
            Status = ProjectStatus.Active
        }, owner.Id);
        var projectId = proj.Data;

        await fixture.ProjectService.AddMemberAsync(new AddProjectMemberDto
        {
            ProjectId = projectId,
            Email = dev.Email!,
            Role = ProjectRole.Member
        }, owner.Id);

        // Assigning to non-member must fail
        var invalidAssign = await fixture.TaskService.CreateTaskAsync(new CreateTaskDto
        {
            Title = "Invalid Assignment Task",
            ProjectId = projectId,
            AssignedToId = stranger.Id,
            Priority = TaskPriority.High
        }, owner.Id);
        Assert.False(invalidAssign.Succeeded);
        Assert.Contains("member", invalidAssign.ErrorMessage!, StringComparison.OrdinalIgnoreCase);

        // Assigning to real member succeeds and creates notification
        var validCreate = await fixture.TaskService.CreateTaskAsync(new CreateTaskDto
        {
            Title = "Build Invoice PDF",
            ProjectId = projectId,
            AssignedToId = dev.Id,
            Priority = TaskPriority.Urgent,
            DueDate = DateTime.UtcNow.AddHours(12)
        }, owner.Id);
        Assert.True(validCreate.Succeeded);
        var taskId = validCreate.Data;

        // Dev marks task as Done via Kanban -> notifies Owner
        var moveRes = await fixture.KanbanService.MoveTaskAsync(new MoveKanbanTaskDto
        {
            TaskId = taskId,
            TargetStatus = TaskItemStatus.Done,
            TargetOrderIndex = 0
        }, dev.Id);
        Assert.True(moveRes.Succeeded);
        Assert.Equal(TaskItemStatus.Done, moveRes.Data!.Status);

        var ownerNotifications = await fixture.NotificationService.GetRecentFeedAsync(owner.Id);
        Assert.Contains(ownerNotifications.Items, n => n.Type == NotificationType.TaskCompleted);
    }

    [Fact]
    public async Task DashboardService_CalculatesRealDatabaseStats_AndApproachingDeadlineAlerts()
    {
        using var fixture = new TestDatabaseFixture();
        var user = await fixture.SeedUserAsync("u-dash", "Dana Lead", "dana@taskflow.test");

        var p1 = await fixture.ProjectService.CreateProjectAsync(new CreateProjectDto { Name = "Active Alpha", Status = ProjectStatus.Active }, user.Id);
        var p2 = await fixture.ProjectService.CreateProjectAsync(new CreateProjectDto { Name = "Done Beta", Status = ProjectStatus.Completed }, user.Id);

        // 1 completed task, 1 overdue task, 1 approaching deadline task
        await fixture.TaskService.CreateTaskAsync(new CreateTaskDto
        {
            Title = "Completed Item",
            ProjectId = p2.Data,
            AssignedToId = user.Id,
            Status = TaskItemStatus.Done,
            Priority = TaskPriority.Low
        }, user.Id);

        await fixture.TaskService.CreateTaskAsync(new CreateTaskDto
        {
            Title = "Overdue Bug",
            ProjectId = p1.Data,
            AssignedToId = user.Id,
            Status = TaskItemStatus.InProgress,
            Priority = TaskPriority.Urgent,
            DueDate = DateTime.UtcNow.AddDays(-2)
        }, user.Id);

        await fixture.TaskService.CreateTaskAsync(new CreateTaskDto
        {
            Title = "Due Tomorrow",
            ProjectId = p1.Data,
            AssignedToId = user.Id,
            Status = TaskItemStatus.ToDo,
            Priority = TaskPriority.High,
            DueDate = DateTime.UtcNow.AddHours(18)
        }, user.Id);

        var dashboard = await fixture.DashboardService.GetDashboardAsync(user.Id);

        Assert.Equal(2, dashboard.TotalProjects);
        Assert.Equal(1, dashboard.ActiveProjects);
        Assert.Equal(1, dashboard.CompletedProjects);
        Assert.Equal(3, dashboard.TotalTasks);
        Assert.Equal(1, dashboard.CompletedTasks);
        Assert.Equal(2, dashboard.PendingTasks);
        Assert.Equal(1, dashboard.OverdueTasks);
        Assert.Equal(2, dashboard.TasksAssignedToMe);

        // Approaching deadline alert generated once, not duplicated on second dashboard load
        var feed1 = await fixture.NotificationService.GetRecentFeedAsync(user.Id);
        var deadlineCount1 = feed1.Items.Count(n => n.Type == NotificationType.DeadlineApproaching);
        Assert.Equal(1, deadlineCount1);

        await fixture.DashboardService.GetDashboardAsync(user.Id);
        var feed2 = await fixture.NotificationService.GetRecentFeedAsync(user.Id);
        var deadlineCount2 = feed2.Items.Count(n => n.Type == NotificationType.DeadlineApproaching);
        Assert.Equal(1, deadlineCount2);
    }

    [Fact]
    public async Task RemoveMember_UnassignsTheirTasksInProject()
    {
        using var fixture = new TestDatabaseFixture();
        var owner = await fixture.SeedUserAsync("u-o", "Owner", "o@taskflow.test");
        var member = await fixture.SeedUserAsync("u-m", "Member", "m@taskflow.test");

        var p = await fixture.ProjectService.CreateProjectAsync(new CreateProjectDto { Name = "Ops", Status = ProjectStatus.Active }, owner.Id);
        await fixture.ProjectService.AddMemberAsync(new AddProjectMemberDto { ProjectId = p.Data, Email = member.Email!, Role = ProjectRole.Member }, owner.Id);
        var t = await fixture.TaskService.CreateTaskAsync(new CreateTaskDto { Title = "Deploy Script", ProjectId = p.Data, AssignedToId = member.Id }, owner.Id);

        var removeRes = await fixture.ProjectService.RemoveMemberAsync(p.Data, member.Id, owner.Id);
        Assert.True(removeRes.Succeeded);

        var taskDetails = await fixture.TaskService.GetTaskDetailsAsync(t.Data, owner.Id);
        Assert.Null(taskDetails.Data!.AssignedToId);
    }
}
