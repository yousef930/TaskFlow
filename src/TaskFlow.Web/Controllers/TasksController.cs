using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Business.DTOs;
using TaskFlow.Business.Interfaces;
using TaskFlow.Core.Common;
using TaskFlow.Core.Enums;
using TaskFlow.Web.ViewModels;

namespace TaskFlow.Web.Controllers;

[Authorize]
public class TasksController : BaseAppController
{
    private readonly ITaskService _taskService;
    private readonly IProjectService _projectService;

    public TasksController(ITaskService taskService, IProjectService projectService)
    {
        _taskService = taskService;
        _projectService = projectService;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] TaskFilterCriteria filter, CancellationToken ct)
    {
        var tasks = await _taskService.GetFilteredTasksAsync(CurrentUserId, filter, ct);
        var projects = await _projectService.GetUserProjectSelectListAsync(CurrentUserId, ct);
        var teamGroups = await _projectService.GetTeamOverviewAsync(CurrentUserId, ct);

        var distinctAssignees = teamGroups
            .SelectMany(g => g.Members)
            .GroupBy(m => m.UserId)
            .Select(g => g.First())
            .OrderBy(m => m.FullName)
            .ToList();

        var model = new TaskIndexViewModel
        {
            Tasks = tasks,
            Filter = filter,
            Projects = projects.ToList(),
            Assignees = distinctAssignees
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? projectId = null, TaskItemStatus? status = null, CancellationToken ct = default)
    {
        var projects = await _projectService.GetUserProjectSelectListAsync(CurrentUserId, ct);
        if (projects.Count == 0)
        {
            ToastInfo("Create a project first before adding tasks.");
            return RedirectToAction("Create", "Projects");
        }

        var selectedProjectId = projectId.HasValue && projects.Any(p => p.Id == projectId.Value)
            ? projectId.Value
            : projects[0].Id;

        var membersResult = await _projectService.GetProjectMembersAsync(selectedProjectId, CurrentUserId, ct);

        var model = new TaskFormViewModel
        {
            ProjectId = selectedProjectId,
            Status = status ?? TaskItemStatus.ToDo,
            Priority = TaskPriority.Medium,
            StartDate = DateTime.UtcNow.Date,
            AvailableProjects = projects.ToList(),
            AvailableMembers = membersResult.Succeeded ? membersResult.Data!.ToList() : new List<ProjectMemberDto>()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TaskFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            await PopulateFormLookupsAsync(model, ct);
            return View(model);
        }

        var dto = new CreateTaskDto
        {
            Title = model.Title,
            Description = model.Description,
            ProjectId = model.ProjectId,
            AssignedToId = model.AssignedToId,
            Priority = model.Priority,
            Status = model.Status,
            StartDate = model.StartDate,
            DueDate = model.DueDate
        };

        var result = await _taskService.CreateTaskAsync(dto, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create task.");
            await PopulateFormLookupsAsync(model, ct);
            return View(model);
        }

        ToastSuccess($"Task \"{model.Title.Trim()}\" created.");
        return RedirectToAction(nameof(Details), new { id = result.Data });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var result = await _taskService.GetTaskDetailsAsync(id, CurrentUserId, ct);
        if (!result.Succeeded)
            return HandleServiceFailure(result, "Tasks", nameof(Index));

        return View(result.Data);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var result = await _taskService.GetTaskDetailsAsync(id, CurrentUserId, ct);
        if (!result.Succeeded)
            return HandleServiceFailure(result, "Tasks", nameof(Index));

        if (!result.Data!.CanEdit)
            return Forbid();

        var task = result.Data;
        var model = new TaskFormViewModel
        {
            Id = task.Id,
            Title = task.Title,
            Description = task.Description,
            ProjectId = task.ProjectId,
            AssignedToId = task.AssignedToId,
            Priority = task.Priority,
            Status = task.Status,
            StartDate = task.StartDate,
            DueDate = task.DueDate
        };

        await PopulateFormLookupsAsync(model, ct);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, TaskFormViewModel model, CancellationToken ct)
    {
        if (model.Id != id)
            return BadRequest();

        if (!ModelState.IsValid)
        {
            await PopulateFormLookupsAsync(model, ct);
            return View(model);
        }

        var dto = new UpdateTaskDto
        {
            Id = id,
            Title = model.Title,
            Description = model.Description,
            ProjectId = model.ProjectId,
            AssignedToId = model.AssignedToId,
            Priority = model.Priority,
            Status = model.Status,
            StartDate = model.StartDate,
            DueDate = model.DueDate
        };

        var result = await _taskService.UpdateTaskAsync(dto, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            if (result.IsNotFound) return NotFound();
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update task.");
            await PopulateFormLookupsAsync(model, ct);
            return View(model);
        }

        ToastSuccess("Task updated successfully.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, TaskItemStatus status, CancellationToken ct)
    {
        var result = await _taskService.UpdateTaskStatusAsync(id, status, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            ToastError(result.ErrorMessage ?? "Could not update task status.");
        }
        else
        {
            ToastSuccess($"Task status changed to {status.GetDisplayName()}.");
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, int? returnProjectId = null, CancellationToken ct = default)
    {
        var result = await _taskService.DeleteTaskAsync(id, CurrentUserId, ct);
        if (!result.Succeeded)
            return HandleServiceFailure(result, "Tasks", nameof(Index));

        ToastSuccess("Task deleted successfully.");
        if (returnProjectId.HasValue)
            return RedirectToAction("Details", "Projects", new { id = returnProjectId.Value });

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(int taskId, string content, CancellationToken ct)
    {
        var result = await _taskService.AddCommentAsync(taskId, content, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            ToastError(result.ErrorMessage ?? "Unable to add comment.");
        }
        else
        {
            ToastSuccess("Comment posted.");
        }

        return RedirectToAction(nameof(Details), new { id = taskId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteComment(int commentId, int taskId, CancellationToken ct)
    {
        var result = await _taskService.DeleteCommentAsync(commentId, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            ToastError(result.ErrorMessage ?? "Unable to delete comment.");
        }
        else
        {
            ToastSuccess("Comment removed.");
        }

        return RedirectToAction(nameof(Details), new { id = taskId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(12_000_000)]
    public async Task<IActionResult> UploadAttachment(int taskId, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            ToastError("Please select a valid file to upload.");
            return RedirectToAction(nameof(Details), new { id = taskId });
        }

        await using var stream = file.OpenReadStream();
        var payload = new UploadedFilePayload
        {
            FileName = file.FileName,
            ContentType = file.ContentType,
            FileSizeBytes = file.Length,
            ContentStream = stream
        };

        var result = await _taskService.AddAttachmentAsync(taskId, payload, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            ToastError(result.ErrorMessage ?? "File upload failed.");
        }
        else
        {
            ToastSuccess($"Uploaded \"{result.Data!.FileName}\".");
        }

        return RedirectToAction(nameof(Details), new { id = taskId });
    }

    [HttpGet]
    public async Task<IActionResult> DownloadAttachment(int id, CancellationToken ct)
    {
        var result = await _taskService.GetAttachmentDownloadAsync(id, CurrentUserId, ct);
        if (!result.Succeeded)
            return HandleServiceFailure(result, "Tasks", nameof(Index));

        return PhysicalFile(result.Data!.PhysicalPath, result.Data.ContentType, result.Data.FileName);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAttachment(int attachmentId, int taskId, CancellationToken ct)
    {
        var result = await _taskService.DeleteAttachmentAsync(attachmentId, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            ToastError(result.ErrorMessage ?? "Unable to remove attachment.");
        }
        else
        {
            ToastSuccess("Attachment removed.");
        }

        return RedirectToAction(nameof(Details), new { id = taskId });
    }

    private async Task PopulateFormLookupsAsync(TaskFormViewModel model, CancellationToken ct)
    {
        var projects = await _projectService.GetUserProjectSelectListAsync(CurrentUserId, ct);
        model.AvailableProjects = projects.ToList();

        if (model.ProjectId > 0)
        {
            var membersResult = await _projectService.GetProjectMembersAsync(model.ProjectId, CurrentUserId, ct);
            model.AvailableMembers = membersResult.Succeeded ? membersResult.Data!.ToList() : new List<ProjectMemberDto>();
        }
    }
}
