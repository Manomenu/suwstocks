using System.ComponentModel.DataAnnotations;

namespace Suwstocks.Server.Basics;

internal sealed class FrenchOptions
{
    [Required]
    [Url]
    public string BaseUrl { get; init; } = "";
}
