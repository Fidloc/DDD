using Reservations.Domain;

namespace Reservations.Application.ReadModels;

public sealed record ReservationQueueItem(
    Guid ReservationId,
    Guid ZoneId,
    long Revision,
    string ZoneCategory,
    Guid OrganizerId,
    DateTimeOffset SlotStart,
    DateTimeOffset SlotEnd,
    string Purpose,
    string Status,
    string? RejectionCode);

public sealed class ReservationQueueProjector
{
    private Dictionary<Guid, ReservationQueueItem> rows = [];

    internal IReadOnlyCollection<ReservationQueueItem> CurrentRows => rows.Values;

    public static IReadOnlyList<ReservationQueueItem> FromSchedule(ZoneScheduleState state, long revision)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (revision < 0)
            throw new ArgumentOutOfRangeException(nameof(revision));

        return state.Reservations
            .Select(r => new ReservationQueueItem(
                r.Id.Value,
                state.ZoneId.Value,
                revision,
                state.Zone.Category.ToString(),
                r.Organizer.Value,
                r.Slot.Start,
                r.Slot.End,
                r.Purpose.ToString(),
                r.Status.ToString(),
                r.Rejection?.Code.ToString()))
            .ToArray();
    }

    public void Apply(ReservationQueueItem image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.Revision < 0)
            throw new ArgumentOutOfRangeException(nameof(image));

        if (rows.TryGetValue(image.ReservationId, out var old))
        {
            if (image.Revision < old.Revision)
                return;

            if (image.Revision == old.Revision)
            {
                if (image != old)
                    throw new InvalidDataException("revision_conflict");
                return;
            }
        }

        rows[image.ReservationId] = image;
    }

    public void ApplyAll(IEnumerable<ReservationQueueItem> images)
    {
        ArgumentNullException.ThrowIfNull(images);
        foreach (var image in images)
            Apply(image);
    }

    public void Rebuild(IEnumerable<ReservationQueueItem> currentImages)
    {
        ArgumentNullException.ThrowIfNull(currentImages);

        var next = new ReservationQueueProjector();
        next.ApplyAll(currentImages);

        rows = next.rows;
    }
}
