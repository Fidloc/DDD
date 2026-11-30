using Reservations.Application.ReadModels;

namespace Reservations.Application.Queries;

public sealed class ReservationQueueQueries
{
    private readonly ReservationQueueProjector projector;

    public ReservationQueueQueries(ReservationQueueProjector projector)
    {
        ArgumentNullException.ThrowIfNull(projector);
        this.projector = projector;
    }

    public IReadOnlyList<ReservationQueueItem> GetQueue(string? status = null, Guid? zoneId = null) =>
        projector.CurrentRows
            .Where(row =>
                (status is null || row.Status == status) &&
                (zoneId is null || row.ZoneId == zoneId))
            .OrderBy(row => row.SlotStart)
            .ThenBy(row => row.ReservationId)
            .ToArray();

    public ReservationQueueItem? FindByReservation(Guid reservationId) =>
        projector.CurrentRows.SingleOrDefault(row => row.ReservationId == reservationId);
}
