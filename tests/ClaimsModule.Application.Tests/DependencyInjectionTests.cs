using ClaimsModule.Application.Tests.TestDoubles;
using ClaimsModule.Domain.Common.Results;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Application.Tests;

public class DependencyInjectionTests
{
    #region AddApplication tests

    // The validation behaviour is part of the MediatR pipeline, so an invalid command never reaches its handler.
    [Fact]
    public async Task AddApplication_InvalidCommand_StopsInPipeline()
    {
        await using var provider = BuildProvider();
        var sender = provider.GetRequiredService<ISender>();

        var result = await sender.Send(new TestCommand("", 1));

        Assert.Equal("Test.Name.Required", Assert.Single(result.Errors).Code);
        Assert.False(provider.GetRequiredService<HandlerCalls>().Called);
    }

    [Fact]
    public async Task AddApplication_ValidCommand_ReachesHandler()
    {
        await using var provider = BuildProvider();
        var sender = provider.GetRequiredService<ISender>();

        var result = await sender.Send(new TestCommand("Claim", 1));

        Assert.True(result.IsSuccess);
        Assert.True(provider.GetRequiredService<HandlerCalls>().Called);
    }

    #endregion

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();

        // The test command lives in this assembly, which AddApplication doesn't scan.
        services.AddSingleton<HandlerCalls>();
        services.AddTransient<IRequestHandler<TestCommand, Result>, TestCommandHandler>();
        services.AddTransient<IValidator<TestCommand>, TestCommandValidator>();

        return services.BuildServiceProvider(validateScopes: true);
    }

    private sealed class HandlerCalls
    {
        public bool Called { get; set; }
    }

    private sealed class TestCommandHandler(HandlerCalls calls) : IRequestHandler<TestCommand, Result>
    {
        public Task<Result> Handle(TestCommand request, CancellationToken cancellationToken)
        {
            calls.Called = true;
            return Task.FromResult(Result.Success());
        }
    }
}
