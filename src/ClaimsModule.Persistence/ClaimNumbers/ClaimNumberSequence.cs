namespace ClaimsModule.Persistence.ClaimNumbers;

/// <summary>
/// The claim-number counter: one row per organisation and year (ARCHITECTURE.md, section 4.4).
/// A storage detail, so it lives in Persistence, not Domain (decisions.md D5).
/// </summary>
internal sealed class ClaimNumberSequence
{
    private ClaimNumberSequence()
    {
        // For EF Core.
    }

    public Guid OrganizationEntityId { get; private set; }

    public int Year { get; private set; }

    /// <summary>The last number handed out; the next claim gets <c>LastValue + 1</c>.</summary>
    public int LastValue { get; private set; }
}
