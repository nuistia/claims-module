namespace ClaimsModule.Domain.Common.Enums;

/// <summary>
/// The kind of an expected failure. The API maps it to an HTTP status:
/// Validation and BusinessRule → 422, NotFound → 404, Conflict → 409, Forbidden → 403.
/// </summary>
public enum ErrorType
{
    /// <summary>The input is invalid, for example a person party without a name.</summary>
    Validation,

    /// <summary>The input is valid but a business rule forbids the operation in the current state.</summary>
    BusinessRule,

    /// <summary>The thing the operation refers to doesn't exist (or isn't visible to the caller).</summary>
    NotFound,

    /// <summary>The operation clashes with the current state, for example a duplicate.</summary>
    Conflict,

    /// <summary>The caller's role doesn't allow the operation.</summary>
    Forbidden,
}
