using Anthropic.Models.Beta.Messages;

namespace Suwstocks.Server.Research;

internal sealed record OfferedTool(string Name, BetaToolUnion Tool, bool Web);
