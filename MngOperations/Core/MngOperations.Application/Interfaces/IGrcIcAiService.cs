using MngOperations.Application.Contracts.Grc;

namespace MngOperations.Application.Interfaces;

public interface IGrcIcAiService
{
    Task<GrcIcAiSuggestionResponse> SuggestAsync(
        GrcIcAiSuggestRequest request,
        CancellationToken cancellationToken = default,
        Func<string, CancellationToken, Task>? progress = null);
    Task<GrcIcAiSuggestionResponse> AcceptAsync(GrcIcAiDecisionRequest request, CancellationToken cancellationToken = default);
    Task<GrcIcAiSuggestionResponse> RejectAsync(string suggestionId, CancellationToken cancellationToken = default);
}
