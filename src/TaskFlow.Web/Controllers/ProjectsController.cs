using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Business.DTOs;
using TaskFlow.Business.Interfaces;
using TaskFlow.Core.Common;
using TaskFlow.Core.Enums;
using TaskFlow.Web.ViewModels;

namespace TaskFlow.Web.Controllers;

[Authorize]
public class ProjectsController : BaseAppController
{
    private readonly IProjectService _projectService;

    public ProjectsController(IProjectService projectService)
    {
        _projectService = projectService;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ProjectFilterCriteria filter, CancellationToken ct)
    {
        var paged = await _projectService.GetUserProjectsAsync(CurrentUserId, filter, ct);
        var model = new ProjectIndexViewModel
        {
            Projects = paged,
            Filter = filter
        };
        return View(model);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new CreateProjectDto
        {
            StartDate = DateTime.UtcNow.Date,
            Status = ProjectStatus.Active
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateProjectDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(dto);

        var result = await _projectService.CreateProjectAsync(dto, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Failed to create project.");
            return View(dto);
        }

        ToastSuccess($"Project \"{dto.Name.Trim()}\" was created successfully.");
        return RedirectToAction(nameof(Details), new { id = result.Data });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var result = await _projectService.GetProjectDetailsAsync(id, CurrentUserId, ct);
        if (!result.Succeeded)
            return HandleServiceFailure(result, "Projects", nameof(Index));

        return View(result.Data);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var result = await _projectService.GetProjectDetailsAsync(id, CurrentUserId, ct);
        if (!result.Succeeded)
            return HandleServiceFailure(result, "Projects", nameof(Index));

        if (!result.Data!.CanEdit)
            return Forbid();

        var dto = new UpdateProjectDto
        {
            Id = result.Data.Id,
            Name = result.Data.Name,
            Description = result.Data.Description,
            StartDate = result.Data.StartDate,
            EndDate = result.Data.EndDate,
            Status = result.Data.Status
        };
        return View(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, UpdateProjectDto dto, CancellationToken ct)
    {
        if (id != dto.Id)
            return BadRequest();

        if (!ModelState.IsValid)
            return View(dto);

        var result = await _projectService.UpdateProjectAsync(dto, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            if (result.IsNotFound) return NotFound();
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Failed to update project.");
            return View(dto);
        }

        ToastSuccess("Project details updated successfully.");
        return RedirectToAction(nameof(Details), new { id = dto.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var result = await _projectService.DeleteProjectAsync(id, CurrentUserId, ct);
        if (!result.Succeeded)
            return HandleServiceFailure(result, "Projects", nameof(Index));

        ToastSuccess("Project has been permanently deleted.");
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Members(int id, CancellationToken ct)
    {
        var details = await _projectService.GetProjectDetailsAsync(id, CurrentUserId, ct);
        if (!details.Succeeded)
            return HandleServiceFailure(details, "Projects", nameof(Index));

        var model = new ProjectMembersViewModel
        {
            ProjectId = details.Data!.Id,
            ProjectName = details.Data.Name,
            ProjectStatus = details.Data.Status,
            CanManageMembers = details.Data.CanManageMembers,
            CurrentUserRole = details.Data.CurrentUserRole,
            Members = details.Data.Members,
            AddMember = new AddProjectMemberDto { ProjectId = details.Data.Id, Role = ProjectRole.Member }
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddMember(AddProjectMemberDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            ToastError("Please provide a valid email address and role.");
            return RedirectToAction(nameof(Members), new { id = dto.ProjectId });
        }

        var result = await _projectService.AddMemberAsync(dto, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            ToastError(result.ErrorMessage ?? "Unable to add member.");
        }
        else
        {
            ToastSuccess($"Team member ({dto.Email}) added to project.");
        }

        return RedirectToAction(nameof(Members), new { id = dto.ProjectId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateMemberRole(UpdateMemberRoleDto dto, CancellationToken ct)
    {
        var result = await _projectService.UpdateMemberRoleAsync(dto, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            ToastError(result.ErrorMessage ?? "Unable to update member role.");
        }
        else
        {
            ToastSuccess("Member role updated.");
        }

        return RedirectToAction(nameof(Members), new { id = dto.ProjectId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMember(int projectId, string userId, CancellationToken ct)
    {
        var result = await _projectService.RemoveMemberAsync(projectId, userId, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            ToastError(result.ErrorMessage ?? "Unable to remove member.");
        }
        else
        {
            ToastSuccess("Member removed from project.");
        }

        return RedirectToAction(nameof(Members), new { id = projectId });
    }

    [HttpGet]
    public async Task<IActionResult> Team(CancellationToken ct)
    {
        var groups = await _projectService.GetTeamOverviewAsync(CurrentUserId, ct);
        return View(groups);
    }
}
