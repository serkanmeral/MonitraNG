namespace MngOperations.Application.Contracts.Grc;

public sealed class GrcIcReminderScanResponse
{
    public int Scanned { get; set; }

    public int Due { get; set; }

    public int Sent { get; set; }

    public int Skipped { get; set; }

    public int Failed { get; set; }
}
