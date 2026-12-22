namespace MngOperations.Application.Contracts.Grc;

public sealed class GrcIdMonthlyReportResponse
{
    public int Findings { get; set; }

    public int Sent { get; set; }

    public int Failed { get; set; }

    public bool GmyFound { get; set; }
}
