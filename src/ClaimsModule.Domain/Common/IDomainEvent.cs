using MediatR;

namespace ClaimsModule.Domain.Common;

/// <summary>
/// Something that happened in the domain. Aggregates collect these, and the Unit of Work
/// publishes them through MediatR inside the same transaction (ARCHITECTURE.md, section 4.2).
/// </summary>
public interface IDomainEvent : INotification
{
    DateTimeOffset OccurredAt { get; }
}
