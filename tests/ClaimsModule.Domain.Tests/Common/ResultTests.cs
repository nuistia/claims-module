using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Domain.Tests.Common;

public class ResultTests
{
    private static readonly Error First = Error.BusinessRule("Test.First", "First problem.");
    private static readonly Error Second = Error.NotFound("Test.Second", "Second problem.");

    private static Result<int> ReturnValue(int value) => value;

    private static Result<int> ReturnError() => First;

    private static Result ReturnPlainError() => First;

    #region Success tests

    [Fact]
    public void Success_HasNoErrors()
    {
        var result = Result.Success();

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Success_ReadingError_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Result.Success().Error);
    }

    [Fact]
    public void Success_WithValue_ExposesValue()
    {
        var result = Result.Success(42);

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
    }

    #endregion

    #region Failure tests

    [Fact]
    public void Failure_SingleError_ExposesIt()
    {
        var result = Result.Failure(First);

        Assert.True(result.IsFailure);
        Assert.Equal(First, result.Error);
        Assert.Equal(new[] { First }, result.Errors);
    }

    // BR-ST-03: a failed check returns every blocking condition, in order.
    [Fact]
    public void Failure_SeveralErrors_KeepsAllInOrder()
    {
        var result = Result.Failure(new[] { First, Second });

        Assert.Equal(new[] { First, Second }, result.Errors);
        Assert.Equal(First, result.Error);
    }

    [Fact]
    public void Failure_WithValueType_ReadingValue_Throws()
    {
        var result = Result.Failure<int>(First);

        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Failure_EmptyErrorList_Throws()
    {
        Assert.Throws<ArgumentException>(() => Result.Failure(Array.Empty<Error>()));
    }

    [Fact]
    public void Failure_NullError_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Result.Failure((Error)null!));
    }

    #endregion

    #region Constructor tests

    // The public constructor only creates failures, so it can't produce a success without a value.
    [Fact]
    public void Constructor_WithErrors_CreatesFailure()
    {
        var error = Error.Validation("A.B", "x");

        var result = new Result<int>([error]);

        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
    }

    [Fact]
    public void Constructor_WithoutErrors_Throws()
    {
        Assert.Throws<ArgumentException>(() => new Result<int>([]));
    }

    #endregion

    #region Implicit conversion tests

    [Fact]
    public void ImplicitConversion_FromValue_IsSuccess()
    {
        var result = ReturnValue(7);

        Assert.True(result.IsSuccess);
        Assert.Equal(7, result.Value);
    }

    [Fact]
    public void ImplicitConversion_FromError_IsFailure()
    {
        Assert.Equal(First, ReturnError().Error);
        Assert.Equal(First, ReturnPlainError().Error);
    }

    #endregion

    #region Combine tests

    // BR-ST-03: all failed conditions are reported, not only the first.
    [Fact]
    public void Combine_SomeFailures_ReturnsEveryErrorInOrder()
    {
        var result = Result.Combine(Result.Success(), Result.Failure(First), Result.Success(), Result.Failure(Second));

        Assert.True(result.IsFailure);
        Assert.Equal(new[] { First, Second }, result.Errors);
    }

    [Fact]
    public void Combine_AllSuccess_IsSuccess()
    {
        Assert.True(Result.Combine(Result.Success(), Result.Success()).IsSuccess);
    }

    [Fact]
    public void Combine_NoResults_IsSuccess()
    {
        Assert.True(Result.Combine().IsSuccess);
    }

    #endregion
}
