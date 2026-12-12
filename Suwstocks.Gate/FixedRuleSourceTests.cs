using System.Text.RegularExpressions;
using Suwgate.Architecture.Sources;

namespace Suwstocks.Gate;

public sealed partial class FixedRuleSourceTests
{
    private const string RepositoryLink = "https://github.com/Manomenu/suwstocks/blob/master/";

    private const string SpecFix =
        "a fixed rule under \"Cel i stałe\" names where it comes from: a link to the one place it is written (docs/notes/product-principles.md, docs/notes/owner-preferences.md, an ADR, AGENTS.md or an outside document), or, when only this spec uses it, the owner's decision or the measurement with its date (\"Twoja decyzja z 10 grudnia\", \"2026-12-10\"); a link into this repository points at a file that exists, and never at one of our own research pages";

    private const string PrincipleFix =
        "every principle in docs/notes/product-principles.md ends with \"Source:\" and the owner's decision with its date, a measurement or an outside document";

    [GeneratedRegex(@"<section data-role=""goal"">(?<body>.*?)</section>", RegexOptions.Singleline)]
    private static partial Regex GoalSection();

    [GeneratedRegex(@"<li><b>(?<lead>.*?)</b>(?<rest>.*?)</li>", RegexOptions.Singleline)]
    private static partial Regex Lead();

    [GeneratedRegex(@"<span class=""note"">(?<note>.*?)</span>", RegexOptions.Singleline)]
    private static partial Regex Note();

    [GeneratedRegex(@"<a href=""(?<href>[^""]+)""")]
    private static partial Regex Link();

    [GeneratedRegex(
        @"\b\d{4}-\d{2}-\d{2}\b|\b\d{1,2} (stycznia|lutego|marca|kwietnia|maja|czerwca|lipca|sierpnia|września|października|listopada|grudnia)\b"
    )]
    private static partial Regex Date();

    [GeneratedRegex(@"^- \*\*", RegexOptions.Multiline)]
    private static partial Regex PrincipleStart();

    private static IEnumerable<string> SourceProblems(string spec, Func<string, bool> exists)
    {
        var goal = GoalSection().Match(spec);
        if (!goal.Success)
        {
            yield return "has no \"Cel i stałe\" section";
            yield break;
        }

        foreach (Match lead in Lead().Matches(goal.Groups["body"].Value))
        {
            var name = lead.Groups["lead"].Value;
            var note = Note().Match(lead.Groups["rest"].Value);
            if (!note.Success)
            {
                yield return $"\"{name}\" has no source";
                continue;
            }

            var source = note.Groups["note"].Value;
            var links = Link().Matches(source).Select(link => link.Groups["href"].Value).ToList();
            if (links.Count == 0 && !Date().IsMatch(source))
            {
                yield return $"\"{name}\" has the source \"{source}\", neither a link nor a dated decision";
            }

            foreach (var href in links)
            {
                if (href.Contains("claude.ai/", StringComparison.Ordinal))
                {
                    yield return $"\"{name}\" cites our own page {href}";
                }
                else if (href.StartsWith(RepositoryLink, StringComparison.Ordinal))
                {
                    var path = href[RepositoryLink.Length..].Split('#')[0];
                    if (!exists(path))
                    {
                        yield return $"\"{name}\" links to {path}, which does not exist";
                    }
                }
            }
        }
    }

    private static IEnumerable<string> PrinciplesWithoutSource(string principles)
    {
        var starts = PrincipleStart().Matches(principles).Select(match => match.Index).ToList();
        return starts
            .Select((start, index) => principles[start..(index + 1 < starts.Count ? starts[index + 1] : principles.Length)])
            .Where(principle => !principle.Contains("Source:", StringComparison.Ordinal))
            .Select(principle => principle.Split("**")[1]);
    }

    [Fact]
    public void Every_fixed_rule_of_a_built_spec_names_its_source()
    {
        var repository = RepositoryFiles.Find();
        var paths = repository.Paths.ToHashSet(StringComparer.Ordinal);

        var problems = repository
            .Paths.Where(path =>
                path.StartsWith("docs/visual/spec/", StringComparison.Ordinal) && path.EndsWith(".html", StringComparison.Ordinal)
            )
            .SelectMany(path => SourceProblems(repository.Read(path), paths.Contains).Select(problem => $"{path}: {problem}"))
            .ToList();

        Assert.True(problems.Count == 0, $"{string.Join("; ", problems)}. Fix: {SpecFix}");
    }

    [Fact]
    public void Every_product_principle_names_its_source()
    {
        var missing = PrinciplesWithoutSource(RepositoryFiles.Find().Read("docs/notes/product-principles.md")).ToList();

        Assert.True(missing.Count == 0, $"{string.Join("; ", missing)}. Fix: {PrincipleFix}");
    }

    [Theory]
    [InlineData("""<span class="note">Twoja decyzja z 10 grudnia</span>""")]
    [InlineData("""<span class="note">Pomiar: 4 badania IOT, 2026-12-07</span>""")]
    [InlineData("""<span class="note"><a href="https://github.com/Manomenu/suwstocks/blob/master/AGENTS.md">AGENTS.md</a></span>""")]
    [InlineData("""<span class="note"><a href="https://platform.claude.com/docs">Dokumentacja Claude API</a></span>""")]
    public void A_linked_or_dated_source_is_let_through(string note) =>
        Assert.Empty(SourceProblems(Spec(note), path => path == "AGENTS.md"));

    [Theory]
    [InlineData("""<span class="note">stała produktu</span>""", "neither a link nor a dated decision")]
    [InlineData("""<span class="note">Twoja decyzja</span>""", "neither a link nor a dated decision")]
    [InlineData(
        """<span class="note"><a href="https://github.com/Manomenu/suwstocks/blob/master/docs/adr/0099-x.md">ADR</a></span>""",
        "does not exist"
    )]
    [InlineData("""<span class="note"><a href="https://claude.ai/artifact/abc">research</a></span>""", "cites our own page")]
    [InlineData("", "has no source")]
    public void A_source_that_cannot_be_followed_is_found(string note, string problem) =>
        Assert.Contains(problem, Assert.Single(SourceProblems(Spec(note), path => path == "AGENTS.md")), StringComparison.Ordinal);

    [Fact]
    public void A_spec_without_a_goal_section_is_found() =>
        Assert.Contains(
            "Cel i stałe",
            Assert.Single(SourceProblems("<section data-role=\"approach\"></section>", _ => true)),
            StringComparison.Ordinal
        );

    [Fact]
    public void A_principle_without_a_source_is_found() =>
        Assert.Equal(
            ["Second."],
            PrinciplesWithoutSource("- **First.** Goal: a. Source: the owner's decision, 2026-12-05.\n- **Second.** Goal: b.\n")
        );

    private static string Spec(string note) =>
        $"""<section data-role="goal"><ul class="leads"><li><b>A rule.</b> Why.{note}</li></ul></section>""";
}
