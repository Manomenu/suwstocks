namespace Suwstocks.Server.Research;

internal sealed class MorningRunOptions
{
    public bool Enabled { get; init; } = true;

    public TimeOnly Time { get; init; } = new(6, 0);

    public string TimeZone { get; init; } = "Europe/Warsaw";
}
