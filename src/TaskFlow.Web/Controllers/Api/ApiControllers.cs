using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Business.DTOs;
using TaskFlow.Business.Interfaces;
using TaskFlow.Core.Common;
using TaskFlow.Core.Enums;

namespace TaskFlow.Web.Controllers.Api;

[Authorize]
[ApiController]
[Route("api/kanban")]
public class KanbanApiController : ControllerBase
{
    private readonly IKanbanService _kanbanService;

    public KanbanApiController(IKanbanService kanbanService)
    {
        _kanbanService = kanbanService;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("board")]
    public async Task<IActionResult> GetBoard([FromQuery] int? projectId, CancellationToken ct)
    {
        var result = await _kanbanService.GetBoardAsync(CurrentUserId, projectId, ct);
        if (!result.Succeeded)
            return result.IsForbidden ? Forbid() : BadRequest(new { error = result.ErrorMessage });

        return Ok(result.Data);
    }

    [HttpPost("move")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveTask([FromBody] MoveKanbanTaskDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var result = await _kanbanService.MoveTaskAsync(dto, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return StatusCode(StatusCodes.Status403Forbidden, new { error = result.ErrorMessage });
            if (result.IsNotFound) return NotFound(new { error = result.ErrorMessage });
            return BadRequest(new { error = result.ErrorMessage });
        }

        return Ok(result.Data);
    }
}

[Authorize]
[ApiController]
[Route("api/notifications")]
public class NotificationsApiController : ControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationsApiController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("feed")]
    public async Task<IActionResult> GetFeed([FromQuery] int count = 8, CancellationToken ct = default)
    {
        var feed = await _notificationService.GetRecentFeedAsync(CurrentUserId, Math.Clamp(count, 1, 20), ct);
        return Ok(feed);
    }

    [HttpPost("{id:int}/read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAsRead(int id, CancellationToken ct)
    {
        var result = await _notificationService.MarkAsReadAsync(id, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            if (result.IsNotFound) return NotFound(new { error = result.ErrorMessage });
            return BadRequest(new { error = result.ErrorMessage });
        }

        var unreadCount = await _notificationService.GetUnreadCountAsync(CurrentUserId, ct);
        return Ok(new { unreadCount });
    }

    [HttpPost("read-all")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken ct)
    {
        await _notificationService.MarkAllAsReadAsync(CurrentUserId, ct);
        return Ok(new { unreadCount = 0 });
    }
}

[Authorize]
[ApiController]
[Route("api/projects")]
public class ProjectsApiController : ControllerBase
{
    private readonly IProjectService _projectService;

    public ProjectsApiController(IProjectService projectService)
    {
        _projectService = projectService;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> GetProjects([FromQuery] ProjectFilterCriteria filter, CancellationToken ct)
    {
        var projects = await _projectService.GetUserProjectsAsync(CurrentUserId, filter, ct);
        return Ok(projects);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetProject(int id, CancellationToken ct)
    {
        var result = await _projectService.GetProjectDetailsAsync(id, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            if (result.IsNotFound) return NotFound(new { error = result.ErrorMessage });
            return BadRequest(new { error = result.ErrorMessage });
        }
        return Ok(result.Data);
    }

    [HttpGet("{id:int}/members")]
    public async Task<IActionResult> GetMembers(int id, CancellationToken ct)
    {
        var result = await _projectService.GetProjectMembersAsync(id, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            if (result.IsNotFound) return NotFound(new { error = result.ErrorMessage });
            return BadRequest(new { error = result.ErrorMessage });
        }

        return Ok(result.Data!.Select(m => new
        {
            m.UserId,
            m.FullName,
            m.Email,
            Role = m.Role.GetDisplayName()
        }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateProject([FromBody] CreateProjectDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var result = await _projectService.CreateProjectAsync(dto, CurrentUserId, ct);
        if (!result.Succeeded)
            return BadRequest(new { error = result.ErrorMessage });

        return CreatedAtAction(nameof(GetProject), new { id = result.Data }, new { id = result.Data });
    }

    [HttpPut("{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProject(int id, [FromBody] UpdateProjectDto dto, CancellationToken ct)
    {
        dto.Id = id;
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var result = await _projectService.UpdateProjectAsync(dto, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            if (result.IsNotFound) return NotFound(new { error = result.ErrorMessage });
            return BadRequest(new { error = result.ErrorMessage });
        }

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteProject(int id, CancellationToken ct)
    {
        var result = await _projectService.DeleteProjectAsync(id, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            if (result.IsNotFound) return NotFound(new { error = result.ErrorMessage });
            return BadRequest(new { error = result.ErrorMessage });
        }

        return NoContent();
    }
}

[Authorize]
[ApiController]
[Route("api/tasks")]
public class TasksApiController : ControllerBase
{
    private readonly ITaskService _taskService;

    public TasksApiController(ITaskService taskService)
    {
        _taskService = taskService;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> GetTasks([FromQuery] TaskFilterCriteria filter, CancellationToken ct)
    {
        var tasks = await _taskService.GetFilteredTasksAsync(CurrentUserId, filter, ct);
        return Ok(tasks);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetTask(int id, CancellationToken ct)
    {
        var result = await _taskService.GetTaskDetailsAsync(id, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            if (result.IsNotFound) return NotFound(new { error = result.ErrorMessage });
            return BadRequest(new { error = result.ErrorMessage });
        }
        return Ok(result.Data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTask([FromBody] CreateTaskDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var result = await _taskService.CreateTaskAsync(dto, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            if (result.IsNotFound) return NotFound(new { error = result.ErrorMessage });
            return BadRequest(new { error = result.ErrorMessage });
        }

        return CreatedAtAction(nameof(GetTask), new { id = result.Data }, new { id = result.Data });
    }

    [HttpPut("{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateTask(int id, [FromBody] UpdateTaskDto dto, CancellationToken ct)
    {
        dto.Id = id;
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var result = await _taskService.UpdateTaskAsync(dto, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            if (result.IsNotFound) return NotFound(new { error = result.ErrorMessage });
            return BadRequest(new { error = result.ErrorMessage });
        }

        return NoContent();
    }

    [HttpPatch("{id:int}/status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateTaskStatusRequest request, CancellationToken ct)
    {
        var result = await _taskService.UpdateTaskStatusAsync(id, request.Status, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            if (result.IsNotFound) return NotFound(new { error = result.ErrorMessage });
            return BadRequest(new { error = result.ErrorMessage });
        }

        return Ok(new { id, status = request.Status.ToString() });
    }

    [HttpDelete("{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTask(int id, CancellationToken ct)
    {
        var result = await _taskService.DeleteTaskAsync(id, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            if (result.IsNotFound) return NotFound(new { error = result.ErrorMessage });
            return BadRequest(new { error = result.ErrorMessage });
        }

        return NoContent();
    }
}

public class UpdateTaskStatusRequest
{
    public TaskItemStatus Status { get; set; }
}

[Authorize]
[ApiController]
[Route("api/dashboard")]
public class DashboardApiController : ControllerBase
{
    private readonly IDashboardService _dashboardService;

    public DashboardApiController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("analytics")]
    public async Task<IActionResult> GetAnalytics(CancellationToken ct)
    {
        var data = await _dashboardService.GetDashboardAsync(CurrentUserId, ct);
        return Ok(new
        {
            data.TotalProjects,
            data.ActiveProjects,
            data.CompletedProjects,
            data.TotalTasks,
            data.CompletedTasks,
            data.PendingTasks,
            data.OverdueTasks,
            data.TasksAssignedToMe,
            data.CompletionRatePercent,
            data.StatusDistribution,
            data.PriorityDistribution
        });
    }
}

[Authorize]
[ApiController]
[Route("api/settings")]
public class SettingsApiController : ControllerBase
{
    private readonly IUserService _userService;
    private readonly IAntiforgery _antiforgery;

    public SettingsApiController(IUserService userService, IAntiforgery antiforgery)
    {
        _userService = userService;
        _antiforgery = antiforgery;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("csrf-token")]
    public IActionResult GetCsrfToken()
    {
        var tokens = _antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new { token = tokens.RequestToken });
    }

    [HttpPost("theme")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetTheme([FromBody] ThemePreferenceRequest request, CancellationToken ct)
    {
        var theme = request.Theme == "dark" ? "dark" : "light";
        var profileResult = await _userService.GetProfileAsync(CurrentUserId, ct);
        if (!profileResult.Succeeded)
            return NotFound();

        var dto = new UpdateSettingsDto
        {
            PreferredTheme = theme,
            EmailNotificationsEnabled = profileResult.Data!.EmailNotificationsEnabled,
            DeadlineReminderHours = profileResult.Data!.DeadlineReminderHours
        };

        await _userService.UpdateSettingsAsync(CurrentUserId, dto, ct);

        Response.Cookies.Append("TaskFlow.Theme", theme, new CookieOptions
        {
            Expires = DateTimeOffset.UtcNow.AddYears(1),
            HttpOnly = false,
            SameSite = SameSiteMode.Lax
        });

        return Ok(new { theme });
    }
}

public class ThemePreferenceRequest
{
    public string Theme { get; set; } = "light";
}
