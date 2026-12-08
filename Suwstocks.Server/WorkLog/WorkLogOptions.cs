using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.WorkLog;

internal sealed class WorkLogOptions
{
    public const string Section = "WorkLog";

    [Required]
    public string Folder { get; init; } = "";
}
