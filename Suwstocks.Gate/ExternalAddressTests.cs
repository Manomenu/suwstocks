using System.Net;
using System.Text.RegularExpressions;
using Suwgate.Architecture.Sources;

namespace Suwstocks.Gate;

public sealed partial class ExternalAddressTests
{
    private const string Fix =
        "the address of an outside service belongs in configuration (OpenRouter:BaseUrl, Sec:BaseUrl and Sec:DataUrl in Suwstocks.Server/appsettings.json, the twin's address in appsettings.Development.json), read through an options class; server code names no host";

    [GeneratedRegex(@"https?://(?<host>\[[^\]]+\]|[^/\s""'\\:?#]+)")]
    private static partial Regex Address();

    private static bool Loopback(string host) =>
        host == "localhost" || (IPAddress.TryParse(host.Trim('[', ']'), out var address) && IPAddress.IsLoopback(address));

    private static List<string> ExternalHosts(string code) =>
        [.. Address().Matches(code).Select(match => match.Groups["host"].Value).Where(host => !Loopback(host)).Distinct()];

    [Fact]
    [Trait("criterion", "AC-service-twin-9")]
    public void Server_code_names_no_external_host()
    {
        var repository = RepositoryFiles.Find();

        var offenders = repository
            .Paths.Where(path =>
                path.StartsWith("Suwstocks.Server/", StringComparison.Ordinal) && path.EndsWith(".cs", StringComparison.Ordinal)
            )
            .SelectMany(path => ExternalHosts(repository.Read(path)).Select(host => $"{path}: {host}"))
            .ToList();

        Assert.True(offenders.Count == 0, $"{string.Join("; ", offenders)}. Fix: {Fix}");
    }

    [Theory]
    [InlineData("var url = \"https://openrouter.ai/api/v1/chat/completions\";", "openrouter.ai")]
    [InlineData("client.BaseAddress = new Uri(\"http://data.sec.gov:8080/x\");", "data.sec.gov")]
    [InlineData("const string Api = \"https://[2001:db8::1]/api\";", "[2001:db8::1]")]
    [Trait("criterion", "AC-service-twin-9")]
    public void An_address_of_an_external_host_written_in_code_is_found(string code, string host) =>
        Assert.Equal([host], ExternalHosts(code));

    [Theory]
    [InlineData("var url = \"http://127.0.0.1:6770/openrouter/api/v1/\";")]
    [InlineData("var url = \"http://localhost:5000\";")]
    [InlineData("var url = \"http://[::1]:5000\";")]
    [InlineData("var text = \"no address here\";")]
    [Trait("criterion", "AC-service-twin-9")]
    public void A_loopback_address_or_no_address_is_let_through(string code) => Assert.Empty(ExternalHosts(code));
}
