using ClaimsModule.Application.Behaviours;
using ClaimsModule.Application.Tests.TestDoubles;
using ClaimsModule.Domain.Common.Enums;
using ClaimsModule.Domain.Common.Results;
using FluentValidation;

namespace ClaimsModule.Application.Tests.Behaviours;

public class ValidationBehaviourTests
{
    #region Handle tests

    // Async rules share the request's DbContext, which throws if a second operation starts before the first ends.
    // Each validator below fails if another one is still running when it starts, as a shared DbContext would.
    [Fact]
    public async Task Handle_SeveralAsyncValidators_RunOneAtATime()
    {
        var tracker = new OverlapTracker();
        var behaviour = new ValidationBehaviour<TestCommand, Result>(
            [new SlowAsyncValidator(tracker), new SlowAsyncValidator(tracker), new SlowAsyncValidator(tracker)]);

        var result = await behaviour.Handle(new TestCommand("Claim", 1), Next(() => { }), default);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, tracker.MaxRunning);
    }

    [Fact]
    public async Task Handle_NoValidators_CallsHandler()
    {
        var behaviour = new ValidationBehaviour<TestCommand, Result>([]);
        bool handlerCalled = false;

        var result = await behaviour.Handle(new TestCommand("", 0), Next(() => handlerCalled = true), default);

        Assert.True(handlerCalled);
        Assert.True(result.IsSuccess);
    }

    // BVA on the test validators: Amount 1 is the smallest valid value.
    [Fact]
    public async Task Handle_ValidRequest_CallsHandler()
    {
        var behaviour = new ValidationBehaviour<TestCommand, Result>(
            [new TestCommandValidator(), new TestCommandAmountValidator()]);
        bool handlerCalled = false;

        var result = await behaviour.Handle(new TestCommand("Claim", 1), Next(() => handlerCalled = true), default);

        Assert.True(handlerCalled);
        Assert.True(result.IsSuccess);
    }

    // Spec 8 and 10.4: a failed rule stops the request with a validation error tied to its field.
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Handle_InvalidRequest_ReturnsFieldErrorWithoutCallingHandler(string name)
    {
        var behaviour = new ValidationBehaviour<TestCommand, Result>([new TestCommandValidator()]);
        bool handlerCalled = false;

        var result = await behaviour.Handle(new TestCommand(name, 1), Next(() => handlerCalled = true), default);

        Assert.False(handlerCalled);
        var error = Assert.Single(result.Errors);
        Assert.Equal("Test.Name.Required", error.Code);
        Assert.Equal("Name is required.", error.Description);
        Assert.Equal(ErrorType.Validation, error.Type);
        Assert.Equal(nameof(TestCommand.Name), error.Field);
    }

    // Every broken rule is reported at once, from every validator of the request.
    // BVA: Amount 0 is the largest invalid value.
    [Fact]
    public async Task Handle_SeveralValidatorsFail_ReturnsAllErrors()
    {
        var behaviour = new ValidationBehaviour<TestCommand, Result>(
            [new TestCommandValidator(), new TestCommandAmountValidator()]);

        var result = await behaviour.Handle(new TestCommand("", 0), Next(() => { }), default);

        Assert.Equal(
            ["Test.Name.Required", "Test.Amount.NotPositive"],
            result.Errors.Select(e => e.Code).ToArray());
    }

    // Spec 8 Warning rules don't block; the handler records them as validation issues instead.
    [Fact]
    public async Task Handle_OnlyWarningRuleFails_CallsHandler()
    {
        var behaviour = new ValidationBehaviour<TestCommand, Result>([new TestCommandWarningValidator()]);
        bool handlerCalled = false;

        var result = await behaviour.Handle(new TestCommand("Claim", 500), Next(() => handlerCalled = true), default);

        Assert.True(handlerCalled);
        Assert.True(result.IsSuccess);
    }

    // A request that returns a value gets a failed Result<T> of the same type.
    [Fact]
    public async Task Handle_InvalidQuery_ReturnsFailedResultOfT()
    {
        var behaviour = new ValidationBehaviour<TestQuery, Result<string>>([new TestQueryValidator()]);

        var result = await behaviour.Handle(new TestQuery(""), () => Task.FromResult(Result.Success("value")), default);

        Assert.True(result.IsFailure);
        Assert.Equal("Test.Name.Required", result.Error.Code);
    }

    #endregion

    private static MediatR.RequestHandlerDelegate<Result> Next(Action onCalled) => () =>
    {
        onCalled();
        return Task.FromResult(Result.Success());
    };

    private sealed class OverlapTracker
    {
        private int _running;
        private int _maxRunning;

        public int MaxRunning => Volatile.Read(ref _maxRunning);

        public async Task<bool> RunAsync()
        {
            int running = Interlocked.Increment(ref _running);
            InterlockedMax(ref _maxRunning, running);

            // Gives up the thread, as a database call would, so parallel validators would overlap here.
            await Task.Delay(TimeSpan.FromMilliseconds(OverlapWindowMilliseconds));

            Interlocked.Decrement(ref _running);
            return true;
        }

        private static void InterlockedMax(ref int target, int value)
        {
            int current;
            while ((current = Volatile.Read(ref target)) < value
                   && Interlocked.CompareExchange(ref target, value, current) != current)
            {
            }
        }
    }

    private sealed class SlowAsyncValidator : AbstractValidator<TestCommand>
    {
        public SlowAsyncValidator(OverlapTracker tracker) =>
            RuleFor(c => c.Name).MustAsync(async (_, _) => await tracker.RunAsync());
    }

    /// <summary>Long enough for parallel validators to overlap reliably, short enough to keep the test fast.</summary>
    private const int OverlapWindowMilliseconds = 20;
}
