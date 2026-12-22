using MngOperations.Application.Contracts.Grc;

namespace MngOperations.Application.Interfaces;

public interface IGrcIdReminderService
{
    Task<GrcIcReminderScanResponse> ScanAsync(CancellationToken cancellationToken = default);
}
