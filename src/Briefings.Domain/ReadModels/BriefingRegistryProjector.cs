using Briefings.Domain;

namespace Briefings.Application.ReadModels;

public sealed record BriefingRegistryItem(
    Guid PersonId,
    long Revision,
    string Status,
    int PassCount,
    DateTimeOffset? LastConductedAt,
    DateTimeOffset? ValidUntil,
    DateTimeOffset? RevokedAt);

public sealed class BriefingRegistryProjector
{
    private Dictionary<Guid, BriefingRegistryItem> rows = [];

    internal IReadOnlyCollection<BriefingRegistryItem> CurrentRows => rows.Values;

    public static BriefingRegistryItem FromState(BriefingRecordState state, long revision)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (revision < 0)
            throw new ArgumentOutOfRangeException(nameof(revision));

        var record = BriefingRecord.Restore(state);
        var status = state.Passes.Count == 0
            ? "NoBriefing"
            : state.RevokedAt is not null
                ? "Revoked"
                : "Active";

        return new BriefingRegistryItem(
            state.Person.Value,
            revision,
            status,
            state.Passes.Count,
            record.LatestPass?.ConductedAt,
            record.EffectiveValidity()?.Until,
            state.RevokedAt);
    }

    public void Apply(BriefingRegistryItem image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.Revision < 0)
            throw new ArgumentOutOfRangeException(nameof(image));

        if (rows.TryGetValue(image.PersonId, out var old))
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

        rows[image.PersonId] = image;
    }

    public void Rebuild(IEnumerable<BriefingRegistryItem> currentImages)
    {
        ArgumentNullException.ThrowIfNull(currentImages);

        var next = new BriefingRegistryProjector();
        foreach (var image in currentImages)
            next.Apply(image);

        rows = next.rows;
    }
}
