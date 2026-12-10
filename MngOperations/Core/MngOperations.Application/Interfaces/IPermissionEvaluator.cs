using System.Text.Json;
using MngOperations.Application.Models;
using MngOperations.Application.Permissions;

namespace MngOperations.Application.Interfaces;

public interface IPermissionEvaluator
{
    /// <summary>
    /// Admin ve managers grubu her alanı görür. Diğer kullanıcılar görme, düzenleme,
    /// yönetme veya sahip listesinden biriyle eşleşirse görür. Boş liste herkese açıktır.
    /// </summary>
    bool CanSeeWorkspace(WorkspaceRecord workspace);

    /// <summary>İş açma: düzenleme, yönetme veya sahip grubu. Yönetici ve platform yöneticisi her alanda açar.</summary>
    bool CanCreateWorkspace(WorkspaceRecord workspace);

    void EnsureWorkspace(WorkspaceRecord workspace, WorkspaceAction action);

    Task EnsureWorkItemView(
        WorkspaceRecord workspace,
        IReadOnlyDictionary<string, object?> workItem,
        CancellationToken cancellationToken = default);

    Task EnsureWorkItemUpdate(
        WorkspaceRecord workspace,
        IReadOnlyDictionary<string, object?> workItem,
        CancellationToken cancellationToken = default);

    Task EnsureTransition(
        WorkspaceRecord workspace,
        JsonElement transition,
        IReadOnlyDictionary<string, object?> workItem,
        CancellationToken cancellationToken = default);

    bool CanViewWorkItem(WorkspaceRecord workspace, IReadOnlyDictionary<string, object?> workItem);

    bool CanEditWorkItem(WorkspaceRecord workspace, IReadOnlyDictionary<string, object?> workItem);

    Task<bool> CanApplyTransition(
        WorkspaceRecord workspace,
        JsonElement transition,
        IReadOnlyDictionary<string, object?>? workItem = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<JsonElement>> GetAvailableTransitions(
        WorkspaceRecord workspace,
        StateFlowRecord stateFlow,
        string currentStateId,
        IReadOnlyDictionary<string, object?>? workItem = null,
        CancellationToken cancellationToken = default);

    void EnsureBoardView(WorkspaceRecord workspace, BoardRecord board);

    bool CanViewBoard(WorkspaceRecord workspace, BoardRecord board);

    void EnsureDashboardView(WorkspaceRecord workspace, DashboardRecord dashboard);

    bool CanViewDashboard(WorkspaceRecord workspace, DashboardRecord dashboard);
}
