using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Business.DTOs;
using TaskFlow.Business.Interfaces;
using TaskFlow.Core.Entities;
using TaskFlow.Web.ViewModels;

namespace TaskFlow.Web.Controllers;

[Authorize]
public class ProfileController : BaseAppController
{
    private readonly IUserService _userService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public ProfileController(
        IUserService userService,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager)
    {
        _userService = userService;
        _userManager = userManager;
        _signInManager = signInManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var result = await _userService.GetProfileAsync(CurrentUserId, ct);
        if (!result.Succeeded)
            return HandleServiceFailure(result);

        var profile = result.Data!;
        var model = new ProfilePageViewModel
        {
            Profile = profile,
            EditProfile = new UpdateProfileDto
            {
                FullName = profile.FullName,
                JobTitle = profile.JobTitle,
                Bio = profile.Bio
            }
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile([Bind(Prefix = "EditProfile")] UpdateProfileDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            ToastError("Please correct the validation errors in your profile details.");
            return RedirectToAction(nameof(Index));
        }

        var result = await _userService.UpdateProfileAsync(CurrentUserId, dto, ct);
        if (!result.Succeeded)
            ToastError(result.ErrorMessage ?? "Failed to update profile.");
        else
            ToastSuccess("Profile updated successfully.");

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(3_000_000)]
    public async Task<IActionResult> UploadAvatar(IFormFile? avatar, CancellationToken ct)
    {
        if (avatar is null || avatar.Length == 0)
        {
            ToastError("Please choose an image file to upload.");
            return RedirectToAction(nameof(Index));
        }

        await using var stream = avatar.OpenReadStream();
        var payload = new UploadedFilePayload
        {
            FileName = avatar.FileName,
            ContentType = avatar.ContentType,
            FileSizeBytes = avatar.Length,
            ContentStream = stream
        };

        var result = await _userService.UpdateAvatarAsync(CurrentUserId, payload, ct);
        if (!result.Succeeded)
            ToastError(result.ErrorMessage ?? "Avatar upload failed.");
        else
            ToastSuccess("Profile photo updated.");

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword([Bind(Prefix = "ChangePassword")] ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            ToastError("Please fill in all password fields accurately (minimum 8 characters, matching confirmation).");
            return RedirectToAction(nameof(Index));
        }

        var user = await _userManager.FindByIdAsync(CurrentUserId);
        if (user is null)
            return NotFound();

        var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            ToastError(string.Join(" ", result.Errors.Select(e => e.Description)));
            return RedirectToAction(nameof(Index));
        }

        await _signInManager.RefreshSignInAsync(user);
        ToastSuccess("Your password has been updated securely.");
        return RedirectToAction(nameof(Index));
    }
}
