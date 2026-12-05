using Microsoft.AspNetCore.Http.HttpResults;
using Suwbackkit.Server;
using Suwstocks.Server.Notes;
using Suwstocks.Server.Slack;

namespace Suwstocks.Server.Sharing;

internal static class SharingEndpoints
{
    public static void MapSharing(this IEndpointRouteBuilder routes) =>
        routes
            .MapPost("/notes/{id:guid}/share", Share)
            .ProducesRefusal<ShareRefusal>(StatusCodes.Status404NotFound)
            .ProducesRefusal<ShareRefusal>(StatusCodes.Status422UnprocessableEntity)
            .ProducesRefusal<ShareRefusal>(StatusCodes.Status502BadGateway)
            .ProducesRefusal<ShareRefusal>(StatusCodes.Status503ServiceUnavailable);

    private static async Task<Results<Ok<ShareReceipt>, ProblemHttpResult>> Share(
        Guid id,
        ShareRequest request,
        NoteStore notes,
        SlackClient slack,
        CancellationToken cancellationToken
    )
    {
        var note = await notes.FindAsync(id, cancellationToken);
        if (note is null)
        {
            return Refusals.Refuse(
                StatusCodes.Status404NotFound,
                "The note cannot be shared",
                ShareRefusal.NoteNotFound,
                "Share a note that exists: list the notes with GET /api/notes and use one of their ids."
            );
        }
        if (string.IsNullOrWhiteSpace(request.ChannelId))
        {
            return ChannelNotFound();
        }
        var posted = await slack.PostMessageAsync(request.ChannelId, note.Text, cancellationToken);
        return posted switch
        {
            { Ts: { } ts } => TypedResults.Ok(new ShareReceipt(request.ChannelId, ts)),
            { Failure: SlackFailure.ChannelNotFound } => ChannelNotFound(),
            { Failure: SlackFailure.NotConfigured } => Refusals.Refuse(
                StatusCodes.Status502BadGateway,
                "The note cannot be shared",
                ShareRefusal.IntegrationNotConfigured,
                "Set Slack:Token to a token Slack accepts (or point Slack:BaseUrl at the twin), then share again."
            ),
            _ => Refusals.Refuse(
                StatusCodes.Status503ServiceUnavailable,
                "The note cannot be shared",
                ShareRefusal.ServiceUnavailable,
                "Slack did not answer; the note is unchanged, try again later."
            ),
        };
    }

    private static ProblemHttpResult ChannelNotFound() =>
        Refusals.Refuse(
            StatusCodes.Status422UnprocessableEntity,
            "The note cannot be shared",
            ShareRefusal.ChannelNotFound,
            "Send a JSON body with the \"channelId\" of a Slack channel that exists."
        );
}
