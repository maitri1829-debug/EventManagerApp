using EventManagement.Domain.Enums;
using EventManagement.Domain.Exceptions;

namespace EventManagement.Domain.Entities;

/// <summary>
/// An event run by XYZ Events. Lifecycle: Draft -> Published -> (Cancelled | Completed).
/// All business rules about the event itself live here.
/// </summary>
public class Event
{
    private Event() { } // EF Core

    public Event(string title, string description, EventCategory category, string venue,
                 DateTime startUtc, DateTime endUtc, int capacity, string organiserId, DateTime createdUtc)
    {
        if (string.IsNullOrWhiteSpace(organiserId))
            throw new DomainException("An event must have an organiser.");

        Apply(title, description, category, venue, startUtc, endUtc, capacity);
        OrganiserId = organiserId;
        CreatedUtc = createdUtc;
        Status = EventStatus.Draft;
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Title { get; private set; } = "";
    public string Description { get; private set; } = "";
    public EventCategory Category { get; private set; }
    public string Venue { get; private set; } = "";
    public DateTime StartUtc { get; private set; }
    public DateTime EndUtc { get; private set; }
    public int Capacity { get; private set; }
    public EventStatus Status { get; private set; }
    public string OrganiserId { get; private set; } = "";
    public DateTime CreatedUtc { get; private set; }

    /// <summary>
    /// Optimistic concurrency token. Every booking change "touches" the event so two people
    /// grabbing the last seat at the same time cannot both succeed.
    /// </summary>
    public int Version { get; private set; }

    public ICollection<Booking> Bookings { get; private set; } = new List<Booking>();

    public bool IsOpenForBooking(DateTime nowUtc) => Status == EventStatus.Published && StartUtc > nowUtc;

    public void Update(string title, string description, EventCategory category, string venue,
                       DateTime startUtc, DateTime endUtc, int capacity)
    {
        if (Status is EventStatus.Cancelled or EventStatus.Completed)
            throw new DomainException($"A {Status.ToString().ToLowerInvariant()} event cannot be edited.");

        Apply(title, description, category, venue, startUtc, endUtc, capacity);
        Touch();
    }

    public void Publish(DateTime nowUtc)
    {
        if (Status != EventStatus.Draft)
            throw new DomainException("Only draft events can be published.");
        if (StartUtc <= nowUtc)
            throw new DomainException("An event that has already started cannot be published.");

        Status = EventStatus.Published;
        Touch();
    }

    public void Cancel()
    {
        if (Status == EventStatus.Cancelled) throw new DomainException("The event is already cancelled.");
        if (Status == EventStatus.Completed) throw new DomainException("A completed event cannot be cancelled.");

        Status = EventStatus.Cancelled;
        Touch();
    }

    public void Complete(DateTime nowUtc)
    {
        if (Status != EventStatus.Published) throw new DomainException("Only published events can be completed.");
        if (EndUtc > nowUtc) throw new DomainException("The event has not finished yet.");

        Status = EventStatus.Completed;
        Touch();
    }

    public void Touch() => Version++;

    private void Apply(string title, string description, EventCategory category, string venue,
                       DateTime startUtc, DateTime endUtc, int capacity)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new DomainException("Title is required.");
        if (string.IsNullOrWhiteSpace(venue)) throw new DomainException("Venue is required.");
        if (endUtc <= startUtc) throw new DomainException("End time must be after the start time.");
        if (capacity < 1) throw new DomainException("Capacity must be at least 1.");

        Title = title.Trim();
        Description = (description ?? "").Trim();
        Category = category;
        Venue = venue.Trim();
        StartUtc = startUtc;
        EndUtc = endUtc;
        Capacity = capacity;
    }
}
