using System.Security.Cryptography;

namespace MngExtensions.Api.Capture;

public sealed class CaptureLine
{
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
}

public sealed class CaptureSession
{
    public required string Code { get; init; }
    public required string CancelKey { get; init; }
    public required string AccessToken { get; init; }
    public required string DatasetName { get; init; }
    public required string DataId { get; init; }
    public required string FolderId { get; init; }
    public required string RelationType { get; init; }
    public required IReadOnlyList<CaptureLine> Lines { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public int MaxFiles { get; init; } = 8;
    public int Uploaded { get; set; }
    public List<string> ResourceIds { get; } = new();
    public string Status { get; set; } = "waiting";
    public DateTimeOffset KeepUntil { get; set; }
    public object Gate { get; } = new();
}

public sealed class CaptureSessionStore
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(3);
    private readonly Dictionary<string, CaptureSession> _sessions = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public CaptureSession Create(
        string accessToken,
        string datasetName,
        string dataId,
        string folderId,
        string relationType,
        IReadOnlyList<CaptureLine> lines)
    {
        var session = new CaptureSession
        {
            Code = Secret(),
            CancelKey = Secret(),
            AccessToken = accessToken,
            DatasetName = datasetName,
            DataId = dataId,
            FolderId = folderId,
            RelationType = relationType,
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

    public CaptureSession? Find(string code)
    {
        lock (_gate)
        {
            Sweep();
            return _sessions.GetValueOrDefault(code);
        }
    }

    public void Close(CaptureSession session, string status)
    {
        session.Status = status;
        session.KeepUntil = DateTimeOffset.UtcNow.Add(Keep);
    }

    public static string LiveStatus(CaptureSession session)
    {
        if (session.Status is "done" or "cancelled" or "expired") return session.Status;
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
            if (session.ExpiresAt <= now)
            {
                session.Status = "expired";
                session.KeepUntil = now.AddMinutes(1);
            }
        }
    }

    private static string Secret() => Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(24));
}
