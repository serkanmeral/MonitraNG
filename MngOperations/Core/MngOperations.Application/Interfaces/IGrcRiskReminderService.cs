using MngOperations.Application.Contracts.Grc;

namespace MngOperations.Application.Interfaces;

public interface IGrcRiskReminderService
{
    Task<GrcIcReminderScanResponse> ScanAsync(CancellationToken cancellationToken = default);
}
