namespace Suwstocks.Server.Research;

internal sealed record SourceDay(DateOnly Today, bool Replay)
{
    public bool Knows(DateOnly day) => day <= Today;
}
