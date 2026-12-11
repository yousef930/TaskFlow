using TaskFlow.Business.DTOs;
using TaskFlow.Business.Validation;
using Xunit;

namespace TaskFlow.Tests.Unit;

public class DomainValidationTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("A")]
    public void ValidateProjectInput_ShouldFail_WhenNameIsMissingOrTooShort(string name)
    {
        var dto = new CreateProjectDto { Name = name };
        var result = DomainValidator.ValidateProjectInput(dto);

        Assert.False(result.Succeeded);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public void ValidateProjectInput_ShouldFail_WhenEndDateIsBeforeStartDate()
    {
        var dto = new CreateProjectDto
        {
            Name = "Valid Project",
            StartDate = new DateTime(2026, 6, 15),
            EndDate = new DateTime(2026, 6, 10)
        };

        var result = DomainValidator.ValidateProjectInput(dto);

        Assert.False(result.Succeeded);
        Assert.Contains("earlier", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateProjectInput_ShouldSucceed_WhenInputIsValid()
    {
        var dto = new CreateProjectDto
        {
            Name = "Apollo Launch",
            Description = "Core release plan",
            StartDate = new DateTime(2026, 6, 1),
            EndDate = new DateTime(2026, 8, 1)
        };

        var result = DomainValidator.ValidateProjectInput(dto);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void ValidateTaskInput_ShouldFail_WhenDueDateIsBeforeStartDate()
    {
        var dto = new CreateTaskDto
        {
            Title = "Build API",
            ProjectId = 1,
            StartDate = new DateTime(2026, 7, 10),
            DueDate = new DateTime(2026, 7, 5)
        };

        var result = DomainValidator.ValidateTaskInput(dto);

        Assert.False(result.Succeeded);
        Assert.Contains("earlier", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateTaskInput_ShouldFail_WhenProjectIdIsInvalid()
    {
        var dto = new CreateTaskDto
        {
            Title = "Valid Task Title",
            ProjectId = 0
        };

        var result = DomainValidator.ValidateTaskInput(dto);

        Assert.False(result.Succeeded);
    }
}
