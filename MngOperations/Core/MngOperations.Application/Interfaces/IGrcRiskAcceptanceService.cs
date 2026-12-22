using MngOperations.Application.Contracts.Grc;

namespace MngOperations.Application.Interfaces;

public interface IGrcRiskAcceptanceService
{
    Task<GrcRiskAcceptanceNotifyResponse> NotifyAsync(string riskId, CancellationToken cancellationToken = default);
}
