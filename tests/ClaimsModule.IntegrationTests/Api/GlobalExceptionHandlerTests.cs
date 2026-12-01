using System.Text.Json;
using ClaimsModule.API.Errors;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClaimsModule.IntegrationTests.Api;

/// <summary>Runs the handler directly (no database), since a real concurrency conflict needs later features.</summary>
public class GlobalExceptionHandlerTests
{
    #region TryHandleAsync tests

    [Fact]
    public async Task TryHandleAsync_ConcurrencyConflict_Returns409()
    {
        var (status, body) = await HandleAsync(new DbUpdateConcurrencyException("stale RowVer"));

        Assert.Equal(StatusCodes.Status409Conflict, status);
        Assert.Equal("Conflict", body.GetProperty("type").GetString());
        Assert.True(body.GetProperty("errors").TryGetProperty("Concurrency", out _));
    }

    // Unexpected errors don't leak details to the caller.
    [Fact]
    public async Task TryHandleAsync_OtherException_Returns500WithoutDetails()
    {
        var (status, body) = await HandleAsync(new InvalidOperationException("secret connection detail"));

        Assert.Equal(StatusCodes.Status500InternalServerError, status);
        Assert.Equal("ServerError", body.GetProperty("type").GetString());
        Assert.DoesNotContain("secret", body.GetRawText(), StringComparison.Ordinal);
    }

    #endregion

    private static async Task<(int Status, JsonElement Body)> HandleAsync(Exception exception)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);

        bool handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        Assert.True(handled);
        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body);
        return (context.Response.StatusCode, document.RootElement.Clone());
    }
}
