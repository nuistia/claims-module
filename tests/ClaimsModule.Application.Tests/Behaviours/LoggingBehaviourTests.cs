using ClaimsModule.Application.Behaviours;
using ClaimsModule.Application.Tests.TestDoubles;
using ClaimsModule.Domain.Common.Results;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Application.Tests.Behaviours;

public class LoggingBehaviourTests
{
    #region Handle tests

    [Fact]
    public async Task Handle_Success_LogsRequestNameAndReturnsResponse()
    {
        var logger = new CapturingLogger<LoggingBehaviour<TestCommand, Result>>();
        var behaviour = new LoggingBehaviour<TestCommand, Result>(logger);
        var response = Result.Success();

        var result = await behaviour.Handle(new TestCommand("Claim", 1), () => Task.FromResult(response), default);

        Assert.Same(response, result);
        Assert.All(logger.Entries, e => Assert.Equal(LogLevel.Information, e.Level));
        Assert.Contains(logger.Entries, e => e.Message.StartsWith("Handled TestCommand", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Handle_Failure_LogsWarningWithErrorCodes()
    {
        var logger = new CapturingLogger<LoggingBehaviour<TestCommand, Result>>();
        var behaviour = new LoggingBehaviour<TestCommand, Result>(logger);
        var response = Result.Failure([Error.Validation("A.One", "x"), Error.NotFound("A.Two", "y")]);

        var result = await behaviour.Handle(new TestCommand("Claim", 1), () => Task.FromResult(response), default);

        Assert.Same(response, result);
        var warning = Assert.Single(logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains("A.One, A.Two", warning.Message, StringComparison.Ordinal);
    }

    #endregion
}
