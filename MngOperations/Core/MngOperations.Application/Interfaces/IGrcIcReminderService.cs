using MngOperations.Application.Contracts.Grc;

namespace MngOperations.Application.Interfaces;

public interface IGrcIcReminderService
{
    Task<GrcIcReminderScanResponse> ScanAsync(CancellationToken cancellationToken = default);
}
