using MongoDB.Bson.Serialization.Attributes;

namespace MngAdmin.Domain.Entities;

/// <summary>
/// Singleton backup plan stored in the keeper database.
/// The scheduled job reads the clock; offsite copy reads the targets after a successful local backup.
/// </summary>
public class BackupPlan
{
    public const string DocumentId = "default";

    [BsonId]
    public string Id { get; set; } = DocumentId;

    [BsonElement("enabled")]
    public bool Enabled { get; set; } = true;

    /// <summary>Hour in Europe/Istanbul, 0-23.</summary>
    [BsonElement("hour")]
    public int Hour { get; set; }

    /// <summary>Minute in Europe/Istanbul, 0-59.</summary>
    [BsonElement("minute")]
    public int Minute { get; set; } = 45;

    [BsonElement("timeoutSeconds")]
    public int TimeoutSeconds { get; set; } = 3600;

    [BsonElement("endpointUrl")]
    public string EndpointUrl { get; set; } = "http://mngadmin:5080/api/v1/backup/full";

    [BsonElement("targets")]
    public List<BackupTarget> Targets { get; set; } = new();

    [BsonElement("updatedAt")]
    public DateTime? UpdatedAt { get; set; }
}

public class BackupTarget
{
    [BsonElement("id")]
    public string Id { get; set; } = string.Empty;

    [BsonElement("name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("endpoint")]
    public string Endpoint { get; set; } = string.Empty;

    [BsonElement("accessKey")]
    public string AccessKey { get; set; } = string.Empty;

    [BsonElement("secretKey")]
    public string SecretKey { get; set; } = string.Empty;

    [BsonElement("prefix")]
    public string Prefix { get; set; } = "offsite";

    [BsonElement("keepDaily")]
    public int KeepDaily { get; set; } = 7;

    [BsonElement("keepWeekly")]
    public int KeepWeekly { get; set; } = 4;

    [BsonElement("keepMonthly")]
    public int KeepMonthly { get; set; } = 3;

    [BsonElement("enabled")]
    public bool Enabled { get; set; } = true;
}
