namespace WarehousePlatform.BuildingBlocks.Domain;

/// <summary>
/// Marks the consistency boundary of a change. Raised domain events are collected here and
/// dispatched by the infrastructure (in-module now; via the outbox for external events later).
/// </summary>
public abstract class AggregateRoot<TId> : Entity<TId>
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected AggregateRoot(TId id) : base(id) { }

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}

/// <summary>A fact that has happened in the domain. Immutable.</summary>
public interface IDomainEvent
{
    DateTimeOffset OccurredAtUtc { get; }
}
