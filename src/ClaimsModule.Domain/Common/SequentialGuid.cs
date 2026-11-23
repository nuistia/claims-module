namespace ClaimsModule.Domain.Common;

/// <summary>
/// Creates GUIDs that sort in increasing order in SQL Server, so new rows are appended
/// to the end of the clustered index instead of fragmenting it.
/// </summary>
/// <remarks>
/// SQL Server compares a <c>UNIQUEIDENTIFIER</c> starting from its last six bytes, then bytes 8-9.
/// We keep a random GUID and overwrite those bytes with an increasing counter seeded from the clock.
/// This is the same layout EF Core's <c>SequentialGuidValueGenerator</c> and <c>NEWSEQUENTIALID()</c> produce,
/// but it runs in the domain, so an entity has its id the moment it is created
/// (domain events and audit entries need it before the database insert).
/// </remarks>
public static class SequentialGuid
{
    private static long _counter = DateTime.UtcNow.Ticks;

    public static Guid NewGuid()
    {
        Span<byte> guidBytes = stackalloc byte[16];
        Guid.NewGuid().TryWriteBytes(guidBytes);

        long value = Interlocked.Increment(ref _counter);
        Span<byte> counterBytes = stackalloc byte[8];
        BitConverter.TryWriteBytes(counterBytes, value);
        if (!BitConverter.IsLittleEndian)
        {
            counterBytes.Reverse();
        }

        // Most significant counter bytes go where SQL Server looks first (bytes 10-15), then bytes 8-9.
        guidBytes[8] = counterBytes[1];
        guidBytes[9] = counterBytes[0];
        guidBytes[10] = counterBytes[7];
        guidBytes[11] = counterBytes[6];
        guidBytes[12] = counterBytes[5];
        guidBytes[13] = counterBytes[4];
        guidBytes[14] = counterBytes[3];
        guidBytes[15] = counterBytes[2];
        
        return new Guid(guidBytes);
    }
}
