using MngOperations.Application.Approvals;

namespace MngOperations.Application.Interfaces;

/// <summary>
/// org_mevkiler satırından karar anındaki oturan kişiyi okur.
/// </summary>
public interface IOrgSeatLookup
{
    Task<string?> ResolveOccupantAsync(string? mevkiId, CancellationToken cancellationToken = default);

    Task<string?> ResolveManagerSeatAsync(string? personId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OrgSeatRef>> GetSeatsAsync(CancellationToken cancellationToken = default);
}
