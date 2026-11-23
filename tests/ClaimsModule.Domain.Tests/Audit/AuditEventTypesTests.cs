using ClaimsModule.Domain.Audit;

namespace ClaimsModule.Domain.Tests.Audit;

public class AuditEventTypesTests
{
    #region Constants tests

    // Spec 14.1: the event type names must be exactly the spec's strings.
    [Theory]
    [InlineData(AuditEventTypes.ClaimCreated, "CLAIM_CREATED")]
    [InlineData(AuditEventTypes.StatusChanged, "STATUS_CHANGED")]
    [InlineData(AuditEventTypes.PartyAdded, "PARTY_ADDED")]
    [InlineData(AuditEventTypes.PartyRemoved, "PARTY_REMOVED")]
    [InlineData(AuditEventTypes.ReserveCreated, "RESERVE_CREATED")]
    [InlineData(AuditEventTypes.ReserveAutoApproved, "RESERVE_AUTO_APPROVED")]
    [InlineData(AuditEventTypes.ReserveApproved, "RESERVE_APPROVED")]
    [InlineData(AuditEventTypes.ReserveRejected, "RESERVE_REJECTED")]
    [InlineData(AuditEventTypes.ReserveRetracted, "RESERVE_RETRACTED")]
    [InlineData(AuditEventTypes.GlPostingSimulated, "GL_POSTING_SIMULATED")]
    [InlineData(AuditEventTypes.GlPostingFailed, "GL_POSTING_FAILED")]
    [InlineData(AuditEventTypes.DocumentUploaded, "DOCUMENT_UPLOADED")]
    [InlineData(AuditEventTypes.ClaimClosed, "CLAIM_CLOSED")]
    [InlineData(AuditEventTypes.ClaimReopened, "CLAIM_REOPENED")]
    [InlineData(AuditEventTypes.SlaBreachDetected, "SLA_BREACH_DETECTED")]
    [InlineData(AuditEventTypes.ValidationIssueAdded, "VALIDATION_ISSUE_ADDED")]
    public void Constant_MatchesSpecEventName(string actual, string expected)
    {
        Assert.Equal(expected, actual);
    }

    // Spec 9.8: EventType is NVARCHAR(100).
    [Fact]
    public void Constants_FitColumnLength()
    {
        var values = typeof(AuditEventTypes).GetFields()
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!);

        Assert.All(values, v => Assert.True(v.Length <= AuditEventTypes.MaxLength));
    }

    #endregion
}
