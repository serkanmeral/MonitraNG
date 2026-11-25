using System.Text.Json;
using MngOperations.Application.Approvals;
using MngOperations.Application.Contracts.Runtime;
using MngOperations.Application.Models;

namespace MngOperations.Application.Interfaces;

public interface ILeaveAudienceService
{
    Task<LeaveAudienceScope> LoadAsync(WorkspaceRecord workspace, CancellationToken cancellationToken = default);

    Task EnsureVisibleAsync(
        WorkspaceRecord workspace,
        IReadOnlyDictionary<string, object?> workItem,
        CancellationToken cancellationToken = default);

    Task AssignManagerSeatAsync(
        WorkspaceRecord workspace,
        Dictionary<string, object?> workItem,
        string transitionKey,
        string token,
        CancellationToken cancellationToken = default);

    Task<List<WorkItemCardDto>> FilterCardsAsync(
        WorkspaceRecord workspace,
        IReadOnlyList<WorkItemCardDto> cards,
        CancellationToken cancellationToken = default);
}
