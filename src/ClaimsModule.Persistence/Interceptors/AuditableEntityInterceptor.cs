using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Reserves;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ClaimsModule.Persistence.Interceptors;

/// <summary>
/// Fills the cross-cutting columns before every save (ARCHITECTURE.md, section 3):
/// tenant and created columns on insert, modified columns on update, and turns deletes into soft deletes.
/// </summary>
internal sealed class AuditableEntityInterceptor : SaveChangesInterceptor
{
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;

    public AuditableEntityInterceptor(ICurrentUser currentUser, TimeProvider timeProvider)
    {
        _currentUser = currentUser;
        _timeProvider = timeProvider;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ApplyAuditRules(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ApplyAuditRules(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyAuditRules(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var now = _timeProvider.GetUtcNow();
        var userId = _currentUser.UserId;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            // The claim-number counter has no cross-cutting columns (decisions.md D12).
            if (entry.Metadata.FindProperty(ShadowProperties.IsDeleted) is null)
            {
                continue;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    OnAdded(entry, now, userId);
                    break;
                case EntityState.Modified:
                    EnsureMayChange(entry);
                    OnModified(entry, now, userId);
                    break;
                case EntityState.Deleted:
                    EnsureMayChange(entry);
                    OnDeleted(entry, now, userId);
                    break;
            }
        }
    }

    private void OnAdded(EntityEntry entry, DateTimeOffset now, Guid? userId)
    {
        var organization = entry.Property(ShadowProperties.OrganizationEntityId);
        if ((Guid)organization.CurrentValue! == Guid.Empty)
        {
            organization.CurrentValue = _currentUser.OrganizationEntityId;
        }

        // ClaimAuditLogEntry sets its own business CreatedAt (decisions.md D7).
        var createdAt = entry.Property(ShadowProperties.CreatedAt);
        if (createdAt.Metadata.IsShadowProperty())
        {
            createdAt.CurrentValue = now;
        }

        // UpdatedAt starts equal to CreatedAt, so "not touched for 48 hours" needs no NULL check (decisions.md D13).
        entry.Property(ShadowProperties.UpdatedAt).CurrentValue = now;
        entry.Property(ShadowProperties.UserCreated).CurrentValue = userId;
        entry.Property(ShadowProperties.UserModified).CurrentValue = userId;
    }

    private static void OnModified(EntityEntry entry, DateTimeOffset now, Guid? userId)
    {
        entry.Property(ShadowProperties.UpdatedAt).CurrentValue = now;
        entry.Property(ShadowProperties.UserModified).CurrentValue = userId;
    }

    private static void OnDeleted(EntityEntry entry, DateTimeOffset now, Guid? userId)
    {
        entry.State = EntityState.Modified;
        entry.Property(ShadowProperties.IsDeleted).CurrentValue = true;
        entry.Property(ShadowProperties.DeletedAt).CurrentValue = now;
        OnModified(entry, now, userId);
    }

    /// <summary>
    /// The audit log is append-only (BR-A-01; decisions.md T5), and reserve history is never deleted
    /// (spec 9.6). Breaking either is a programming error, so it throws instead of returning a Result.
    /// </summary>
    private static void EnsureMayChange(EntityEntry entry)
    {
        if (entry.Entity is ClaimAuditLogEntry)
        {
            throw new InvalidOperationException("Audit log entries are append-only; they can't be updated or deleted.");
        }

        if (entry.Entity is ReserveTransaction && entry.State == EntityState.Deleted)
        {
            throw new InvalidOperationException("Reserve history is append-only; a transaction can't be deleted.");
        }
    }
}
