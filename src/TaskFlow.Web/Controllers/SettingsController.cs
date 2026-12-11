using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Business.DTOs;
using TaskFlow.Business.Interfaces;
using TaskFlow.Web.ViewModels;

namespace TaskFlow.Web.Controllers;

[Authorize]
public class SettingsController : BaseAppController
{
    private readonly IUserService _userService;

    public SettingsController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var result = await _userService.GetProfileAsync(CurrentUserId, ct);
        if (!result.Succeeded)
            return HandleServiceFailure(result);

        var profile = result.Data!;
        var model = new SettingsPageViewModel
        {
            Profile = profile,
            Settings = new UpdateSettingsDto
            {
                PreferredTheme = profile.PreferredTheme,
                EmailNotificationsEnabled = profile.EmailNotificationsEnabled,
                DeadlineReminderHours = profile.DeadlineReminderHours
            }
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save([Bind(Prefix = "Settings")] UpdateSettingsDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            ToastError("Please check your settings inputs.");
            return RedirectToAction(nameof(Index));
        }

        var result = await _userService.UpdateSettingsAsync(CurrentUserId, dto, ct);
        if (!result.Succeeded)
        {
            ToastError(result.ErrorMessage ?? "Could not save settings.");
            return RedirectToAction(nameof(Index));
        }

        Response.Cookies.Append("TaskFlow.Theme", dto.PreferredTheme == "dark" ? "dark" : "light", new CookieOptions
        {
            Expires = DateTimeOffset.UtcNow.AddYears(1),
            HttpOnly = false,
            SameSite = SameSiteMode.Lax
        });

        ToastSuccess("Workspace preferences saved.");
        return RedirectToAction(nameof(Index));
    }
}
