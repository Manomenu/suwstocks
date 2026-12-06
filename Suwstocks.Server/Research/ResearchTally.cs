using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal sealed class ResearchTally
{
    private readonly HashSet<Uri> documents = [];

    public int Facts { get; private set; }

    public int Events { get; private set; }

    public int Documents => documents.Count;

    public int News { get; set; }

    public int Searches { get; set; }

    public IReadOnlyList<ResearchAnswer> Answers { get; set; } = [];

    public int? BackDays { get; set; }

    public void Fact(Uri? source) => Count(source, () => Facts++);

    public void Event(Uri? source) => Count(source, () => Events++);

    private void Count(Uri? source, Action add)
    {
        add();
        if (source is not null)
        {
            documents.Add(source);
        }
    }
}
