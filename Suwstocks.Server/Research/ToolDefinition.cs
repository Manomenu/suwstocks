using System.Text.Json;

namespace Suwstocks.Server.Research;

internal sealed record ToolDefinition(string Name, string Description, JsonElement Parameters);
