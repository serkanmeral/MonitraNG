namespace MngOperations.Application.Contracts.Grc;

public sealed class GrcRiskAcceptanceNotifyResponse
{
    public int Sent { get; set; }

    public bool ManagerFound { get; set; }

    public bool MailSent { get; set; }
}
