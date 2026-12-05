using System.Text.Json;

namespace Suwstocks.Twins.Slack;

internal sealed class SlackArguments
{
    private const string BearerPrefix = "Bearer ";

    private readonly Dictionary<string, string> values = new(StringComparer.Ordinal);

    public string? Token => BearerToken ?? Get("token");

    private string? BearerToken { get; init; }

    public string? Get(string name) => values.GetValueOrDefault(name);

    public static async Task<SlackArguments> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        var header = request.Headers.Authorization.ToString();
        var arguments = new SlackArguments
        {
            BearerToken = header.StartsWith(BearerPrefix, StringComparison.Ordinal) ? header[BearerPrefix.Length..] : null,
        };
        foreach (var pair in request.Query)
        {
            arguments.values[pair.Key] = pair.Value.ToString();
        }
        if (request.HasFormContentType)
        {
            foreach (var pair in await request.ReadFormAsync(cancellationToken))
            {
                arguments.values[pair.Key] = pair.Value.ToString();
            }
        }
        else if (request.HasJsonContentType())
        {
            await arguments.ReadJsonAsync(request, cancellationToken);
        }
        return arguments;
    }

    private async Task ReadJsonAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        try
        {
            using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return;
            }
            foreach (var property in document.RootElement.EnumerateObject())
            {
                values[property.Name] =
                    property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() ?? "" : property.Value.ToString();
            }
        }
        catch (JsonException)
        {
            values.Clear();
        }
    }
}
