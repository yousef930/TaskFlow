using TaskFlow.Business.DTOs;
using TaskFlow.Business.Interfaces;
using TaskFlow.Core.Common;

namespace TaskFlow.Web.Services;

public class LocalFileStorageService : IFileStorageService
{
    private const long MaxAttachmentBytes = 10 * 1024 * 1024; // 10 MB
    private const long MaxAvatarBytes = 2 * 1024 * 1024;      // 2 MB

    private static readonly HashSet<string> AllowedAttachmentExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
        ".txt", ".csv", ".md", ".png", ".jpg", ".jpeg", ".gif", ".webp", ".zip"
    };

    private static readonly HashSet<string> AllowedAvatarExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp"
    };

    private static readonly HashSet<string> AllowedAvatarMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png", "image/jpeg", "image/webp"
    };

    private readonly IWebHostEnvironment _env;

    public LocalFileStorageService(IWebHostEnvironment env)
    {
        _env = env;
    }

    public async Task<ServiceResult<string>> SaveTaskAttachmentAsync(UploadedFilePayload file, CancellationToken ct = default)
    {
        if (file.FileSizeBytes <= 0)
            return ServiceResult<string>.Failure("The uploaded file is empty.");

        if (file.FileSizeBytes > MaxAttachmentBytes)
            return ServiceResult<string>.Failure("File exceeds the maximum allowed size of 10 MB.");

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedAttachmentExtensions.Contains(ext))
            return ServiceResult<string>.Failure($"File type \"{ext}\" is not permitted. Allowed types: {string.Join(", ", AllowedAttachmentExtensions)}.");

        var folder = Path.Combine(_env.ContentRootPath, "App_Data", "uploads", "attachments");
        Directory.CreateDirectory(folder);

        var storedFileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(folder, storedFileName);

        await using var stream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await file.ContentStream.CopyToAsync(stream, ct);

        return ServiceResult<string>.Success(Path.Combine("App_Data", "uploads", "attachments", storedFileName));
    }

    public async Task<ServiceResult<string>> SaveProfileAvatarAsync(UploadedFilePayload file, CancellationToken ct = default)
    {
        if (file.FileSizeBytes <= 0)
            return ServiceResult<string>.Failure("Please select an image file.");

        if (file.FileSizeBytes > MaxAvatarBytes)
            return ServiceResult<string>.Failure("Profile image cannot exceed 2 MB.");

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedAvatarExtensions.Contains(ext))
            return ServiceResult<string>.Failure("Only PNG, JPG, JPEG, and WEBP images are allowed.");

        if (!string.IsNullOrWhiteSpace(file.ContentType) && !AllowedAvatarMimeTypes.Contains(file.ContentType))
            return ServiceResult<string>.Failure("Invalid image content type.");

        var webRoot = string.IsNullOrWhiteSpace(_env.WebRootPath)
            ? Path.Combine(_env.ContentRootPath, "wwwroot")
            : _env.WebRootPath;

        var folder = Path.Combine(webRoot, "uploads", "avatars");
        Directory.CreateDirectory(folder);

        var storedFileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(folder, storedFileName);

        await using var stream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await file.ContentStream.CopyToAsync(stream, ct);

        return ServiceResult<string>.Success($"/uploads/avatars/{storedFileName}");
    }

    public string ResolveAttachmentPhysicalPath(string storedRelativePath)
    {
        var baseDir = Path.GetFullPath(Path.Combine(_env.ContentRootPath, "App_Data", "uploads", "attachments"));
        var candidate = Path.GetFullPath(Path.Combine(_env.ContentRootPath, storedRelativePath));

        if (!candidate.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Invalid attachment storage path.");

        return candidate;
    }

    public void DeleteFileIfExists(string relativePath, bool isPublicWebRoot)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return;

        try
        {
            string fullPath;
            string allowedRoot;

            if (isPublicWebRoot)
            {
                var webRoot = string.IsNullOrWhiteSpace(_env.WebRootPath)
                    ? Path.Combine(_env.ContentRootPath, "wwwroot")
                    : _env.WebRootPath;
                allowedRoot = Path.GetFullPath(Path.Combine(webRoot, "uploads"));
                fullPath = Path.GetFullPath(Path.Combine(webRoot, relativePath.TrimStart('/', '\\')));
            }
            else
            {
                allowedRoot = Path.GetFullPath(Path.Combine(_env.ContentRootPath, "App_Data", "uploads"));
                fullPath = Path.GetFullPath(Path.Combine(_env.ContentRootPath, relativePath));
            }

            if (fullPath.StartsWith(allowedRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }
        catch
        {
            // Non-fatal cleanup error
        }
    }
}

public class DeadlineReminderBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DeadlineReminderBackgroundService> _logger;

    public DeadlineReminderBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<DeadlineReminderBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Wait briefly after startup before first check
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var notificationService = scope.ServiceProvider.GetRequiredService<INotificationService>();
                var generated = await notificationService.GenerateApproachingDeadlineNotificationsGlobalAsync(stoppingToken);
                if (generated > 0)
                {
                    _logger.LogInformation("Generated {Count} approaching-deadline notification(s).", generated);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Error while running approaching-deadline notification check.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(30), stoppingToken);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }
}
