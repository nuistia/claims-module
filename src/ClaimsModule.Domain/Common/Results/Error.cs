using System.Diagnostics.CodeAnalysis;
using ClaimsModule.Domain.Common.Enums;

namespace ClaimsModule.Domain.Common.Results;

/// <summary>
/// An expected failure: a stable machine-readable <see cref="Code"/>, a <see cref="Description"/> for people,
/// and its <see cref="Type"/>, which decides the HTTP status.
/// </summary>
/// <remarks>
/// Errors are values, defined once per feature in an errors catalogue such as <c>ClaimErrors</c>.
/// Codes follow <c>{Feature}.{Subject}.{Problem}</c>, for example <c>Claim.Party.NotActive</c>, and never change,
/// so the frontend and tests can rely on them.
/// </remarks>
[SuppressMessage(
    "Naming",
    "CA1716:Identifiers should not match keywords",
    Justification = "C#-only solution; 'Error' is the conventional name in the Result pattern and is only reserved in VB.NET.")]
public sealed record Error
{
    private Error(string code, string description, ErrorType type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        Code = code;
        Description = description;
        Type = type;
    }

    public string Code { get; }

    public string Description { get; }

    public ErrorType Type { get; }

    public static Error Validation(string code, string description) => new(code, description, ErrorType.Validation);

    public static Error BusinessRule(string code, string description) => new(code, description, ErrorType.BusinessRule);

    public static Error NotFound(string code, string description) => new(code, description, ErrorType.NotFound);

    public static Error Conflict(string code, string description) => new(code, description, ErrorType.Conflict);

    public static Error Forbidden(string code, string description) => new(code, description, ErrorType.Forbidden);

    public override string ToString() => $"{Code}: {Description}";
}
