using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MngAdmin.Application.Backup.DTOs;
using MngAdmin.Application.Backup.Services;
using MngAdmin.Application.Configuration;
using Minio;
using Minio.DataModel.Args;

namespace MngAdmin.Infrastructure.Backup.Services;

/// <summary>
/// Copies the local Silo into each enabled remote target after a successful full backup.
/// Each run is stored under {yyyy-MM-dd}/{HH-mm-ss}/ in Turkey time, so a later run the same day does not replace it.
/// The remote write key cannot delete. A portal job keeps the newest run folders and removes the older ones.
/// </summary>
public class OffsiteCopyService : IOffsiteCopyService
{
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    private readonly ILogger<OffsiteCopyService> _logger;
    private readonly IBackupPlanService _planService;
    private readonly MngAdminSettings _settings;

    public OffsiteCopyService(
        ILogger<OffsiteCopyService> logger,
        IBackupPlanService planService,
        IOptions<MngAdminSettings> settings)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _planService = planService ?? throw new ArgumentNullException(nameof(planService));
        _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
    }

    public async Task<OffsiteCopyBatchDto> CopyAsync(CancellationToken cancellationToken = default)
    {
        var batch = new OffsiteCopyBatchDto();
        var targets = await _planService.GetEnabledTargetsAsync(cancellationToken);
        if (targets.Count == 0)
        {
            _logger.LogInformation("No enabled offsite targets. The local backup stays local.");
            return batch;
        }

        var started = DateTime.UtcNow.Add(TurkeyOffset);
        var runFolder = $"{started:yyyy-MM-dd}/{started:HH-mm-ss}";
        using var source = CreateSourceClient();
        foreach (var target in targets)
        {
            var domains = new List<OffsiteTargetDomainDto>();
            var result = await CopyTargetAsync(source, target, runFolder, domains, cancellationToken);
            batch.Targets.Add(result);
            batch.TargetDomains.AddRange(domains);
        }

        return batch;
    }

    private async Task<OffsiteCopyDto> CopyTargetAsync(
        IMinioClient source,
        OffsiteTargetCredentials target,
        string runFolder,
        List<OffsiteTargetDomainDto> domains,
        CancellationToken cancellationToken)
    {
        var result = new OffsiteCopyDto { Name = target.Name, Status = "completed" };
        if (!TryBucketName(target.Prefix, out var destinationBucket))
        {
            result.Status = "failed";
            result.ErrorMessage = "Target prefix cannot be used as a bucket name.";
            _logger.LogError("Offsite target {Target} has an invalid prefix", target.Name);
            return result;
        }

        try
        {
            using var destination = CreateDestinationClient(target);
            var buckets = await source.ListBucketsAsync(cancellationToken);
            foreach (var bucket in buckets.Buckets)
            {
                var bucketWatch = Stopwatch.StartNew();
                var bucketCopy = new OffsiteTargetDomainDto
                {
                    TargetName = target.Name,
                    BucketName = bucket.Name,
                    Status = "completed",
                    Path = $"{destinationBucket}/{runFolder}/{bucket.Name}/"
                };

                var listArgs = new ListObjectsArgs()
                    .WithBucket(bucket.Name)
                    .WithRecursive(true);

                try
                {
                    await foreach (var item in source.ListObjectsEnumAsync(listArgs, cancellationToken))
                    {
                        if (item.IsDir || string.IsNullOrEmpty(item.Key) || IsKeep(item.Key))
                            continue;

                        var destinationKey = $"{runFolder}/{bucket.Name}/{item.Key}";
                        var tempFile = Path.GetTempFileName();
                        try
                        {
                            var getArgs = new GetObjectArgs()
                                .WithBucket(bucket.Name)
                                .WithObject(item.Key)
                                .WithFile(tempFile);
                            await source.GetObjectAsync(getArgs, cancellationToken);

                            var size = new FileInfo(tempFile).Length;
                            await using var stream = File.OpenRead(tempFile);
                            var putArgs = new PutObjectArgs()
                                .WithBucket(destinationBucket)
                                .WithObject(destinationKey)
                                .WithStreamData(stream)
                                .WithObjectSize(size)
                                .WithContentType(ContentTypeFor(item.Key));
                            await destination.PutObjectAsync(putArgs, cancellationToken);

                            result.ObjectCount++;
                            result.BytesCopied += size;
                            if (IsDocument(item.Key))
                            {
                                bucketCopy.FileCount++;
                                bucketCopy.FileBytes += size;
                            }
                        }
                        catch (Exception objectEx)
                        {
                            result.Status = "failed";
                            result.ErrorMessage ??= objectEx.Message;
                            bucketCopy.Status = "failed";
                            bucketCopy.ErrorMessage ??= objectEx.Message;
                            _logger.LogError(objectEx, "Offsite copy of {Bucket}/{Key} to {Target} failed", bucket.Name, item.Key, target.Name);
                        }
                        finally
                        {
                            TryDelete(tempFile);
                        }
                    }
                }
                catch (Exception bucketEx)
                {
                    result.Status = "failed";
                    result.ErrorMessage ??= bucketEx.Message;
                    bucketCopy.Status = "failed";
                    bucketCopy.ErrorMessage ??= bucketEx.Message;
                    _logger.LogError(bucketEx, "Offsite copy of bucket {Bucket} to {Target} failed", bucket.Name, target.Name);
                }
                finally
                {
                    bucketWatch.Stop();
                    bucketCopy.DurationMs = bucketWatch.ElapsedMilliseconds;
                    domains.Add(bucketCopy);
                }
            }

            if (result.Status == "completed")
            {
                _logger.LogInformation(
                    "Offsite copy to {Target} stored {Count} objects ({Bytes} bytes) under {Bucket}/{RunFolder}",
                    target.Name, result.ObjectCount, result.BytesCopied, destinationBucket, runFolder);
            }
        }
        catch (Exception ex)
        {
            result.Status = "failed";
            result.ErrorMessage ??= ex.Message;
            _logger.LogError(ex, "Offsite copy to {Target} failed", target.Name);
        }

        return result;
    }

    private IMinioClient CreateSourceClient()
    {
        var minio = _settings.MinIO ?? throw new InvalidOperationException("Local object store settings are missing.");
        return new MinioClient()
            .WithEndpoint(minio.Endpoint)
            .WithCredentials(minio.AccessKey, minio.SecretKey)
            .WithSSL(minio.UseSSL)
            .Build();
    }

    private static IMinioClient CreateDestinationClient(OffsiteTargetCredentials target)
    {
        if (!Uri.TryCreate(target.Endpoint, UriKind.Absolute, out var uri))
            throw new InvalidOperationException($"Target '{target.Name}' address is not a URL.");

        var endpoint = uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";
        return new MinioClient()
            .WithEndpoint(endpoint)
            .WithCredentials(target.AccessKey, target.SecretKey)
            .WithSSL(string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            .Build();
    }

    private static bool TryBucketName(string prefix, out string bucketName)
    {
        bucketName = (prefix ?? string.Empty).Trim().Trim('/').ToLowerInvariant();
        if (bucketName.Length is < 3 or > 63)
            return false;
        if (bucketName.Contains("..", StringComparison.Ordinal) || bucketName.Contains('/'))
            return false;
        foreach (var character in bucketName)
        {
            if (character is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '.'))
                return false;
        }
        return true;
    }

    private static bool IsDump(string key) =>
        key.StartsWith("backup/", StringComparison.OrdinalIgnoreCase) ||
        key.StartsWith("backups/", StringComparison.OrdinalIgnoreCase);

    private static bool IsKeep(string key) =>
        key.Equals(".keep", StringComparison.OrdinalIgnoreCase) ||
        key.EndsWith("/.keep", StringComparison.OrdinalIgnoreCase);

    private static bool IsDocument(string key) => !IsDump(key) && !IsKeep(key);

    private static string ContentTypeFor(string key)
    {
        if (key.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            return "application/zip";
        if (key.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
            return "application/gzip";
        return "application/octet-stream";
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // The next process start can remove a leftover temp file.
        }
    }
}
