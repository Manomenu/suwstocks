using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Suwstocks.Server.WorkLog;

internal sealed partial class WorkLogFiles(IOptions<WorkLogOptions> options, TimeProvider clock, ILogger<WorkLogFiles> logger) : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly SemaphoreSlim gate = new(1, 1);

    public DateTimeOffset Now => clock.GetUtcNow();

    public async Task WriteAsync(WorkLine line)
    {
        var file = FileOf(DateOnly.FromDateTime(line.At.UtcDateTime));
        var text = JsonSerializer.Serialize(line, Json) + "\n";
        await gate.WaitAsync();
        try
        {
            Directory.CreateDirectory(options.Value.Folder);
            await File.AppendAllTextAsync(file, text);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            LogNotWritten(file, error);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<IReadOnlyList<WorkLine>> DayAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var file = FileOf(day);
        if (!File.Exists(file))
        {
            return [];
        }
        var lines = await File.ReadAllLinesAsync(file, cancellationToken);
        return
        [
            .. lines.Where(line => line.Length > 0).Select(line => JsonSerializer.Deserialize<WorkLine>(line, Json)).OfType<WorkLine>(),
        ];
    }

    public void Dispose() => gate.Dispose();

    private string FileOf(DateOnly day) =>
        Path.Combine(options.Value.Folder, day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".jsonl");

    [LoggerMessage(Level = LogLevel.Error, Message = "The work log could not write to {File}")]
    private partial void LogNotWritten(string file, Exception error);
}
