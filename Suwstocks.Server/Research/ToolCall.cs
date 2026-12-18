using System.Text.Json.Serialization;

namespace Suwstocks.Server.Research;

internal sealed record ToolCall(string Id, string Type, ToolFunction Function, [property: JsonIgnore] string? Script = null);
