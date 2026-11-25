namespace MngAdmin.Application.Backup.DTOs;

public class BackupPlanDto
{
    public bool Enabled { get; set; } = true;
    public int Hour { get; set; }
    public int Minute { get; set; } = 45;
    public int TimeoutSeconds { get; set; } = 3600;
    public string EndpointUrl { get; set; } = "http://mngadmin:5080/api/v1/backup/full";
    public List<BackupTargetDto> Targets { get; set; } = new();
    public DateTime? UpdatedAt { get; set; }
}

public class BackupTargetDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Endpoint { get; set; } = string.Empty;
    public string AccessKey { get; set; } = string.Empty;
    public bool SecretKeySet { get; set; }
    public string Prefix { get; set; } = "offsite";
    public int KeepDaily { get; set; } = 7;
    public int KeepWeekly { get; set; } = 4;
    public int KeepMonthly { get; set; } = 3;
    public bool Enabled { get; set; } = true;
}

public class BackupPlanWriteDto
{
    public bool Enabled { get; set; } = true;
    public int Hour { get; set; }
    public int Minute { get; set; } = 45;
    public int TimeoutSeconds { get; set; } = 3600;
    public string? EndpointUrl { get; set; }
    public List<BackupTargetWriteDto> Targets { get; set; } = new();
}

public class BackupTargetWriteDto
{
    public string? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>Empty keeps the stored access key.</summary>
    public string? AccessKey { get; set; }

    /// <summary>Empty keeps the stored secret. A new target requires a secret.</summary>
    public string? SecretKey { get; set; }

    public string? Prefix { get; set; }
    public int KeepDaily { get; set; } = 7;
    public int KeepWeekly { get; set; } = 4;
    public int KeepMonthly { get; set; } = 3;
    public bool Enabled { get; set; } = true;
}
