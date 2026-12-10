using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal interface IResearchModel
{
    string Name { get; }

    Task<ServiceReply<ModelReply, ModelRefusal>> CompleteAsync(
        IReadOnlyList<ChatMessage> messages,
        IReadOnlyList<ChatTool> tools,
        string? forcedTool,
        ModelThinking thinking,
        CancellationToken cancellationToken
    );

    Task<ServiceReply<WebSearchFound, ModelFailure>> SearchAsync(
        string query,
        int results,
        int replyTokens,
        CancellationToken cancellationToken
    );
}
