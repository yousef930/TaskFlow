using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace TaskFlow.Core.Common;

public class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; set; } = Array.Empty<T>();
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 12;
    public int TotalCount { get; set; }
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasPreviousPage => PageNumber > 1;
    public bool HasNextPage => PageNumber < TotalPages;
}

public class ServiceResult
{
    public bool Succeeded { get; protected set; }
    public string? ErrorMessage { get; protected set; }
    public bool IsForbidden { get; protected set; }
    public bool IsNotFound { get; protected set; }

    public static ServiceResult Success() => new() { Succeeded = true };
    public static ServiceResult Failure(string error) => new() { Succeeded = false, ErrorMessage = error };
    public static ServiceResult Forbidden(string error = "You do not have permission to perform this action.")
        => new() { Succeeded = false, IsForbidden = true, ErrorMessage = error };
    public static ServiceResult NotFound(string error = "The requested resource was not found.")
        => new() { Succeeded = false, IsNotFound = true, ErrorMessage = error };
}

public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; private set; }

    public static ServiceResult<T> Success(T data) => new() { Succeeded = true, Data = data };
    public new static ServiceResult<T> Failure(string error) => new() { Succeeded = false, ErrorMessage = error };
    public new static ServiceResult<T> Forbidden(string error = "You do not have permission to perform this action.")
        => new() { Succeeded = false, IsForbidden = true, ErrorMessage = error };
    public new static ServiceResult<T> NotFound(string error = "The requested resource was not found.")
        => new() { Succeeded = false, IsNotFound = true, ErrorMessage = error };
}

public static class EnumExtensions
{
    public static string GetDisplayName(this Enum value)
    {
        var field = value.GetType().GetField(value.ToString());
        var attr = field?.GetCustomAttribute<DisplayAttribute>();
        return attr?.Name ?? value.ToString();
    }
}
