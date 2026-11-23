using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Domain.Tests.Reserves;

public class PostingIdempotencyKeyTests
{
    #region Create tests

    // BR-R-06: Reserve:{ReserveId}:Change:{ChangeSequence}. Boundary 1, a random value and int.MaxValue.
    [Theory]
    [InlineData(1)]
    [InlineData(37)]
    [InlineData(int.MaxValue)]
    public void Create_ValidSequence_FollowsSpecFormat(int sequence)
    {
        var reserveId = Guid.Parse("0b9f4a52-6c1e-4f5a-9d2e-3a7b8c9d0e1f");

        Assert.Equal($"Reserve:0b9f4a52-6c1e-4f5a-9d2e-3a7b8c9d0e1f:Change:{sequence}", PostingIdempotencyKey.Create(reserveId, sequence));
    }

    // Spec 9.6: sequences start at 1. Boundary 0 and a negative value.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_SequenceBelowOne_Throws(int sequence)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PostingIdempotencyKey.Create(Guid.NewGuid(), sequence));
    }

    // Spec 9.6: the key fits NVARCHAR(200).
    [Fact]
    public void Create_LongestKey_FitsColumnLength()
    {
        Assert.True(PostingIdempotencyKey.Create(Guid.NewGuid(), int.MaxValue).Length <= PostingIdempotencyKey.MaxLength);
    }

    #endregion
}
