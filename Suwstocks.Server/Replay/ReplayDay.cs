namespace Suwstocks.Server.Replay;

internal sealed record ReplayDay(DateOnly Day, DateTimeOffset Morning, DateTimeOffset EnteredAt);
