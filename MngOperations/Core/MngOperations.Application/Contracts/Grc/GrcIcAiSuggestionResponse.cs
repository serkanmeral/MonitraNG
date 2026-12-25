namespace MngOperations.Application.Contracts.Grc;

public sealed class GrcIcAiSuggestionResponse
{
    public string Id { get; set; } = string.Empty;
    public string KaynakTuru { get; set; } = string.Empty;
    public string KaynakId { get; set; } = string.Empty;
    public string IsTuru { get; set; } = string.Empty;
    public string OneriJson { get; set; } = string.Empty;
    public string? KabulJson { get; set; }
    public string Durum { get; set; } = "bekliyor";
    public string? CreatedRecordId { get; set; }
    public string? CreatedDataset { get; set; }
    public List<string> CreatedRecordIds { get; set; } = [];
    public List<string> SkippedDuplicates { get; set; } = [];
}
