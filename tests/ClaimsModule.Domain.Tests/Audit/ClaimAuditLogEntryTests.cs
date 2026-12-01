using ClaimsModule.Domain.Audit;

namespace ClaimsModule.Domain.Tests.Audit;

public class ClaimAuditLogEntryTests
{
    #region Create tests

    // Spec 9.8: every column of the audit entry is kept as given.
    [Fact]
    public void Create_StoresAllFields()
    {
        var claimId = Guid.NewGuid();
        var relatedId = Guid.NewGuid();
        var correlationId = Guid.NewGuid();

        var entry = ClaimAuditLogEntry.Create(
            claimId,
            AuditEventTypes.StatusChanged,
            "Status changed from Draft to Open.",
            TestData.Now,
            TestData.HandlerId,
            correlationId,
            relatedId,
            "Claim",
            "\"Draft\"",
            "\"Open\"");

        Assert.Equal(claimId, entry.ClaimId);
        Assert.Equal("STATUS_CHANGED", entry.EventType);
        Assert.Equal("Status changed from Draft to Open.", entry.Description);
        Assert.Equal(TestData.Now, entry.CreatedAt);
        Assert.Equal(TestData.HandlerId, entry.CreatedByUserId);
        Assert.Equal(correlationId, entry.CorrelationId);
        Assert.Equal(relatedId, entry.RelatedEntityId);
        Assert.Equal("Claim", entry.RelatedEntityType);
        Assert.Equal("\"Draft\"", entry.OldValue);
        Assert.Equal("\"Open\"", entry.NewValue);
    }

    // Spec 9.8 CreatedByUserId "user or system actor": background jobs write entries with no user.
    [Fact]
    public void Create_SystemActor_HasNoUser()
    {
        var entry = ClaimAuditLogEntry.Create(
            Guid.NewGuid(), AuditEventTypes.SlaBreachDetected, "Claim not updated for 48 hours.", TestData.Now, createdByUserId: null, correlationId: null);

        Assert.Null(entry.CreatedByUserId);
        Assert.Null(entry.OldValue);
        Assert.Null(entry.NewValue);
        Assert.Null(entry.RelatedEntityId);
    }

    // Spec 9.8: ClaimId, EventType and Description are required.
    [Fact]
    public void Create_EmptyClaimId_Throws()
    {
        Assert.Throws<ArgumentException>(() => ClaimAuditLogEntry.Create(
            Guid.Empty, AuditEventTypes.ClaimCreated, "Created.", TestData.Now, TestData.HandlerId, null));
    }

    [Theory]
    [InlineData("", "Created.")]
    [InlineData(AuditEventTypes.ClaimCreated, " ")]
    public void Create_BlankEventTypeOrDescription_Throws(string eventType, string description)
    {
        Assert.ThrowsAny<ArgumentException>(() => ClaimAuditLogEntry.Create(
            Guid.NewGuid(), eventType, description, TestData.Now, TestData.HandlerId, null));
    }

    #endregion
}
