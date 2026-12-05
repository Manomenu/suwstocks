using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.Slack;

internal sealed class SlackOptions
{
    [Required]
    [Url]
    public string BaseUrl { get; init; } = "";

    public string Token { get; init; } = "";
}
