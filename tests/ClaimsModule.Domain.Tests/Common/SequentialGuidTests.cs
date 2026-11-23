using System.Data.SqlTypes;
using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Tests.Common;

public class SequentialGuidTests
{
    #region NewGuid tests

    // Spec 15.1: sequential GUIDs, to avoid index fragmentation. SqlGuid compares the way SQL Server does.
    [Fact]
    public void NewGuid_ManyInARow_IncreaseInSqlServerOrder()
    {
        var guids = Enumerable.Range(0, 1_000).Select(_ => SequentialGuid.NewGuid()).ToList();

        for (var i = 1; i < guids.Count; i++)
        {
            Assert.True(new SqlGuid(guids[i - 1]).CompareTo(new SqlGuid(guids[i])) < 0, $"GUID {i} is not greater than GUID {i - 1}.");
        }
    }

    [Fact]
    public void NewGuid_ManyInARow_AreUniqueAndNotEmpty()
    {
        var guids = Enumerable.Range(0, 10_000).Select(_ => SequentialGuid.NewGuid()).ToList();

        Assert.DoesNotContain(Guid.Empty, guids);
        Assert.Equal(guids.Count, guids.Distinct().Count());
    }

    #endregion
}
