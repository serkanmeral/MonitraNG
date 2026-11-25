using MngAdmin.Application.Backup.DTOs;

namespace MngAdmin.Application.Backup.Services;

public interface IBackupPlanService
{
    Task<BackupPlanDto> GetAsync(CancellationToken cancellationToken = default);

    Task<BackupPlanDto> SaveAsync(BackupPlanWriteDto request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OffsiteTargetCredentials>> GetEnabledTargetsAsync(CancellationToken cancellationToken = default);
}

public sealed class OffsiteTargetCredentials
{
    public required string Name { get; init; }
    public required string Endpoint { get; init; }
    public required string AccessKey { get; init; }
    public required string SecretKey { get; init; }
    public required string Prefix { get; init; }
}
