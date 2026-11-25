using MediatR;
using MngEngine.Application.Collector.Common;

namespace MngEngine.Application.Collector.DockerHost;

public record DockerCollectorRequest : BaseCollectorRequest, IRequest<DockerCollectorResponse>;
