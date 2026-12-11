using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Business.Interfaces;

namespace TaskFlow.Web.Controllers;

[Authorize]
public class KanbanController : BaseAppController
{
    private readonly IKanbanService _kanbanService;

    public KanbanController(IKanbanService kanbanService)
    {
        _kanbanService = kanbanService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? projectId = null, CancellationToken ct = default)
    {
        var result = await _kanbanService.GetBoardAsync(CurrentUserId, projectId, ct);
        if (!result.Succeeded)
            return HandleServiceFailure(result, "Kanban", nameof(Index));

        return View(result.Data);
    }
}
