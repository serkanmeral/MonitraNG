namespace MngOperations.Application.Contracts.Crm;

public sealed class CrmActivityReminderScanResponse
{
    public int Due { get; set; }

    public int Sent { get; set; }

    public int SkippedNoOwner { get; set; }

    public int Failed { get; set; }
}
