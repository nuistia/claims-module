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

        var context = new ValidationContext<TRequest>(request);
        var results = await Task.WhenAll(_validators.Select(v => v.ValidateAsync(context, cancellationToken)));

        var errors = results
            .SelectMany(result => result.Errors)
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
