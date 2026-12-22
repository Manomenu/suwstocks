namespace Suwstocks.Server.Mcp;

internal sealed record ReadTool(string Name, string Route, string Description, Delegate Query);
