namespace ClaimsModule.Domain.Common;

/// <summary>
/// Base class for entities: identity and identity-based equality.
/// </summary>
/// <remarks>
/// Cross-cutting columns (tenant, soft delete, audit timestamps and users, row version)
/// are EF Core shadow properties, so they don't appear here. See ARCHITECTURE.md, section 3.
/// </remarks>
public abstract class Entity : IEquatable<Entity>
{
    protected Entity()
    {
        Id = SequentialGuid.NewGuid();
    }

    protected Entity(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("An entity id cannot be empty.", nameof(id));
        }

        Id = id;
    }

    public Guid Id { get; private set; }

    public bool Equals(Entity? other) =>
        other is not null
        && (ReferenceEquals(this, other) || (GetType() == other.GetType() && Id == other.Id));

    public override bool Equals(object? obj) => Equals(obj as Entity);

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
