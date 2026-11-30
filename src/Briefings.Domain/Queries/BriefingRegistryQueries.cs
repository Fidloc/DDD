using Briefings.Application.ReadModels;

namespace Briefings.Application.Queries;

public sealed class BriefingRegistryQueries
{
    private readonly BriefingRegistryProjector projector;

    public BriefingRegistryQueries(BriefingRegistryProjector projector)
    {
        ArgumentNullException.ThrowIfNull(projector);
        this.projector = projector;
    }

    public IReadOnlyList<BriefingRegistryItem> GetAll(string? status = null) =>
        projector.CurrentRows
            .Where(row => status is null || row.Status == status)
            .OrderBy(row => row.PersonId)
            .ToArray();

    public BriefingRegistryItem? FindByPerson(Guid personId) =>
        projector.CurrentRows.SingleOrDefault(row => row.PersonId == personId);
}
