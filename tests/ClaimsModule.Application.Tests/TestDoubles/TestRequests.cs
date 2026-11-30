using ClaimsModule.Application.Messaging;
using FluentValidation;

namespace ClaimsModule.Application.Tests.TestDoubles;

/// <summary>A command without a return value, for pipeline tests.</summary>
public sealed record TestCommand(string Name, int Amount) : ICommand;

/// <summary>A query with a return value, for pipeline tests of <c>Result&lt;T&gt;</c>.</summary>
public sealed record TestQuery(string Name) : IQuery<string>;

internal sealed class TestCommandValidator : AbstractValidator<TestCommand>
{
    public TestCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty().WithErrorCode("Test.Name.Required").WithMessage("Name is required.");
    }
}

internal sealed class TestCommandAmountValidator : AbstractValidator<TestCommand>
{
    public TestCommandAmountValidator()
    {
        RuleFor(c => c.Amount).GreaterThan(0).WithErrorCode("Test.Amount.NotPositive").WithMessage("Amount must be greater than zero.");
    }
}

/// <summary>A rule with Warning severity: spec 8 warnings must not block the request.</summary>
internal sealed class TestCommandWarningValidator : AbstractValidator<TestCommand>
{
    public TestCommandWarningValidator()
    {
        RuleFor(c => c.Amount).LessThan(100).WithSeverity(Severity.Warning).WithMessage("Large amount.");
    }
}

internal sealed class TestQueryValidator : AbstractValidator<TestQuery>
{
    public TestQueryValidator()
    {
        RuleFor(q => q.Name).NotEmpty().WithErrorCode("Test.Name.Required").WithMessage("Name is required.");
    }
}
