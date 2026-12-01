namespace ClaimsModule.Domain.Common.Results;

/// <summary>
/// The outcome of an operation that can fail in an expected way: either success, or one or more <see cref="Error"/>s.
/// </summary>
/// <remarks>
/// Expected failures (a broken business rule, a missing item) are returned, not thrown, so they show in the
/// method signature and the caller has to handle them. Exceptions stay for programming errors
/// (<see cref="ArgumentException"/> from guards) and infrastructure failures (database, storage, concurrency).
/// </remarks>
public class Result
{
    private static readonly Result SuccessResult = new([]);

    protected Result(IReadOnlyList<Error> errors)
    {
        Errors = errors;
    }

    public bool IsSuccess => Errors.Count == 0;

    public bool IsFailure => !IsSuccess;

    /// <summary>
    /// Every error, in the order found; empty on success. Holds several errors when a check reports
    /// all broken rules at once, for example every failed closure condition (BR-ST-03).
    /// </summary>
    public IReadOnlyList<Error> Errors { get; }

    /// <summary>The first error. Only valid on a failure.</summary>
    public Error Error => IsFailure
        ? Errors[0]
        : throw new InvalidOperationException("A successful result has no error.");

    public static Result Success() => SuccessResult;

    public static Result<TValue> Success<TValue>(TValue value) => new(value);

    public static Result Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result([error]);
    }

    public static Result Failure(IEnumerable<Error> errors) => new(ToErrorList(errors));

    public static Result<TValue> Failure<TValue>(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result<TValue>([error]);
    }

    public static Result<TValue> Failure<TValue>(IEnumerable<Error> errors) => new(ToErrorList(errors));

    /// <summary>Succeeds when every result succeeds; otherwise fails with all of their errors.</summary>
    public static Result Combine(params Result[] results)
    {
        ArgumentNullException.ThrowIfNull(results);

        var errors = results.SelectMany(r => r.Errors).ToList();
        return errors.Count == 0 ? Success() : new Result(errors);
    }

    /// <summary>Lets a method that returns <see cref="Result"/> simply <c>return SomeErrors.X;</c>.</summary>
    public static implicit operator Result(Error error) => Failure(error);

    private static List<Error> ToErrorList(IEnumerable<Error> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        var list = errors.ToList();
        if (list.Count == 0)
        {
            throw new ArgumentException("A failure needs at least one error.", nameof(errors));
        }

        return list;
    }
}

/// <summary>A <see cref="Result"/> that carries a value on success.</summary>
public sealed class Result<TValue> : Result
{
    private readonly TValue? _value;

    internal Result(TValue value)
        : base([])
    {
        _value = value;
    }

    /// <summary>
    /// A failure with the given errors. Public so that generic code, such as a pipeline behaviour that only knows
    /// the response type, can create a failed <c>Result&lt;T&gt;</c>; elsewhere use <see cref="Result.Failure{TValue}(Error)"/>.
    /// </summary>
    /// <exception cref="ArgumentException">No errors were given: a failure needs at least one.</exception>
    public Result(IReadOnlyList<Error> errors)
        : base(errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.Count == 0)
        {
            throw new ArgumentException("A failure needs at least one error.", nameof(errors));
        }
    }

    /// <summary>The value. Only valid on a success.</summary>
    public TValue Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("A failed result has no value.");

    /// <summary>Lets a method simply <c>return party;</c>.</summary>
    public static implicit operator Result<TValue>(TValue value) => new(value);

    /// <summary>Lets a method simply <c>return SomeErrors.X;</c>.</summary>
    public static implicit operator Result<TValue>(Error error) => Failure<TValue>(error);
}
