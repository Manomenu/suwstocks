namespace Suwstocks.Server.Research;

internal sealed class MorningRunOptions
{
    public TimeOnly Time { get; init; } = new(6, 0);

    public string TimeZone { get; init; } = "Europe/Warsaw";
}
