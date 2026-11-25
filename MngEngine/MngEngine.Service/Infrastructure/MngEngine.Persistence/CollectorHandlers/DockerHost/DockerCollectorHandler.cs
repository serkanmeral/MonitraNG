using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using MediatR;
using MngEngine.Application.Collector.DockerHost;
using MngEngine.Application.Features.Ingest;

namespace MngEngine.Persistence.CollectorHandlers.DockerHost;

/// <summary>
/// Reads the local Docker engine and the machine the process can see.
/// </summary>
public class DockerCollectorHandler : IRequestHandler<DockerCollectorRequest, DockerCollectorResponse>
{
    public async Task<DockerCollectorResponse> Handle(DockerCollectorRequest request, CancellationToken cancellationToken)
    {
        var assetId = request.Asset?.Asset_Id ?? "?";
        var started = DateTime.UtcNow;
        var first = MachineProbe.Take();
        List<IngestMetric> components;
        try
        {
            components = await DockerEngine.ReadComponentsAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new InvalidOperationException($"Asset {assetId}: Docker okunamadı. {ex.Message}", ex);
        }

        var elapsed = DateTime.UtcNow - started;
        if (elapsed < TimeSpan.FromSeconds(1))
            await Task.Delay(TimeSpan.FromSeconds(1) - elapsed, cancellationToken);
        var second = MachineProbe.Take();

        var metrics = new List<IngestMetric>();
        metrics.AddRange(MachineProbe.ToMetrics(first, second));
        metrics.AddRange(components);
        if (metrics.Count == 0)
            metrics.Add(new IngestMetric { CollectibleCode = "heartbeat", Value = 1, Unit = null });

        return new DockerCollectorResponse
        {
            Metrics = metrics,
            Result = $"Docker {request.Asset?.Asset_Name ?? assetId}"
        };
    }
}

internal static class DockerEngine
{
    public static async Task<List<IngestMetric>> ReadComponentsAsync(CancellationToken cancellationToken)
    {
        using var client = CreateClient();
        using var versionDoc = await GetJsonAsync(client, "/version", cancellationToken);
        var api = versionDoc.RootElement.TryGetProperty("ApiVersion", out var apiEl)
            ? apiEl.GetString()
            : "1.43";
        if (string.IsNullOrWhiteSpace(api))
            api = "1.43";

        using var listDoc = await GetJsonAsync(client, $"/v{api}/containers/json?all=true", cancellationToken);
        var rows = new List<ComponentRow>();
        foreach (var item in listDoc.RootElement.EnumerateArray())
        {
            var id = item.GetProperty("Id").GetString() ?? "";
            var names = item.TryGetProperty("Names", out var namesEl)
                ? namesEl.EnumerateArray().Select(n => (n.GetString() ?? "").TrimStart('/')).Where(n => n.Length > 0).ToArray()
                : [];
            var rawName = names.FirstOrDefault() ?? id[..Math.Min(12, id.Length)];
            string? service = null;
            if (item.TryGetProperty("Labels", out var labels) &&
                labels.TryGetProperty("com.docker.compose.service", out var svc))
                service = svc.GetString();
            rows.Add(new ComponentRow(
                id,
                string.IsNullOrWhiteSpace(service) ? rawName : service!,
                item.TryGetProperty("Image", out var imageEl) ? imageEl.GetString() ?? "" : "",
                item.TryGetProperty("State", out var stateEl) ? stateEl.GetString() ?? "" : ""));
        }

        using var gate = new SemaphoreSlim(4);
        var metrics = new List<IngestMetric>();
        var batches = await Task.WhenAll(rows.Select(async row =>
        {
            await gate.WaitAsync(cancellationToken);
            try
            {
                return await ReadOneAsync(client, api!, row, cancellationToken);
            }
            finally
            {
                gate.Release();
            }
        }));
        foreach (var batch in batches)
            metrics.AddRange(batch);
        return metrics;
    }

    private static async Task<List<IngestMetric>> ReadOneAsync(
        HttpClient client,
        string api,
        ComponentRow row,
        CancellationToken cancellationToken)
    {
        var list = new List<IngestMetric>
        {
            Metric("component.image", row.Name, row.Image, null),
            Metric("component.state", row.Name, row.State, null)
        };

        var restarts = 0;
        try
        {
            using var inspect = await GetJsonAsync(client, $"/v{api}/containers/{row.Id}/json", cancellationToken);
            if (inspect.RootElement.TryGetProperty("RestartCount", out var restartEl) && restartEl.TryGetInt32(out var count))
                restarts = count;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Image and state still stand.
        }
        list.Add(Metric("component.restarts", row.Name, restarts, null));

        if (!string.Equals(row.State, "running", StringComparison.OrdinalIgnoreCase))
            return list;

        try
        {
            var rates = await ReadStatsAsync(client, api, row.Id, cancellationToken);
            if (rates.CpuPercent != null)
                list.Add(Metric("component.cpu", row.Name, Math.Round(rates.CpuPercent.Value, 2), "%"));
            if (rates.MemoryBytes != null)
                list.Add(Metric("component.memory", row.Name, rates.MemoryBytes.Value, "bytes"));
            if (rates.RxBytesPerSec != null)
                list.Add(Metric("component.net.rx", row.Name, Math.Round(rates.RxBytesPerSec.Value, 2), "bytes/s"));
            if (rates.TxBytesPerSec != null)
                list.Add(Metric("component.net.tx", row.Name, Math.Round(rates.TxBytesPerSec.Value, 2), "bytes/s"));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Identity metrics remain.
        }

        return list;
    }

    private static async Task<ContainerRates> ReadStatsAsync(HttpClient client, string api, string id, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(4));
        using var response = await client.GetAsync(
            $"/v{api}/containers/{id}/stats?stream=1",
            HttpCompletionOption.ResponseHeadersRead,
            timeout.Token);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        using var reader = new StreamReader(stream);
        var firstLine = await reader.ReadLineAsync(timeout.Token);
        var firstAt = DateTime.UtcNow;
        string? secondLine = null;
        try
        {
            secondLine = await reader.ReadLineAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
        }
        var secondAt = DateTime.UtcNow;
        using var first = string.IsNullOrWhiteSpace(firstLine) ? null : JsonDocument.Parse(firstLine);
        using var second = string.IsNullOrWhiteSpace(secondLine) ? null : JsonDocument.Parse(secondLine);
        var sample = second?.RootElement ?? first?.RootElement;
        double? cpu = sample == null ? null : CpuPercent(sample.Value);
        long? memory = sample == null ? null : MemoryUsed(sample.Value);
        double? rx = null;
        double? tx = null;
        if (first != null && second != null)
        {
            var span = (secondAt - firstAt).TotalSeconds;
            var a = SumNetwork(first.RootElement);
            var b = SumNetwork(second.RootElement);
            rx = Rate(b.Rx, a.Rx, span);
            tx = Rate(b.Tx, a.Tx, span);
        }
        return new ContainerRates(cpu, memory, rx, tx);
    }

    private static HttpClient CreateClient()
    {
        var handler = new SocketsHttpHandler
        {
            ConnectCallback = async (_, token) =>
            {
                if (OperatingSystem.IsWindows())
                {
                    var pipe = new NamedPipeClientStream(".", "docker_engine", PipeDirection.InOut, PipeOptions.Asynchronous);
                    await pipe.ConnectAsync(3000, token);
                    return pipe;
                }

                var path = SocketPath();
                if (!File.Exists(path))
                    throw new InvalidOperationException($"Docker soketi yok: {path}. Engine konteynerine /var/run/docker.sock bağlanmalı.");
                var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                await socket.ConnectAsync(new UnixDomainSocketEndPoint(path), token);
                return new NetworkStream(socket, ownsSocket: true);
            },
            PooledConnectionLifetime = TimeSpan.Zero
        };
        return new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost"),
            Timeout = TimeSpan.FromSeconds(20)
        };
    }

    private static string SocketPath()
    {
        var host = Environment.GetEnvironmentVariable("DOCKER_HOST");
        if (!string.IsNullOrWhiteSpace(host) && host.StartsWith("unix://", StringComparison.OrdinalIgnoreCase))
            return host["unix://".Length..];
        return "/var/run/docker.sock";
    }

    private static async Task<JsonDocument> GetJsonAsync(HttpClient client, string path, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(path, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Docker {path} -> {(int)response.StatusCode} {Trim(body)}");
        return JsonDocument.Parse(body);
    }

    private static string Trim(string body) => body.Length <= 180 ? body : body[..180];

    private static IngestMetric Metric(string code, string subject, object value, string? unit) =>
        new() { CollectibleCode = code, Subject = subject, Value = value, Unit = unit };

    private static double? CpuPercent(JsonElement stats)
    {
        if (!stats.TryGetProperty("cpu_stats", out var cpu) || !stats.TryGetProperty("precpu_stats", out var pre))
            return null;
        if (!cpu.TryGetProperty("cpu_usage", out var usage) || !pre.TryGetProperty("cpu_usage", out var preUsage))
            return null;
        if (!usage.TryGetProperty("total_usage", out var totalEl) || !preUsage.TryGetProperty("total_usage", out var preTotalEl))
            return null;
        if (!cpu.TryGetProperty("system_cpu_usage", out var systemEl) || !pre.TryGetProperty("system_cpu_usage", out var preSystemEl))
            return null;
        var cpuDelta = totalEl.GetDouble() - preTotalEl.GetDouble();
        var systemDelta = systemEl.GetDouble() - preSystemEl.GetDouble();
        if (cpuDelta < 0 || systemDelta <= 0)
            return null;
        double online = 0;
        if (cpu.TryGetProperty("online_cpus", out var onlineEl) && onlineEl.ValueKind == JsonValueKind.Number)
            online = onlineEl.GetDouble();
        if (online <= 0 && usage.TryGetProperty("percpu_usage", out var per) && per.ValueKind == JsonValueKind.Array)
            online = per.GetArrayLength();
        if (online <= 0)
            online = 1;
        return cpuDelta / systemDelta * online * 100.0;
    }

    private static long? MemoryUsed(JsonElement stats)
    {
        if (!stats.TryGetProperty("memory_stats", out var memory))
            return null;
        if (!memory.TryGetProperty("usage", out var usageEl) || usageEl.ValueKind != JsonValueKind.Number)
            return null;
        var usage = usageEl.GetDouble();
        double cache = 0;
        if (memory.TryGetProperty("stats", out var details))
        {
            if (details.TryGetProperty("inactive_file", out var inactive) && inactive.ValueKind == JsonValueKind.Number)
                cache = inactive.GetDouble();
            else if (details.TryGetProperty("cache", out var cacheEl) && cacheEl.ValueKind == JsonValueKind.Number)
                cache = cacheEl.GetDouble();
        }
        var used = usage - cache;
        if (used < 0)
            used = usage;
        return (long)used;
    }

    private static (long Rx, long Tx) SumNetwork(JsonElement stats)
    {
        long rx = 0;
        long tx = 0;
        if (!stats.TryGetProperty("networks", out var networks) || networks.ValueKind != JsonValueKind.Object)
            return (0, 0);
        foreach (var nic in networks.EnumerateObject())
        {
            if (nic.Value.TryGetProperty("rx_bytes", out var rxEl) && rxEl.TryGetInt64(out var rxValue))
                rx += rxValue;
            if (nic.Value.TryGetProperty("tx_bytes", out var txEl) && txEl.TryGetInt64(out var txValue))
                tx += txValue;
        }
        return (rx, tx);
    }

    private static double? Rate(long end, long start, double seconds)
    {
        if (seconds <= 0 || end < start)
            return null;
        return (end - start) / seconds;
    }

    private sealed record ComponentRow(string Id, string Name, string Image, string State);

    private readonly record struct ContainerRates(double? CpuPercent, long? MemoryBytes, double? RxBytesPerSec, double? TxBytesPerSec);
}

internal static class MachineProbe
{
    public static Sample Take()
    {
        var cpu = ReadCpu();
        var memory = ReadMemory();
        var disks = DriveInfo.GetDrives()
            .Where(d => d.DriveType == DriveType.Fixed && d.IsReady && d.TotalSize > 0)
            .Select(d => new DiskSample(d.Name, d.TotalSize - d.AvailableFreeSpace, d.TotalSize))
            .ToArray();
        var gpus = ReadGpus();
        var nics = new Dictionary<string, (long Rx, long Tx)>(StringComparer.OrdinalIgnoreCase);
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up)
                continue;
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                continue;
            try
            {
                var stat = nic.GetIPStatistics();
                nics[nic.Name] = (stat.BytesReceived, stat.BytesSent);
            }
            catch (NetworkInformationException)
            {
            }
        }
        return new Sample(DateTime.UtcNow, cpu, memory.Used, memory.Total, disks, nics, gpus);
    }

    public static IEnumerable<IngestMetric> ToMetrics(Sample first, Sample second)
    {
        var seconds = Math.Max((second.TakenAt - first.TakenAt).TotalSeconds, 0.001);
        var cpu = CpuPercent(first.Cpu, second.Cpu);
        if (cpu != null)
            yield return new IngestMetric { CollectibleCode = "host.cpu", Value = Math.Round(cpu.Value, 2), Unit = "%" };
        yield return new IngestMetric { CollectibleCode = "host.memory.used", Value = second.MemoryUsed, Unit = "bytes" };
        yield return new IngestMetric { CollectibleCode = "host.memory.total", Value = second.MemoryTotal, Unit = "bytes" };
        foreach (var disk in second.Disks)
        {
            yield return new IngestMetric { CollectibleCode = "host.disk.used", Subject = disk.Mount, Value = disk.Used, Unit = "bytes" };
            yield return new IngestMetric { CollectibleCode = "host.disk.total", Subject = disk.Mount, Value = disk.Total, Unit = "bytes" };
        }
        foreach (var name in first.Network.Keys)
        {
            if (!first.Network.TryGetValue(name, out var a) || !second.Network.TryGetValue(name, out var b))
                continue;
            var rx = Rate(b.Rx, a.Rx, seconds);
            var tx = Rate(b.Tx, a.Tx, seconds);
            if (rx != null)
                yield return new IngestMetric { CollectibleCode = "host.net.rx", Subject = name, Value = Math.Round(rx.Value, 2), Unit = "bytes/s" };
            if (tx != null)
                yield return new IngestMetric { CollectibleCode = "host.net.tx", Subject = name, Value = Math.Round(tx.Value, 2), Unit = "bytes/s" };
        }
        foreach (var gpu in second.Gpus)
        {
            if (gpu.UtilPercent != null)
                yield return new IngestMetric { CollectibleCode = "host.gpu.util", Subject = gpu.Name, Value = Math.Round(gpu.UtilPercent.Value, 2), Unit = "%" };
            yield return new IngestMetric { CollectibleCode = "host.gpu.memory.used", Subject = gpu.Name, Value = gpu.MemoryUsed, Unit = "bytes" };
            yield return new IngestMetric { CollectibleCode = "host.gpu.memory.total", Subject = gpu.Name, Value = gpu.MemoryTotal, Unit = "bytes" };
        }
    }

    /// <summary>
    /// NVIDIA GPUs via nvidia-smi. Missing binary or no device yields an empty list.
    /// Memory fields are MiB in nounits mode.
    /// </summary>
    private static GpuSample[] ReadGpus()
    {
        try
        {
            var start = new ProcessStartInfo
            {
                FileName = "nvidia-smi",
                Arguments = "--query-gpu=index,utilization.gpu,memory.used,memory.total,name --format=csv,noheader,nounits",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var process = Process.Start(start);
            if (process == null)
                return [];
            var output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(5000))
            {
                try { process.Kill(entireProcessTree: true); } catch (Exception) { }
                return [];
            }
            if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(output))
                return [];

            var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var list = new List<GpuSample>();
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parts = line.Split(',', StringSplitOptions.TrimEntries);
                if (parts.Length < 5)
                    continue;
                var name = string.Join(", ", parts.Skip(4)).Trim();
                if (string.IsNullOrWhiteSpace(name))
                    name = parts[0];
                if (seen.TryGetValue(name, out var count))
                {
                    seen[name] = count + 1;
                    name = $"{name} #{parts[0]}";
                }
                else
                    seen[name] = 1;

                double? util = double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var utilValue)
                    ? utilValue
                    : null;
                if (!double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var usedMiB))
                    continue;
                if (!double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var totalMiB))
                    continue;
                list.Add(new GpuSample(
                    name,
                    util,
                    (long)Math.Round(usedMiB * 1024d * 1024d),
                    (long)Math.Round(totalMiB * 1024d * 1024d)));
            }
            return list.ToArray();
        }
        catch (Exception)
        {
            return [];
        }
    }

    private static CpuTimes ReadCpu()
    {
        if (OperatingSystem.IsLinux() && File.Exists("/proc/stat"))
        {
            var line = File.ReadLines("/proc/stat").FirstOrDefault() ?? "";
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 5 && parts[0] == "cpu")
            {
                var values = parts.Skip(1).Select(p => double.Parse(p, CultureInfo.InvariantCulture)).ToArray();
                var idleTicks = values[3] + (values.Length > 4 ? values[4] : 0);
                return new CpuTimes(values.Sum(), idleTicks);
            }
        }

        if (OperatingSystem.IsWindows() && GetSystemTimes(out var idle, out var kernel, out var user))
        {
            var kernelTicks = ToUInt64(kernel);
            var idleTicks = ToUInt64(idle);
            var userTicks = ToUInt64(user);
            var total = kernelTicks + userTicks;
            var busyIdle = idleTicks;
            return new CpuTimes(total, busyIdle);
        }

        return new CpuTimes(0, 0);
    }

    private static (long Used, long Total) ReadMemory()
    {
        if (OperatingSystem.IsLinux() && File.Exists("/proc/meminfo"))
        {
            long total = 0;
            long available = 0;
            foreach (var line in File.ReadLines("/proc/meminfo"))
            {
                if (line.StartsWith("MemTotal:", StringComparison.Ordinal))
                    total = ParseKb(line);
                else if (line.StartsWith("MemAvailable:", StringComparison.Ordinal))
                    available = ParseKb(line);
            }
            if (total > 0)
                return (Math.Max(0, total - available) * 1024, total * 1024);
        }

        if (OperatingSystem.IsWindows())
        {
            var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (GlobalMemoryStatusEx(ref status) && status.ullTotalPhys > 0)
            {
                var total = (long)status.ullTotalPhys;
                return (total - (long)status.ullAvailPhys, total);
            }
        }

        return (0, 0);
    }

    private static long ParseKb(string line)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 && long.TryParse(parts[1], out var kb) ? kb : 0;
    }

    private static double? CpuPercent(CpuTimes first, CpuTimes second)
    {
        var total = second.Total - first.Total;
        var idle = second.Idle - first.Idle;
        if (total <= 0 || idle < 0 || idle > total)
            return null;
        return (1 - idle / total) * 100.0;
    }

    private static double? Rate(long end, long start, double seconds)
    {
        if (seconds <= 0 || end < start)
            return null;
        return (end - start) / seconds;
    }

    private static ulong ToUInt64(FileTime value) => ((ulong)value.High << 32) | value.Low;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    internal readonly record struct CpuTimes(double Total, double Idle);

    internal sealed record Sample(
        DateTime TakenAt,
        CpuTimes Cpu,
        long MemoryUsed,
        long MemoryTotal,
        DiskSample[] Disks,
        Dictionary<string, (long Rx, long Tx)> Network,
        GpuSample[] Gpus);

    internal readonly record struct DiskSample(string Mount, long Used, long Total);

    internal readonly record struct GpuSample(string Name, double? UtilPercent, long MemoryUsed, long MemoryTotal);
}
