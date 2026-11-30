using Briefings.Application.Queries;
using Briefings.Application.ReadModels;
using Briefings.Domain;
using Xunit;

namespace Coworking.Tests.Briefings.ReadModels;

public sealed class BriefingProjectionTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 16, 9, 0, 0, TimeSpan.FromHours(2));
    private static readonly Actor Officer = new(PersonId.New(), BriefingRole.BriefingOfficer);

    [Fact]
    public void Projection_FollowsRecordAndRevoke_WithoutMakingDecisions()
    {
        var person = PersonId.New();
        var record = new BriefingRecord(person, BriefingPolicy.Default);
        var projector = new BriefingRegistryProjector();
        var queries = new BriefingRegistryQueries(projector);

        projector.Apply(BriefingRegistryProjector.FromState(record.ToState(), 1));
        Assert.Equal("NoBriefing", queries.FindByPerson(person.Value)!.Status);

        record.RecordBriefing(Officer, Now.AddDays(-10), Now);
        Assert.Equal("NoBriefing", Assert.Single(queries.GetAll()).Status);

        var active = BriefingRegistryProjector.FromState(record.ToState(), 2);
        projector.Apply(active);
        projector.Apply(active);
        projector.Apply(active with { Revision = 1, Status = "NoBriefing" });

        var activeItem = Assert.Single(queries.GetAll("Active"));
        Assert.Equal(1, activeItem.PassCount);
        Assert.Equal(Now.AddDays(355), activeItem.ValidUntil);

        record.Revoke(Officer, "Порушення регламенту", Now.AddHours(1));
        Assert.Equal("Active", queries.FindByPerson(person.Value)!.Status);

        var revoked = BriefingRegistryProjector.FromState(record.ToState(), 3);
        projector.Apply(revoked);

        var revokedItem = Assert.Single(queries.GetAll("Revoked"));
        Assert.Equal(Now.AddHours(1), revokedItem.RevokedAt);

        Assert.Throws<InvalidDataException>(() =>
            projector.Apply(revoked with { Status = "Active" }));

        projector.Rebuild([revoked]);
        Assert.Equal(revoked, Assert.Single(queries.GetAll()));
        Assert.Equal(Now.AddHours(1), record.RevokedAt);
    }

    [Fact]
    public void Rebuild_ReplacesStaleRows_AndKeepsPreviousProjectionOnConflict()
    {
        var first = new BriefingRecord(PersonId.New(), BriefingPolicy.Default);
        var second = new BriefingRecord(PersonId.New(), BriefingPolicy.Default);
        first.RecordBriefing(Officer, Now.AddDays(-5), Now);
        second.RecordBriefing(Officer, Now.AddDays(-3), Now);

        var projector = new BriefingRegistryProjector();
        var queries = new BriefingRegistryQueries(projector);

        projector.Apply(BriefingRegistryProjector.FromState(first.ToState(), 1));
        projector.Apply(BriefingRegistryProjector.FromState(second.ToState(), 1));
        Assert.Equal(2, queries.GetAll().Count);

        first.Revoke(Officer, "Завершено проєкт", Now.AddHours(1));
        var updatedFirst = BriefingRegistryProjector.FromState(first.ToState(), 2);
        projector.Rebuild([updatedFirst]);

        Assert.Equal(updatedFirst, Assert.Single(queries.GetAll()));
        Assert.Null(queries.FindByPerson(second.Person.Value));

        Assert.Throws<InvalidDataException>(() =>
            projector.Rebuild([updatedFirst, updatedFirst with { Status = "Active" }]));

        Assert.Equal(updatedFirst, Assert.Single(queries.GetAll()));
    }
}
