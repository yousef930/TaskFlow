using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Business.Interfaces;
using TaskFlow.Web.ViewModels;

namespace TaskFlow.Web.Controllers;

[Authorize]
public class NotificationsController : BaseAppController
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(bool unreadOnly = false, int page = 1, CancellationToken ct = default)
    {
        await _notificationService.GenerateApproachingDeadlineNotificationsForUserAsync(CurrentUserId, ct);

        var paged = await _notificationService.GetNotificationsPagedAsync(CurrentUserId, unreadOnly, page, 15, ct);
        var unreadCount = await _notificationService.GetUnreadCountAsync(CurrentUserId, ct);

        var model = new NotificationIndexViewModel
        {
            Notifications = paged,
            UnreadOnly = unreadOnly,
            UnreadCount = unreadCount
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAsRead(int id, bool unreadOnly = false, int page = 1, CancellationToken ct = default)
    {
        var result = await _notificationService.MarkAsReadAsync(id, CurrentUserId, ct);
        if (!result.Succeeded)
        {
            if (result.IsForbidden) return Forbid();
            ToastError(result.ErrorMessage ?? "Could not update notification.");
        }

        return RedirectToAction(nameof(Index), new { unreadOnly, page });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken ct = default)
    {
        await _notificationService.MarkAllAsReadAsync(CurrentUserId, ct);
        ToastSuccess("All notifications marked as read.");
        return RedirectToAction(nameof(Index));
    }
}
