using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal interface IResearchModel
{
    string Name { get; }

    Task<ServiceReply<ModelReply, ModelRefusal>> CompleteAsync(
        IReadOnlyList<ChatMessage> messages,
        IReadOnlyList<ChatTool> tools,
        IReadOnlySet<string>? offered,
        string? forcedTool,
        ModelThinking thinking,
        CancellationToken cancellationToken
    );
}
