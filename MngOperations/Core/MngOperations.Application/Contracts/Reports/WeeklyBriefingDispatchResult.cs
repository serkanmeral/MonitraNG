namespace MngOperations.Application.Contracts.Reports;

public sealed class WeeklyBriefingDispatchResult
{
    public string ResourceId { get; init; } = "";
    public string WeekLabel { get; init; } = "";
    public string Link { get; init; } = "";
    public int ClosedCount { get; init; }
    public double Points { get; init; }
    public double PreviousPoints { get; init; }
    public int CarryingCount { get; init; }
    public int RecipientCount { get; init; }
    public bool MailSent { get; init; }
}
