using ClaimsModule.Domain.Common.Results;
using FluentValidation;
using MediatR;

namespace ClaimsModule.Application.Behaviours;

/// <summary>
/// Runs every FluentValidation validator of the request before its handler (spec 8: validators on MediatR
/// commands). If any rule fails, the handler is not called and a failed <see cref="Result"/> comes back,
/// which the API turns into the 422 body of spec 10.4.
/// </summary>
/// <remarks>
/// Only rules with <see cref="Severity.Error"/> block. Spec 8 also lists Warning rules (for example "no policy
/// linked"); those don't stop the request, the handler records them as validation issues on the claim.
/// </remarks>
internal sealed class ValidationBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;

    public ValidationBehaviour(IEnumerable<IValidator<TRequest>> validators)
    {
        _validators = validators;
    }

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        if (!_validators.Any())
        {
            return await next();
        }

        // One validator at a time, never Task.WhenAll: async rules query the request's scoped DbContext, which allows
        // only one operation at a time, and the validation context is shared and not thread-safe (ai-corrections #17).
        var context = new ValidationContext<TRequest>(request);
        var failures = new List<FluentValidation.Results.ValidationFailure>();
        foreach (var validator in _validators)
        {
            var result = await validator.ValidateAsync(context, cancellationToken);
            failures.AddRange(result.Errors);
        }

        var errors = failures
            .Where(failure => failure.Severity == Severity.Error)
            .Select(failure => Error.Validation(failure.ErrorCode, failure.ErrorMessage).ForField(failure.PropertyName))
            .Distinct()
            .ToList();

        if (errors.Count == 0)
        {
            return await next();
        }

        // TResponse is Result or Result<T>. For Result<T> the behaviour doesn't know T, so it calls the public
        // Result<T>(errors) constructor through Activator (decisions.md A15).
        return typeof(TResponse) == typeof(Result)
            ? (TResponse)Result.Failure(errors)
            : (TResponse)Activator.CreateInstance(typeof(TResponse), errors)!;
    }
}
