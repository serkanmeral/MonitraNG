namespace MngDocument.Application.Configuration;

public class MngDocumentSettings
{
    public const string SectionName = "MngDocumentSettings";

    public ServerSettings Server { get; set; } = new();
    public string OpenApiServerPath { get; set; } = string.Empty;
    public DataGatewaySettings DataGateway { get; set; } = new();
    public ResourceSettings Resources { get; set; } = new();
    public DocumentRenderingSettings DocumentRendering { get; set; } = new();
    public CollaboraSettings Collabora { get; set; } = new();
    public WopiSettings Wopi { get; set; } = new();
    public EditorLimitsSettings EditorLimits { get; set; } = new();
    public EditorLockSettings EditorLock { get; set; } = new();
    public KeeperSettings Keeper { get; set; } = new();
    public DomainFooterProfileSettings FooterProfile { get; set; } = new();
    /// <summary>When true and footerBlocks empty, applies legacy Odak FooterInjector + FooterProfile.</summary>
    public bool LegacyOdakFooterEnabled { get; set; } = true;
    public DocumentGenerationSettings DocumentGeneration { get; set; } = new();
    /// <summary>D-N — document notifications (mail via MngNotifier).</summary>
    public DocumentNotificationsSettings Notifications { get; set; } = new();

    /// <summary>DI düz metin indeksi. Güvenlik olay indekslerinden ayrıdır.</summary>
    public OpenSearchSettings OpenSearch { get; set; } = new();

    /// <summary>İndeksli belgenin tek seferlik özeti. Model iş bitince bellekten iner.</summary>
    public SummarySettings Summary { get; set; } = new();

    /// <summary>Yüklenen dosyanın ClamAV taraması. Kapalıyken yeni yüklemeler taranmaz.</summary>
    public AntivirusSettings Antivirus { get; set; } = new();
}

public class AntivirusSettings
{
    public bool Enabled { get; set; }

    public string Host { get; set; } = "clamav";

    public int Port { get; set; } = 3310;

    public int TimeoutSeconds { get; set; } = 60;
}

public class OpenSearchSettings
{
    /// <summary>Cafe ve yerel Docker ağında OpenSearch. Boşsa indeks yazılmaz.</summary>
    public string BaseUrl { get; set; } = "http://opensearch:9200";
}

public class SummarySettings
{
    public string BaseUrl { get; set; } = "http://ollama:11434";
    public string Model { get; set; } = "qwen2.5:3b";
    public int NumCtx { get; set; } = 4096;
    public int ChunkChars { get; set; } = 6000;
    /// <summary>Parça özeti üst sınırı. Birleştirme bundan uzun olabilir.</summary>
    public int ChunkPredict { get; set; } = 150;
    public int MergePredict { get; set; } = 800;
    /// <summary>Parçalar bitene kadar model bellekte kalır. Son çağrı 0 gönderir.</summary>
    public int KeepAliveSeconds { get; set; } = 1800;
}

public class ServerSettings
{
    public string Host { get; set; } = "0.0.0.0";
    public int Port { get; set; } = 5095;
    public string Scheme { get; set; } = "http";
}

public class DataGatewaySettings
{
    public string BaseUrl { get; set; } = "http://mngdatagateway:5010";
    public string ApiVersion { get; set; } = "v1";
}

public class ResourceSettings
{
    /// <summary>Markdown içeriği için izin verilen maksimum karakter (Mongo'da text alanı).</summary>
    public int MaxMarkdownContentLength { get; set; } = 1_000_000;

    /// <summary>
    /// Yüklenen dosyanın çözülmüş üst boyutu. İstek metni bellekte birkaç kez kopyalandığı için
    /// Kestrel gövde sınırından daha düşüktür.
    /// </summary>
    public long MaxUploadBytes { get; set; } = 64L * 1024 * 1024;

    /// <summary>Tek seferde dönen ağaç/liste için üst sınır (DG sayfalama limiti).</summary>
    public int MaxTreeNodes { get; set; } = 5000;

    /// <summary>Klasör içeriği listesi varsayılan sayfa boyutu (bootstrap/browse/children).</summary>
    public int DefaultChildrenPageSize { get; set; } = 50;

    /// <summary>Klasör içeriği listesi üst sayfa boyutu.</summary>
    public int MaxChildrenPageSize { get; set; } = 200;

    /// <summary>
    /// Domain düzeyinde lean/full permission katalog önbelleği TTL (saniye). 0 = kapalı.
    /// </summary>
    public int PermissionSnapshotCacheTtlSeconds { get; set; } = 60;
}
