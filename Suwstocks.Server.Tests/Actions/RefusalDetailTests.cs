using Suwstocks.Ontology.Actions;

namespace Suwstocks.Server.Tests.Actions;

public sealed class RefusalDetailTests
{
    [Fact]
    public void Every_refusal_tells_the_caller_what_to_do() =>
        Assert.All(Enum.GetValues<ActionRefusal>(), reason => Assert.False(string.IsNullOrWhiteSpace(RefusalDetail.Of(reason))));
}
