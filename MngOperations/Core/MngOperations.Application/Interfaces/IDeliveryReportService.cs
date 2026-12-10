using MngOperations.Application.Contracts.Reports;

namespace MngOperations.Application.Interfaces;

public interface IDeliveryReportService
{
    Task<DeliveryReportResponse> GetAsync(
        DateTime from,
        DateTime to,
        IReadOnlyList<string> workspaceIds,
        CancellationToken cancellationToken = default);
}
