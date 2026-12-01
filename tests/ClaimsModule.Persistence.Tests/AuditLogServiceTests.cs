using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Persistence.Audit;
using ClaimsModule.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Persistence.Tests;

/// <summary>Adding to the change tracker opens no connection, so these tests need no database.</summary>
public class AuditLogServiceTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid CorrelationId = Guid.NewGuid();

    #region Add tests

    // Spec 14.2: every entry carries the acting user and the request's CorrelationId.
    [Fact]
    public void Add_StampsCurrentUserAndCorrelationIdAndKeepsCallerValues()
    {
        using var context = CreateContext();
        var service = new AuditLogService(context, new FixedUser(UserId), new FixedCorrelation(CorrelationId));
        var claimId = Guid.NewGuid();
        var relatedId = Guid.NewGuid();
        var occurredAt = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

        service.Add(new AuditEntry(claimId, AuditEventTypes.PartyAdded, "Claimant party added.", occurredAt)
        {
            RelatedEntityId = relatedId,
            RelatedEntityType = "ClaimParty",
            OldValue = "{}",
            NewValue = "{\"partyRole\":\"Claimant\"}",
        });

        var tracked = Assert.Single(context.ChangeTracker.Entries<ClaimAuditLogEntry>());
        Assert.Equal(EntityState.Added, tracked.State);
        var entry = tracked.Entity;
        Assert.Equal(claimId, entry.ClaimId);
        Assert.Equal(AuditEventTypes.PartyAdded, entry.EventType);
        Assert.Equal("Claimant party added.", entry.Description);
        Assert.Equal(occurredAt, entry.CreatedAt);
        Assert.Equal(UserId, entry.CreatedByUserId);
        Assert.Equal(CorrelationId, entry.CorrelationId);
        Assert.Equal(relatedId, entry.RelatedEntityId);
        Assert.Equal("ClaimParty", entry.RelatedEntityType);
        Assert.Equal("{}", entry.OldValue);
        Assert.Equal("{\"partyRole\":\"Claimant\"}", entry.NewValue);
    }

    // A background job has no user and no request: both stay null.
    [Fact]
    public void Add_WithoutUserOrRequest_LeavesUserAndCorrelationIdNull()
    {
        using var context = CreateContext();
        var service = new AuditLogService(context, new FixedUser(null), new FixedCorrelation(null));

        service.Add(new AuditEntry(Guid.NewGuid(), AuditEventTypes.SlaBreachDetected, "Claim has not been updated in 48 hours", DateTimeOffset.UtcNow));

        var entry = Assert.Single(context.ChangeTracker.Entries<ClaimAuditLogEntry>()).Entity;
        Assert.Null(entry.CreatedByUserId);
        Assert.Null(entry.CorrelationId);
    }

    // Spec 14.2: timestamps are stored in UTC, whatever offset the caller used.
    [Fact]
    public void Add_NonUtcTime_StoresUtc()
    {
        using var context = CreateContext();
        var service = new AuditLogService(context, new FixedUser(UserId), new FixedCorrelation(CorrelationId));
        var kyivTime = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.FromHours(2));

        service.Add(new AuditEntry(Guid.NewGuid(), AuditEventTypes.ClaimCreated, "Claim created.", kyivTime));

        var entry = Assert.Single(context.ChangeTracker.Entries<ClaimAuditLogEntry>()).Entity;
        Assert.Equal(TimeSpan.Zero, entry.CreatedAt.Offset);
        Assert.Equal(kyivTime.UtcDateTime, entry.CreatedAt.UtcDateTime);
    }

    #endregion

    private static ClaimsDbContext CreateContext() =>
        new(
            new DbContextOptionsBuilder<ClaimsDbContext>().UseSqlServer("Server=unused;Database=unused").Options,
            new FixedUser(UserId));

    private sealed class FixedUser(Guid? userId) : ICurrentUser
    {
        public Guid? UserId => userId;

        public UserRole? Role => null;

        public Guid OrganizationEntityId => SeedData.OrganizationEntityId;
    }

    private sealed class FixedCorrelation(Guid? correlationId) : ICorrelationContext
    {
        public Guid? CorrelationId => correlationId;
    }
}
