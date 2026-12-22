using MngOperations.Application.Contracts.Grc;

namespace MngOperations.Application.Interfaces;

public interface IGrcIdMonthlyReportService
{
    Task<GrcIdMonthlyReportResponse> SendAsync(CancellationToken cancellationToken = default);
}
