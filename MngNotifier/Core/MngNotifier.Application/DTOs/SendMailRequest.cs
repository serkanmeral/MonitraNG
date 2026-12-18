namespace MngNotifier.Application.DTOs;

public class SendMailRequest
{
    public List<string> To { get; set; } = new();
    public List<string>? Cc { get; set; }
    public MailAddressDto? From { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsHtml { get; set; } = true;

    /// <summary>Tenant name. When set, SMTP is taken from that domain if configured.</summary>
    public string? DomainName { get; set; }

    public List<MailAttachmentDto>? Attachments { get; set; }
}

public class MailAttachmentDto
{
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public string ContentBase64 { get; set; } = string.Empty;
}

public class MailAddressDto
{
    public string Email { get; set; } = string.Empty;
    public string? Name { get; set; }
}
