using Pace.Domain.Events;
using Xunit;

namespace Pace.UnitTests.Domain;

public sealed class DomainEventTests
{
    [Fact]
    public void Stores_event_identity_and_utc_occurrence_time()
    {
        var eventId = Guid.NewGuid();
        var occurredAtUtc = new DateTimeOffset(2026, 11, 5, 12, 30, 0, TimeSpan.Zero);
        var domainEvent = new TestDomainEvent(eventId, occurredAtUtc);

        Assert.Equal(eventId, domainEvent.EventId);
        Assert.Equal(occurredAtUtc, domainEvent.OccurredAtUtc);
        Assert.Equal(TimeSpan.Zero, domainEvent.OccurredAtUtc.Offset);
    }

    [Fact]
    public void Event_properties_are_immutable()
    {
        var eventType = typeof(DomainEvent);

        Assert.Null(eventType.GetProperty(nameof(DomainEvent.EventId))?.SetMethod);
        Assert.Null(eventType.GetProperty(nameof(DomainEvent.OccurredAtUtc))?.SetMethod);
    }

    [Fact]
    public void Record_equality_is_based_on_event_values()
    {
        var eventId = Guid.NewGuid();
        var occurredAtUtc = new DateTimeOffset(2026, 11, 5, 12, 30, 0, TimeSpan.Zero);
        var first = new TestDomainEvent(eventId, occurredAtUtc);
        var equal = new TestDomainEvent(eventId, occurredAtUtc);
        var different = new TestDomainEvent(Guid.NewGuid(), occurredAtUtc);

        Assert.Equal(first, equal);
        Assert.NotEqual(first, different);
    }

    private sealed record TestDomainEvent(Guid Id, DateTimeOffset Time) : DomainEvent(Id, Time);
}
