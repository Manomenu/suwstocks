using Suwstocks.Server.Research;

namespace Suwstocks.Server.Tests.Research;

public sealed class FilingDocumentsTests
{
    private static readonly Uri Folder = new("https://www.sec.gov/Archives/edgar/data/1069183/000106918326000081/");

    [Fact]
    public void Each_document_of_the_escaped_index_headers_gets_its_type_description_and_address()
    {
        const string headers = """
            <pre>&lt;DOCUMENT&gt;
            &lt;TYPE&gt;8-K
            &lt;SEQUENCE&gt;1
            &lt;FILENAME&gt;axon-20261105.htm
            &lt;/DOCUMENT&gt;
            &lt;DOCUMENT&gt;
            &lt;TYPE&gt;EX-99.1
            &lt;SEQUENCE&gt;2
            &lt;FILENAME&gt;axon-ex991.htm
            &lt;DESCRIPTION&gt;PRESS RELEASE Q3 2026
            &lt;/DOCUMENT&gt;</pre>
            """;

        var documents = FilingDocuments.Of(headers, Folder);

        Assert.Equal(
            [
                new FilingDocument("8-K", "axon-20261105.htm", null, new Uri(Folder, "axon-20261105.htm")),
                new FilingDocument("EX-99.1", "axon-ex991.htm", "PRESS RELEASE Q3 2026", new Uri(Folder, "axon-ex991.htm")),
            ],
            documents
        );
    }
}
