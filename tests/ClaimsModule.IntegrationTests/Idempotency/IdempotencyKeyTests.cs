using ClaimsModule.API.Idempotency;
using Microsoft.Extensions.Primitives;

namespace ClaimsModule.IntegrationTests.Idempotency;

/// <summary>The header format (decisions.md B26). Plain unit tests of an API class: no host, no database.</summary>
public class IdempotencyKeyTests
{
    #region TryRead tests

    // Boundary values: 1 and 200 characters are the shortest and longest keys.
    [Theory]
    [InlineData(1)]
    [InlineData(36)]
    [InlineData(IdempotencyKey.MaxLength)]
    public void TryRead_LengthWithinLimits_ReturnsKey(int length)
    {
        string value = new('k', length);

        Assert.True(IdempotencyKey.TryRead(new StringValues(value), out string key));
        Assert.Equal(value, key);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(IdempotencyKey.MaxLength + 1)]
    public void TryRead_LengthOutsideLimits_ReturnsFalse(int length)
    {
        Assert.False(IdempotencyKey.TryRead(new StringValues(new string('k', length)), out _));
    }

    // Boundary values of the allowed range: '!' (0x21) and '~' (0x7E) pass; space, DEL and non-ASCII don't.
    [Theory]
    [InlineData("a!b", true)]
    [InlineData("a~b", true)]
    [InlineData("3f2b8c1e-7d4a-4b6e-9a51-0c2d7e8f9a10", true)]
    [InlineData("a b", false)]
    [InlineData("a\u007Fb", false)]
    [InlineData("a\tb", false)]
    [InlineData("ключ", false)]
    public void TryRead_Characters_OnlyPrintableAsciiAllowed(string value, bool expected)
    {
        Assert.Equal(expected, IdempotencyKey.TryRead(new StringValues(value), out _));
    }

    [Fact]
    public void TryRead_TwoHeaderValues_ReturnsFalse()
    {
        Assert.False(IdempotencyKey.TryRead(new StringValues(["one", "two"]), out _));
    }

    #endregion
}
