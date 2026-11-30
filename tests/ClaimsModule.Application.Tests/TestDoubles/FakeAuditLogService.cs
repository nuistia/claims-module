using ClaimsModule.Application.Abstractions.Audit;

namespace ClaimsModule.Application.Tests.TestDoubles;

/// <summary>Records the entries the code under test adds, instead of saving them.</summary>
internal sealed class FakeAuditLogService : IAuditLogService
{
    public List<AuditEntry> Entries { get; } = [];

    public void Add(AuditEntry entry) => Entries.Add(entry);
}
