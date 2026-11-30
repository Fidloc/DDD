using Reservations.Application.Queries;
using Reservations.Application.ReadModels;
using Reservations.Domain;
using Xunit;
using static Coworking.Tests.Reservations.Domain.ReservationFixture;

namespace Coworking.Tests.Reservations.ReadModels;

public sealed class ReservationProjectionTests
{
    [Fact]
    public void Projection_FollowsSubmitConfirmAndCompletion_WithoutMakingDecisions()
    {
        var schedule = MeetingRoom();
        var slot = Tomorrow(10, 12);
        var reservationId = Submit(schedule, slot);
        var projector = new ReservationQueueProjector();
        var queries = new ReservationQueueQueries(projector);

        projector.ApplyAll(ReservationQueueProjector.FromSchedule(schedule.ToState(), 1));
        Assert.Equal("Requested", queries.FindByReservation(reservationId.Value)!.Status);

        schedule.Confirm(reservationId, Manager, null, Now);
        Assert.Equal("Requested", Assert.Single(queries.GetQueue()).Status);

        var confirmed = ReservationQueueProjector.FromSchedule(schedule.ToState(), 2);
        projector.ApplyAll(confirmed);
        projector.ApplyAll(confirmed);
        projector.Apply(confirmed.Single() with { Revision = 1, Status = "Requested" });

        Assert.Equal("Confirmed", Assert.Single(queries.GetQueue("Confirmed")).Status);

        schedule.RecordUsageStarted(reservationId, slot.Start.AddMinutes(5));
        schedule.RecordUsageCompleted(reservationId, slot.Start.AddMinutes(30));

        var completed = ReservationQueueProjector.FromSchedule(schedule.ToState(), 3);
        projector.ApplyAll(completed);

        var row = Assert.Single(queries.GetQueue("Completed"));
        Assert.Equal(3L, row.Revision);

        Assert.Throws<InvalidDataException>(() =>
            projector.Apply(row with { Status = "Cancelled" }));

        projector.Rebuild(completed);
        Assert.Equal(row, Assert.Single(queries.GetQueue()));
        Assert.Equal(ReservationStatus.Completed, schedule.Get(reservationId).Status);
    }

    [Fact]
    public void Queries_FilterByStatusAndZone_AndRebuildReplacesQueueAtomically()
    {
        var meeting = MeetingRoom();
        var confirmedId = Confirmed(meeting, Tomorrow(10, 11));

        var lab = Laboratory();
        var rejectedId = Submit(lab, Tomorrow(12, 14), ReservationPurpose.LaboratoryWork);
        lab.Confirm(rejectedId, Manager, null, Now);

        var projector = new ReservationQueueProjector();
        var queries = new ReservationQueueQueries(projector);

        projector.ApplyAll(ReservationQueueProjector.FromSchedule(meeting.ToState(), 1));
        projector.ApplyAll(ReservationQueueProjector.FromSchedule(lab.ToState(), 1));

        Assert.Equal(2, queries.GetQueue().Count);

        var labRow = Assert.Single(queries.GetQueue(zoneId: lab.ZoneId.Value));
        Assert.Equal("Rejected", labRow.Status);
        Assert.Equal("BriefingNotValid", labRow.RejectionCode);

        var confirmedRow = Assert.Single(queries.GetQueue(status: "Confirmed"));
        Assert.Equal(confirmedId.Value, confirmedRow.ReservationId);

        var updatedLabRows = ReservationQueueProjector.FromSchedule(lab.ToState(), 2);
        projector.Rebuild(updatedLabRows);

        Assert.Equal(updatedLabRows.Single(), Assert.Single(queries.GetQueue()));
        Assert.Null(queries.FindByReservation(confirmedId.Value));

        Assert.Throws<InvalidDataException>(() =>
            projector.Rebuild([updatedLabRows.Single(), updatedLabRows.Single() with { Status = "Confirmed" }]));

        Assert.Equal(updatedLabRows.Single(), Assert.Single(queries.GetQueue()));
    }
}
