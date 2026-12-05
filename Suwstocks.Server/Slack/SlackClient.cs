using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Suwstocks.Server.Slack;

internal sealed partial class SlackClient(HttpClient http, IOptions<SlackOptions> options, ILogger<SlackClient> logger)
{
    public async Task<SlackPosted> PostMessageAsync(string channel, string text, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "chat.postMessage")
        {
            Content = JsonContent.Create(new { channel, text }),
        };
        if (options.Value.Token.Length > 0)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.Token);
        }
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogStatus((int)response.StatusCode);
                return SlackPosted.Failed(SlackFailure.Unavailable);
            }
            var reply = await response.Content.ReadFromJsonAsync<SlackReply>(JsonSerializerOptions.Web, cancellationToken);
            return Interpret(reply);
        }
        catch (Exception error)
            when (error is HttpRequestException or JsonException or OperationCanceledException && !cancellationToken.IsCancellationRequested
            )
        {
            LogNoAnswer(error.GetType().Name);
            return SlackPosted.Failed(SlackFailure.Unavailable);
        }
    }

    private SlackPosted Interpret(SlackReply? reply)
    {
        if (reply is { Ok: true, Ts: { } ts })
        {
            return SlackPosted.Success(ts);
        }
        var error = reply?.Error ?? "no_reply";
        LogRefused(error);
        return SlackPosted.Failed(
            error switch
            {
                "channel_not_found" => SlackFailure.ChannelNotFound,
                "not_authed"
                or "invalid_auth"
                or "account_inactive"
                or "token_revoked"
                or "token_expired"
                or "missing_scope"
                or "not_allowed_token_type" => SlackFailure.NotConfigured,
                _ => SlackFailure.Unavailable,
            }
        );
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Slack refused chat.postMessage: {Error}")]
    private partial void LogRefused(string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Slack answered chat.postMessage with HTTP {Status}")]
    private partial void LogStatus(int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Slack did not answer chat.postMessage: {Kind}")]
    private partial void LogNoAnswer(string kind);
}
