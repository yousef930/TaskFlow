using TaskFlow.Business.DTOs;
using TaskFlow.Core.Common;

namespace TaskFlow.Business.Validation;

public static class DomainValidator
{
    public static ServiceResult ValidateDateRange(DateTime? startDate, DateTime? endDate, string startLabel = "Start date", string endLabel = "End date")
    {
        if (startDate.HasValue && endDate.HasValue && endDate.Value.Date < startDate.Value.Date)
        {
            return ServiceResult.Failure($"{endLabel} cannot be earlier than {startLabel.ToLowerInvariant()}.");
        }

        return ServiceResult.Success();
    }

    public static ServiceResult ValidateProjectInput(CreateProjectDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name) || dto.Name.Trim().Length < 2)
            return ServiceResult.Failure("Project name must be at least 2 characters.");

        if (dto.Name.Trim().Length > 150)
            return ServiceResult.Failure("Project name cannot exceed 150 characters.");

        if (dto.Description is { Length: > 2000 })
            return ServiceResult.Failure("Project description cannot exceed 2000 characters.");

        return ValidateDateRange(dto.StartDate, dto.EndDate, "Start date", "End date");
    }

    public static ServiceResult ValidateTaskInput(CreateTaskDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Title) || dto.Title.Trim().Length < 2)
            return ServiceResult.Failure("Task title must be at least 2 characters.");

        if (dto.Title.Trim().Length > 200)
            return ServiceResult.Failure("Task title cannot exceed 200 characters.");

        if (dto.Description is { Length: > 4000 })
            return ServiceResult.Failure("Task description cannot exceed 4000 characters.");

        if (dto.ProjectId <= 0)
            return ServiceResult.Failure("A valid project must be selected.");

        return ValidateDateRange(dto.StartDate, dto.DueDate, "Start date", "Due date");
    }
}
