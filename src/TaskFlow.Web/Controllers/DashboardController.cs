using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Business.Interfaces;

namespace TaskFlow.Web.Controllers;

[Authorize]
public class DashboardController : BaseAppController
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = await _dashboardService.GetDashboardAsync(CurrentUserId, ct);
        return View(model);
    }
}
