using Microsoft.Extensions.Options;
using MongoDB.Driver;
using MngAdmin.Application.Backup.DTOs;
using MngAdmin.Application.Backup.Services;
using MngAdmin.Application.Configuration;
using MngAdmin.Domain.Entities;

namespace MngAdmin.Persistence.Backup;

public class BackupPlanService : IBackupPlanService
{
    private const string CollectionName = "backup_plan";
    private readonly IMongoClient _mongoClient;
    private readonly MngAdminSettings _settings;

    public BackupPlanService(IMongoClient mongoClient, IOptions<MngAdminSettings> settings)
    {
        _mongoClient = mongoClient ?? throw new ArgumentNullException(nameof(mongoClient));
        _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
    }

    public async Task<BackupPlanDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var stored = await FindAsync(cancellationToken);
        return ToDto(stored ?? new BackupPlan());
    }

    public async Task<BackupPlanDto> SaveAsync(BackupPlanWriteDto request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var existing = await FindAsync(cancellationToken) ?? new BackupPlan();
        var plan = Merge(existing, request);
        plan.UpdatedAt = DateTime.UtcNow;

        var collection = Collection();
        await collection.ReplaceOneAsync(
            Builders<BackupPlan>.Filter.Eq(p => p.Id, BackupPlan.DocumentId),
            plan,
            new ReplaceOptions { IsUpsert = true },
            cancellationToken);

        return ToDto(plan);
    }

    public async Task<IReadOnlyList<OffsiteTargetCredentials>> GetEnabledTargetsAsync(CancellationToken cancellationToken = default)
    {
        var stored = await FindAsync(cancellationToken);
        if (stored == null)
            return Array.Empty<OffsiteTargetCredentials>();

        return stored.Targets
            .Where(target => target.Enabled && !string.IsNullOrWhiteSpace(target.Endpoint))
            .Select(target => new OffsiteTargetCredentials
            {
                Name = target.Name,
                Endpoint = target.Endpoint,
                AccessKey = target.AccessKey,
                SecretKey = target.SecretKey,
                Prefix = string.IsNullOrWhiteSpace(target.Prefix) ? "offsite" : target.Prefix
            })
            .ToList();
    }

    private IMongoCollection<BackupPlan> Collection()
    {
        var db = _mongoClient.GetDatabase(_settings.MongoDB.MngKeeperDatabaseName);
        return db.GetCollection<BackupPlan>(CollectionName);
    }

    private async Task<BackupPlan?> FindAsync(CancellationToken cancellationToken)
    {
        return await Collection()
            .Find(Builders<BackupPlan>.Filter.Eq(p => p.Id, BackupPlan.DocumentId))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static BackupPlan Merge(BackupPlan existing, BackupPlanWriteDto request)
    {
        if (request.Hour is < 0 or > 23)
            throw new ArgumentException("Hour must be between 0 and 23.");
        if (request.Minute is < 0 or > 59)
            throw new ArgumentException("Minute must be between 0 and 59.");
        if (request.TimeoutSeconds is < 60 or > 86400)
            throw new ArgumentException("Timeout must be between 60 and 86400 seconds.");

        var endpoint = string.IsNullOrWhiteSpace(request.EndpointUrl)
            ? existing.EndpointUrl
            : request.EndpointUrl.Trim();
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var endpointUri) ||
            (endpointUri.Scheme != Uri.UriSchemeHttp && endpointUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("Backup endpoint must be an absolute http or https URL.");
        }

        var previous = existing.Targets.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
        var targets = new List<BackupTarget>();
        foreach (var incoming in request.Targets ?? new List<BackupTargetWriteDto>())
        {
            var name = (incoming.Name ?? string.Empty).Trim();
            var address = (incoming.Endpoint ?? string.Empty).Trim();
            if (name.Length == 0)
                throw new ArgumentException("Each target needs a name.");
            if (!Uri.TryCreate(address, UriKind.Absolute, out var targetUri) ||
                (targetUri.Scheme != Uri.UriSchemeHttp && targetUri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException($"Target '{name}' needs an absolute http or https address.");
            }

            var id = string.IsNullOrWhiteSpace(incoming.Id) ? Guid.NewGuid().ToString("N") : incoming.Id.Trim();
            previous.TryGetValue(id, out var prior);

            var accessKey = (incoming.AccessKey ?? string.Empty).Trim();
            if (accessKey.Length == 0)
            {
                if (prior == null || string.IsNullOrEmpty(prior.AccessKey))
                    throw new ArgumentException($"Target '{name}' needs an access key.");
                accessKey = prior.AccessKey;
            }

            var secretKey = (incoming.SecretKey ?? string.Empty).Trim();
            if (secretKey.Length == 0)
            {
                if (prior == null || string.IsNullOrEmpty(prior.SecretKey))
                    throw new ArgumentException($"Target '{name}' needs a secret key.");
                secretKey = prior.SecretKey;
            }

            var prefix = string.IsNullOrWhiteSpace(incoming.Prefix) ? "offsite" : incoming.Prefix.Trim().Trim('/');
            if (prefix.Length == 0 || prefix.Contains("..", StringComparison.Ordinal) || prefix.Contains('\\'))
                throw new ArgumentException($"Target '{name}' has an invalid prefix.");

            if (incoming.KeepDaily < 1 || incoming.KeepWeekly < 1 || incoming.KeepMonthly < 1)
                throw new ArgumentException($"Target '{name}' retention counts must be at least 1.");

            targets.Add(new BackupTarget
            {
                Id = id,
                Name = name,
                Endpoint = address,
                AccessKey = accessKey,
                SecretKey = secretKey,
                Prefix = prefix,
                KeepDaily = incoming.KeepDaily,
                KeepWeekly = incoming.KeepWeekly,
                KeepMonthly = incoming.KeepMonthly,
                Enabled = incoming.Enabled
            });
        }

        return new BackupPlan
        {
            Id = BackupPlan.DocumentId,
            Enabled = request.Enabled,
            Hour = request.Hour,
            Minute = request.Minute,
            TimeoutSeconds = request.TimeoutSeconds,
            EndpointUrl = endpoint,
            Targets = targets,
            UpdatedAt = existing.UpdatedAt
        };
    }

    private static BackupPlanDto ToDto(BackupPlan plan)
    {
        return new BackupPlanDto
        {
            Enabled = plan.Enabled,
            Hour = plan.Hour,
            Minute = plan.Minute,
            TimeoutSeconds = plan.TimeoutSeconds,
            EndpointUrl = plan.EndpointUrl,
            UpdatedAt = plan.UpdatedAt,
            Targets = plan.Targets.Select(target => new BackupTargetDto
            {
                Id = target.Id,
                Name = target.Name,
                Endpoint = target.Endpoint,
                AccessKey = target.AccessKey,
                SecretKeySet = !string.IsNullOrEmpty(target.SecretKey),
                Prefix = target.Prefix,
                KeepDaily = target.KeepDaily,
                KeepWeekly = target.KeepWeekly,
                KeepMonthly = target.KeepMonthly,
                Enabled = target.Enabled
            }).ToList()
        };
    }
}
