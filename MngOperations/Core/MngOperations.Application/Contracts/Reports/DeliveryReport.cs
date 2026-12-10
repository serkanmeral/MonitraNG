namespace MngOperations.Application.Contracts.Reports;

public sealed class DeliveryReportResponse
{
    public DateTime From { get; init; }

    public DateTime To { get; init; }

    public DeliverySummary Summary { get; init; } = new();

    public List<DeliveryPersonRow> People { get; init; } = new();

    public List<DeliveryWorkspaceRow> Workspaces { get; init; } = new();

    public List<DeliveryItemRow> Items { get; init; } = new();

    public bool Truncated { get; set; }
}

public sealed class DeliverySummary
{
    public int ClosedCount { get; init; }

    public double Points { get; init; }

    public int UnpointedCount { get; init; }

    public int CloserCount { get; init; }

    public int RejectedCount { get; init; }

    public int OpenCount { get; init; }

    public double OpenPoints { get; init; }

    public int OpenUnpointedCount { get; init; }

    public int PreviousClosedCount { get; set; }

    public double PreviousPoints { get; set; }
}

public sealed class DeliveryPersonRow
{
    public string? PersonId { get; init; }

    public string Name { get; set; } = "";

    public string? Department { get; set; }

    public int ClosedCount { get; init; }

    public double Points { get; init; }

    public int UnpointedCount { get; init; }

    public int WorkspaceCount { get; init; }
}

public sealed class DeliveryWorkspaceRow
{
    public string WorkspaceId { get; init; } = "";

    public string Name { get; set; } = "";

    public int ClosedCount { get; init; }

    public double Points { get; init; }

    public int UnpointedCount { get; init; }

    public int CloserCount { get; init; }

    public string? TopCloserId { get; init; }

    public string? TopCloserName { get; set; }

    public int OpenCount { get; init; }
}

public sealed class DeliveryItemRow
{
    public string Id { get; init; } = "";

    public string Key { get; init; } = "";

    public string Title { get; init; } = "";

    public string WorkspaceId { get; init; } = "";

    public string? StateName { get; init; }

    public bool Rejected { get; init; }

    public double? Points { get; init; }

    public string? AssigneeId { get; init; }

    public string? AssigneeName { get; set; }

    public string? CloserId { get; init; }

    public string? CloserName { get; set; }

    public DateTime ClosedAt { get; init; }
}

public sealed record DeliveryClosedItem(
    string Id,
    string Key,
    string Title,
    string WorkspaceId,
    string? StateId,
    string? StateName,
    bool Rejected,
    string? AssigneeId,
    DateTime ClosedAt,
    double? Points);

public sealed record DeliveryActivityHit(
    string SourceId,
    string? ActorId,
    string? ToStateId,
    DateTime At);

public sealed record DeliveryOpenItem(
    string WorkspaceId,
    double? Points);
