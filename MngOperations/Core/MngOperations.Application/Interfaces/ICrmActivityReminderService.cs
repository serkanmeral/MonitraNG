using MngOperations.Application.Contracts.Crm;

namespace MngOperations.Application.Interfaces;

public interface ICrmActivityReminderService
{
    Task<CrmActivityReminderScanResponse> ScanAsync(CancellationToken cancellationToken = default);
}
