using System.Security.Cryptography;

namespace MngExtensions.Api.Sign;

public sealed class SignLine
{
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
}

public sealed class SignSession
{
    public required string Code { get; init; }
    public required string CancelKey { get; init; }
    public required string Pin { get; init; }
    public required string AccessToken { get; init; }
    public required string SlipId { get; init; }
    public required string ResourceId { get; init; }
    public required string FolderId { get; init; }
    public required string SlipNo { get; init; }
    public required string PersonId { get; init; }
    public required string PersonName { get; init; }
    public required string OfficerName { get; init; }
    public string Role { get; init; } = "";
    public string SignerId { get; init; } = "";
    public required IReadOnlyList<SignLine> Lines { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public string Status { get; set; } = "waiting";
    public int PinAttempts { get; set; }
    public string PdfResourceId { get; set; } = "";
    public string DocumentHash { get; set; } = "";
    public DateTimeOffset KeepUntil { get; set; }
    public object Gate { get; } = new();
}

public sealed class SignSessionStore
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(3);
    private readonly Dictionary<string, SignSession> _sessions = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public SignSession Create(
        string accessToken,
        string slipId,
        string resourceId,
        string folderId,
        string slipNo,
        string personId,
        string personName,
        string officerName,
        IReadOnlyList<SignLine> lines,
        string role = "",
        string signerId = "")
    {
        var session = new SignSession
        {
            Code = Secret(),
            CancelKey = Secret(),
            Pin = RandomNumberGenerator.GetInt32(0, 10000).ToString("D4"),
            AccessToken = accessToken,
            SlipId = slipId,
            ResourceId = resourceId,
            FolderId = folderId,
            SlipNo = slipNo,
            PersonId = personId,
            PersonName = personName,
            OfficerName = officerName,
            Role = role,
            SignerId = signerId,
            Lines = lines,
            ExpiresAt = DateTimeOffset.UtcNow.Add(Ttl)
        };
        lock (_gate)
        {
            Sweep();
            _sessions[session.Code] = session;
        }
        return session;
    }

    public SignSession? Find(string code)
    {
        lock (_gate)
        {
            Sweep();
            return _sessions.GetValueOrDefault(code);
        }
    }

    public void Close(SignSession session, string status)
    {
        session.Status = status;
        session.KeepUntil = DateTimeOffset.UtcNow.Add(Keep);
    }

    public static string LiveStatus(SignSession session)
    {
        if (session.Status is "done" or "cancelled" or "expired" or "signing") return session.Status;
        return session.ExpiresAt <= DateTimeOffset.UtcNow ? "expired" : session.Status;
    }

    private void Sweep()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var pair in _sessions.ToArray())
        {
            var session = pair.Value;
            if (session.Status is "done" or "cancelled" or "expired")
            {
                if (session.KeepUntil <= now) _sessions.Remove(pair.Key);
                continue;
            }
            if (session.Status != "signing" && session.ExpiresAt <= now)
            {
                session.Status = "expired";
                session.KeepUntil = now.AddMinutes(1);
            }
        }
    }

    private static string Secret() => Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(24));
}
