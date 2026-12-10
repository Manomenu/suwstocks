namespace Suwstocks.Server.Basics;

internal sealed class BasicsOptions
{
    public const string Section = "Basics";

    public bool Enabled { get; init; } = true;

    public TimeSpan Interval { get; init; } = TimeSpan.FromHours(6);
}
