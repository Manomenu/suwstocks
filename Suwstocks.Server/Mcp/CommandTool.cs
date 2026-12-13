namespace Suwstocks.Server.Mcp;

internal sealed record CommandTool(string Name, string Description, Delegate Command);
