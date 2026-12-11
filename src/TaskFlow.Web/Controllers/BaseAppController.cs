using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Core.Common;

namespace TaskFlow.Web.Controllers;

public abstract class BaseAppController : Controller
{
    protected string CurrentUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new UnauthorizedAccessException("User is not authenticated.");

    protected void ToastSuccess(string message) => TempData["ToastSuccess"] = message;
    protected void ToastError(string message) => TempData["ToastError"] = message;
    protected void ToastInfo(string message) => TempData["ToastInfo"] = message;

    protected IActionResult HandleServiceFailure(ServiceResult result, string fallbackRedirectController = "Dashboard", string fallbackRedirectAction = "Index")
    {
        if (result.IsForbidden)
            return Forbid();

        if (result.IsNotFound)
            return NotFound();

        ToastError(result.ErrorMessage ?? "The requested operation could not be completed.");
        return RedirectToAction(fallbackRedirectAction, fallbackRedirectController);
    }
}
