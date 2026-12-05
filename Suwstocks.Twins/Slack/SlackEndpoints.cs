namespace Suwstocks.Twins.Slack;

internal static class SlackEndpoints
{
    private const int DefaultLimit = 100;
    private const int MaxLimit = 999;

    public static void MapSlack(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/chat.postMessage", PostMessage);
        routes.MapMethods("/conversations.history", ["GET", "POST"], History);
    }

    private static async Task<IResult> PostMessage(HttpContext context, SlackState state)
    {
        state.CountRequest();
        var arguments = await SlackArguments.ReadAsync(context.Request, context.RequestAborted);
        if (Unauthorized(state, arguments) is { } unauthorized)
        {
            return unauthorized;
        }
        if (string.IsNullOrEmpty(arguments.Get("channel")))
        {
            return Error("missing_argument");
        }
        var channelId = state.ChannelIdOf(arguments.Get("channel") ?? "");
        if (channelId is null)
        {
            return Error("channel_not_found");
        }
        if (state.IsFailing(channelId))
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
        var text = arguments.Get("text");
        if (string.IsNullOrEmpty(text))
        {
            return Error("no_text");
        }
        var posted = state.Post(channelId, text);
        return Results.Json(new SlackPostReply(true, posted.ChannelId, posted.Message.Ts, posted.Message));
    }

    private static async Task<IResult> History(HttpContext context, SlackState state)
    {
        state.CountRequest();
        var arguments = await SlackArguments.ReadAsync(context.Request, context.RequestAborted);
        if (Unauthorized(state, arguments) is { } unauthorized)
        {
            return unauthorized;
        }
        var channelId = arguments.Get("channel") ?? "";
        if (!state.Knows(channelId))
        {
            return Error("channel_not_found");
        }
        if (state.IsFailing(channelId))
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
        var limit = int.TryParse(arguments.Get("limit"), out var requested) && requested > 0 ? Math.Min(requested, MaxLimit) : DefaultLimit;
        var messages = state.History(channelId);
        return Results.Json(new SlackHistoryReply(true, [.. messages.Take(limit)], messages.Count > limit, 0));
    }

    private static IResult? Unauthorized(SlackState state, SlackArguments arguments) =>
        string.IsNullOrEmpty(arguments.Token) ? Error("not_authed")
        : arguments.Token != state.Token ? Error("invalid_auth")
        : null;

    private static IResult Error(string error) => Results.Json(new SlackError(false, error));
}
