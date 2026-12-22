namespace Suwstocks.Server.Research;

internal sealed record NewsCheck(string Prompt, int Read, NewsFailure? Failure)
{
    public static readonly NewsCheck None = new("", 0, null);
}
