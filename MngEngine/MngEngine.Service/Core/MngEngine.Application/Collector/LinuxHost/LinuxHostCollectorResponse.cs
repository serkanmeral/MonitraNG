using MngEngine.Application.Collector.Common;
using MngEngine.Application.Features.Ingest;

namespace MngEngine.Application.Collector.LinuxHost
{
    public record LinuxHostCollectorResponse : BaseCollectorResponse
    {
        public List<IngestMetric> Metrics { get; init; } = [];
    }
}
