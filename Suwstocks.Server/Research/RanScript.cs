using System.Text.Json;

namespace Suwstocks.Server.Research;

internal sealed record RanScript(string Id, string Tool, JsonElement Input);
