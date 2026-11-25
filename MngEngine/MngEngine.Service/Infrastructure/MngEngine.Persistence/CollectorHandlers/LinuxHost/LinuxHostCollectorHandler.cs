using System.Globalization;
using System.Text.RegularExpressions;
using MediatR;
using MngEngine.Application.Collector.LinuxHost;
using MngEngine.Application.Features.Ingest;
using Renci.SshNet;

namespace MngEngine.Persistence.CollectorHandlers.LinuxHost;

/// <summary>
/// Reads a remote Linux host over SSH and returns the same metric codes as the Docker host collector.
/// </summary>
public class LinuxHostCollectorHandler : IRequestHandler<LinuxHostCollectorRequest, LinuxHostCollectorResponse>
{
    private const string ProbeScript = """
        cpu1=$(awk '/^cpu /{print; exit}' /proc/stat)
        awk '/MemTotal:/{t=$2} /MemAvailable:/{a=$2} END{printf "MEM %s %s\n", t+0, a+0}' /proc/meminfo
        df -B1 --output=source,used,size,target 2>/dev/null | awk 'NR>1 {src=$1; used=$2; size=$3; $1=""; $2=""; $3=""; sub(/^[[:space:]]+/,""); if (src ~ /^(tmpfs|devtmpfs|overlay|udev|none|squashfs)$/) next; if (src ~ /^\/dev\/loop/) next; if (size+0<=0) next; print "DISK", used, size, $0}'
        sleep 1
        cpu2=$(awk '/^cpu /{print; exit}' /proc/stat)
        printf 'CPU1 %s\n' "$cpu1"
        printf 'CPU2 %s\n' "$cpu2"
        if command -v docker >/dev/null 2>&1; then
          docker ps -a --format '{{.Names}}|{{.State}}|{{.Image}}' 2>/dev/null | while IFS= read -r line; do printf 'CTRPS %s\n' "$line"; done
          docker stats --no-stream --format '{{.Name}}|{{.CPUPerc}}|{{.MemUsage}}' 2>/dev/null | while IFS= read -r line; do printf 'CTRSTAT %s\n' "$line"; done
        fi
        if command -v nvidia-smi >/dev/null 2>&1; then
          nvidia-smi --query-gpu=utilization.gpu,memory.used,memory.total,name --format=csv,noheader,nounits 2>/dev/null | while IFS= read -r line; do printf 'GPU %s\n' "$line"; done
        fi
        """;

    public Task<LinuxHostCollectorResponse> Handle(LinuxHostCollectorRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var conn = request.Asset?.ConnectionInfo;
        var assetId = request.Asset?.Asset_Id ?? "?";
        if (conn == null)
            throw new InvalidOperationException($"Asset {assetId}: ConnectionInfo eksik.");

        var host = (conn.Address ?? "").Trim();
        var username = (conn.UserName ?? "").Trim();
        var password = conn.Password ?? "";
        var port = conn.Port > 0 ? conn.Port : 22;
        if (string.IsNullOrWhiteSpace(host))
            throw new InvalidOperationException($"Asset {assetId}: SSH için ConnectionInfo.address gereklidir.");
        if (string.IsNullOrWhiteSpace(username))
            throw new InvalidOperationException($"Asset {assetId}: SSH için ConnectionInfo.userName gereklidir.");

        var connection = new ConnectionInfo(host, port, username, new PasswordAuthenticationMethod(username, password))
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
        using var client = new SshClient(connection);
        client.HostKeyReceived += (_, args) => args.CanTrust = true;
        try
        {
            client.Connect();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new InvalidOperationException($"Asset {assetId}: SSH bağlantısı kurulamadı ({host}:{port}). {ex.Message}", ex);
        }

        try
        {
            using var cmd = client.CreateCommand(ProbeScript);
            cmd.CommandTimeout = TimeSpan.FromSeconds(40);
            var output = cmd.Execute();
            var metrics = LinuxSshProbe.Parse(output);
            if (metrics.Count == 0)
                throw new InvalidOperationException($"Asset {assetId}: SSH ölçümü boş döndü.");

            return Task.FromResult(new LinuxHostCollectorResponse
            {
                Metrics = metrics,
                Result = $"LinuxHost {request.Asset?.Asset_Name ?? assetId}"
            });
        }
        finally
        {
            if (client.IsConnected)
                client.Disconnect();
        }
    }
}

internal static class LinuxSshProbe
{
    public static List<IngestMetric> Parse(string? output)
    {
        var metrics = new List<IngestMetric>();
        if (string.IsNullOrWhiteSpace(output))
            return metrics;

        long[]? cpu1 = null;
        long[]? cpu2 = null;
        var containers = new Dictionary<string, ContainerRow>(StringComparer.Ordinal);
        foreach (var raw in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (raw.StartsWith("CPU1 ", StringComparison.Ordinal))
                cpu1 = CpuFields(raw);
            else if (raw.StartsWith("CPU2 ", StringComparison.Ordinal))
                cpu2 = CpuFields(raw);
            else if (raw.StartsWith("MEM ", StringComparison.Ordinal))
                AddMemory(metrics, raw);
            else if (raw.StartsWith("DISK ", StringComparison.Ordinal))
                AddDisk(metrics, raw);
            else if (raw.StartsWith("CTRPS ", StringComparison.Ordinal))
                AddContainerIdentity(containers, raw["CTRPS ".Length..]);
            else if (raw.StartsWith("CTRSTAT ", StringComparison.Ordinal))
                AddContainerStats(containers, raw["CTRSTAT ".Length..]);
            else if (raw.StartsWith("GPU ", StringComparison.Ordinal))
                AddGpu(metrics, raw["GPU ".Length..]);
        }

        var cpu = CpuPercent(cpu1, cpu2);
        if (cpu != null)
            metrics.Insert(0, new IngestMetric { CollectibleCode = "host.cpu", Value = Math.Round(cpu.Value, 2), Unit = "%" });

        foreach (var row in containers.Values.OrderBy(row => row.Name, StringComparer.Ordinal))
        {
            if (!string.IsNullOrWhiteSpace(row.Image))
                metrics.Add(new IngestMetric { CollectibleCode = "component.image", Subject = row.Name, Value = row.Image, Unit = null });
            if (!string.IsNullOrWhiteSpace(row.State))
                metrics.Add(new IngestMetric { CollectibleCode = "component.state", Subject = row.Name, Value = row.State, Unit = null });
            if (row.Cpu != null)
                metrics.Add(new IngestMetric { CollectibleCode = "component.cpu", Subject = row.Name, Value = Math.Round(row.Cpu.Value, 2), Unit = "%" });
            if (row.Memory != null)
                metrics.Add(new IngestMetric { CollectibleCode = "component.memory", Subject = row.Name, Value = row.Memory.Value, Unit = "bytes" });
        }

        return metrics;
    }

    private static long[]? CpuFields(string line)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var start = Array.FindIndex(parts, part => part == "cpu");
        if (start < 0 || parts.Length - start < 5)
            return null;
        var values = new List<long>();
        for (var i = start + 1; i < parts.Length; i++)
        {
            if (!long.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                break;
            values.Add(value);
        }
        return values.Count >= 4 ? values.ToArray() : null;
    }

    private static double? CpuPercent(long[]? first, long[]? second)
    {
        if (first == null || second == null)
            return null;
        var count = Math.Min(first.Length, second.Length);
        if (count < 4)
            return null;
        long total = 0;
        for (var i = 0; i < count; i++)
            total += second[i] - first[i];
        var idle = (second[3] - first[3]) + (count > 4 ? second[4] - first[4] : 0);
        if (total <= 0)
            return null;
        var busy = 100d * (1d - (double)idle / total);
        if (busy < 0) busy = 0;
        if (busy > 100) busy = 100;
        return busy;
    }

    private static void AddMemory(List<IngestMetric> metrics, string line)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3)
            return;
        if (!long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var totalKb))
            return;
        if (!long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var availableKb))
            return;
        if (totalKb <= 0)
            return;
        var total = totalKb * 1024L;
        var used = Math.Max(0, (totalKb - availableKb) * 1024L);
        metrics.Add(new IngestMetric { CollectibleCode = "host.memory.used", Value = used, Unit = "bytes" });
        metrics.Add(new IngestMetric { CollectibleCode = "host.memory.total", Value = total, Unit = "bytes" });
    }

    private static void AddDisk(List<IngestMetric> metrics, string line)
    {
        var parts = line.Split(' ', 4, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 4)
            return;
        if (!long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var used))
            return;
        if (!long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var total))
            return;
        var mount = parts[3].Trim();
        if (mount.Length == 0 || total <= 0)
            return;
        metrics.Add(new IngestMetric { CollectibleCode = "host.disk.used", Subject = mount, Value = used, Unit = "bytes" });
        metrics.Add(new IngestMetric { CollectibleCode = "host.disk.total", Subject = mount, Value = total, Unit = "bytes" });
    }

    private static void AddContainerIdentity(Dictionary<string, ContainerRow> containers, string payload)
    {
        var parts = payload.Split('|');
        if (parts.Length < 2)
            return;
        var name = parts[0].Trim().TrimStart('/');
        if (name.Length == 0)
            return;
        var row = containers.GetValueOrDefault(name) ?? new ContainerRow(name);
        row.State = parts[1].Trim();
        row.Image = parts.Length > 2 ? parts[2].Trim() : "";
        containers[name] = row;
    }

    private static void AddContainerStats(Dictionary<string, ContainerRow> containers, string payload)
    {
        var parts = payload.Split('|');
        if (parts.Length < 2)
            return;
        var name = parts[0].Trim().TrimStart('/');
        if (name.Length == 0)
            return;
        var row = containers.GetValueOrDefault(name) ?? new ContainerRow(name);
        var cpuText = parts[1].Trim().TrimEnd('%');
        if (double.TryParse(cpuText, NumberStyles.Float, CultureInfo.InvariantCulture, out var cpu))
            row.Cpu = cpu;
        if (parts.Length > 2)
            row.Memory = ParseDockerBytes(parts[2].Split('/')[0]);
        containers[name] = row;
    }

    private static void AddGpu(List<IngestMetric> metrics, string payload)
    {
        var parts = payload.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length < 4)
            return;
        var name = string.Join(", ", parts.Skip(3)).Trim();
        if (name.Length == 0)
            return;
        if (double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var util))
            metrics.Add(new IngestMetric { CollectibleCode = "host.gpu.util", Subject = name, Value = Math.Round(util, 2), Unit = "%" });
        if (!TryParseMiB(parts[1], out var used) || !TryParseMiB(parts[2], out var total))
            return;
        metrics.Add(new IngestMetric { CollectibleCode = "host.gpu.memory.used", Subject = name, Value = used, Unit = "bytes" });
        metrics.Add(new IngestMetric { CollectibleCode = "host.gpu.memory.total", Subject = name, Value = total, Unit = "bytes" });
    }

    private static bool TryParseMiB(string text, out long bytes)
    {
        bytes = 0;
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var mib))
            return false;
        bytes = (long)Math.Round(mib * 1024d * 1024d);
        return true;
    }

    private static long? ParseDockerBytes(string text)
    {
        var match = Regex.Match(text.Trim(), @"^([0-9]+(?:\.[0-9]+)?)\s*([A-Za-z]+)$");
        if (!match.Success)
            return null;
        if (!double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var amount))
            return null;
        var factor = match.Groups[2].Value.ToLowerInvariant() switch
        {
            "b" => 1d,
            "kb" => 1000d,
            "kib" => 1024d,
            "mb" => 1000d * 1000d,
            "mib" => 1024d * 1024d,
            "gb" => 1000d * 1000d * 1000d,
            "gib" => 1024d * 1024d * 1024d,
            "tb" => 1000d * 1000d * 1000d * 1000d,
            "tib" => 1024d * 1024d * 1024d * 1024d,
            _ => 0d
        };
        if (factor <= 0)
            return null;
        return (long)Math.Round(amount * factor);
    }

    private sealed class ContainerRow
    {
        public ContainerRow(string name) => Name = name;
        public string Name { get; }
        public string State { get; set; } = "";
        public string Image { get; set; } = "";
        public double? Cpu { get; set; }
        public long? Memory { get; set; }
    }
}
