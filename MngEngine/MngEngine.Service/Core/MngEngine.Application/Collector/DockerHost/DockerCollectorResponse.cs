using MngEngine.Application.Collector.Common;
using MngEngine.Application.Features.Ingest;

namespace MngEngine.Application.Collector.DockerHost;

public record DockerCollectorResponse : BaseCollectorResponse
{
    public List<IngestMetric> Metrics { get; init; } = [];
}
