using MngOperations.Application.Contracts.Reports;

namespace MngOperations.Application.Interfaces;

public interface IWeeklyBriefingDispatchService
{
    Task<WeeklyBriefingDispatchResult> DispatchAsync(
        bool sendMail,
        CancellationToken cancellationToken = default);

    Task<WeeklyBriefingDispatchResult> DispatchManagementAsync(
        bool sendMail,
        string? onlyTo = null,
        CancellationToken cancellationToken = default);

    Task<WeeklyBriefingDispatchResult> DispatchDesignAsync(
        bool sendMail,
        string? onlyTo = null,
        CancellationToken cancellationToken = default);
}
