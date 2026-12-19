using System.Text.RegularExpressions;
using Suwgate.Architecture.Sources;

namespace Suwstocks.Gate;

public sealed partial class FixedRuleSourceTests
{
    private const string RepositoryLink = "https://github.com/Manomenu/suwstocks/blob/master/";

    private const string BuiltSpecs = "docs/visual/spec/";

    private const string DraftSpecs = "docs/draft/spec/";

    private const string SpecFix =
        "every spec has a \"Cel i fakty\" section whose goal (\"<p><b>Cel:</b>\") names its author (\"Twój cel.\", or \"Propozycja agenta.\" in a draft), and every lead under it carries its author first: \"Fakt:\" with a link or a dated measurement, \"Twoja decyzja\" (\"Twoje decyzje\") with a link to where its reason is written or with a date and the reason in the lead itself, \"Założenie:\" for what nobody has checked yet, or \"Propozycja agenta:\" in a draft only, since a built spec stands on the owner's approval; a link into this repository points at a file that exists, and never at one of our own research pages";

    private const string PrincipleFix =
        "every principle in docs/notes/product-principles.md ends with \"Source:\" and the owner's decision with its date, a measurement or an outside document";

    private static readonly string[] Authors = ["Fakt:", "Twoja decyzja", "Twoje decyzje", "Założenie:", "Propozycja agenta:"];

    [GeneratedRegex(@"<section data-role=""goal"">(?<body>.*?)</section>", RegexOptions.Singleline)]
    private static partial Regex GoalSection();

    [GeneratedRegex(@"<h2>(?<title>.*?)</h2>", RegexOptions.Singleline)]
    private static partial Regex Heading();

    [GeneratedRegex(@"<p><b>Cel:(?<goal>.*?)</p>", RegexOptions.Singleline)]
    private static partial Regex Goal();

    [GeneratedRegex(@"<li><b>(?<lead>.*?)</b>(?<rest>.*?)</li>", RegexOptions.Singleline)]
    private static partial Regex Lead();

    [GeneratedRegex(@"<span class=""note"">(?<note>.*?)</span>", RegexOptions.Singleline)]
    private static partial Regex Note();

    [GeneratedRegex(@"<a href=""(?<href>[^""]+)""")]
    private static partial Regex Link();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(
        @"\b\d{4}-\d{2}-\d{2}\b|\b\d{1,2} (stycznia|lutego|marca|kwietnia|maja|czerwca|lipca|sierpnia|września|października|listopada|grudnia)\b"
    )]
    private static partial Regex Date();

    [GeneratedRegex(@"^- \*\*", RegexOptions.Multiline)]
    private static partial Regex PrincipleStart();

    private static IEnumerable<string> SourceProblems(string spec, Func<string, bool> exists, bool built = true)
    {
        var section = GoalSection().Match(spec);
        if (!section.Success)
        {
            yield return "has no \"Cel i fakty\" section";
            yield break;
        }

        var body = section.Groups["body"].Value;
        if (Heading().Match(body).Groups["title"].Value.Trim() != "Cel i fakty")
        {
            yield return "names its goal section otherwise than \"Cel i fakty\"";
        }

        var goal = Goal().Match(body).Groups["goal"].Value;
        if (
            !goal.Contains("Twój cel", StringComparison.Ordinal) && (built || !goal.Contains("Propozycja agenta", StringComparison.Ordinal))
        )
        {
            yield return "has a goal without its author";
        }

        foreach (Match lead in Lead().Matches(body))
        {
            foreach (var problem in LeadProblems(lead, exists, built))
            {
                yield return problem;
            }
        }
    }

    private static IEnumerable<string> LeadProblems(Match lead, Func<string, bool> exists, bool built)
    {
        var name = lead.Groups["lead"].Value;
        var rest = lead.Groups["rest"].Value;
        var note = Note().Match(rest);
        if (!note.Success)
        {
            yield return $"\"{name}\" has no source";
            yield break;
        }

        var source = note.Groups["note"].Value;
        var author = Authors.FirstOrDefault(tag => source.StartsWith(tag, StringComparison.Ordinal));
        if (author is null)
        {
            yield return $"\"{name}\" has the source \"{source}\" without its author first";
            yield break;
        }
        if (author == "Propozycja agenta:" && built)
        {
            yield return $"\"{name}\" is an agent's proposal in a built spec";
        }

        var links = Link().Matches(source).Select(link => link.Groups["href"].Value).ToList();
        var checkable = author is "Fakt:" or "Twoja decyzja" or "Twoje decyzje";
        if (checkable && links.Count == 0 && !Date().IsMatch(source))
        {
            yield return $"\"{name}\" has the source \"{source}\", neither a link nor a dated decision";
        }
        var reason = Tag().Replace(rest.Replace(note.Value, "", StringComparison.Ordinal), "").Trim();
        if (author is "Twoja decyzja" or "Twoje decyzje" && links.Count == 0 && reason.Length == 0)
        {
            yield return $"\"{name}\" is a decision without its reason";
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

    private static IEnumerable<string> PrinciplesWithoutSource(string principles)
    {
        var starts = PrincipleStart().Matches(principles).Select(match => match.Index).ToList();
        return starts
            .Select((start, index) => principles[start..(index + 1 < starts.Count ? starts[index + 1] : principles.Length)])
            .Where(principle => !principle.Contains("Source:", StringComparison.Ordinal))
            .Select(principle => principle.Split("**")[1]);
    }

    [Fact]
    public void Every_fixed_rule_of_a_spec_names_its_author_and_source()
    {
        var repository = RepositoryFiles.Find();
        var paths = repository.Paths.ToHashSet(StringComparer.Ordinal);

        var problems = repository
            .Paths.Where(path =>
                (path.StartsWith(BuiltSpecs, StringComparison.Ordinal) || path.StartsWith(DraftSpecs, StringComparison.Ordinal))
                && path.EndsWith(".html", StringComparison.Ordinal)
            )
            .SelectMany(path =>
                SourceProblems(repository.Read(path), paths.Contains, path.StartsWith(BuiltSpecs, StringComparison.Ordinal))
                    .Select(problem => $"{path}: {problem}")
            )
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
    [InlineData("""<span class="note">Fakt: pomiar, 4 badania IOT, 2026-12-07</span>""")]
    [InlineData(
        """<span class="note">Twoja decyzja: <a href="https://github.com/Manomenu/suwstocks/blob/master/AGENTS.md">AGENTS.md</a></span>"""
    )]
    [InlineData("""<span class="note">Fakt: <a href="https://platform.claude.com/docs">Dokumentacja Claude API</a></span>""")]
    [InlineData("""<span class="note">Założenie: nikt tego nie zmierzył</span>""")]
    public void A_lead_with_its_author_and_a_source_is_let_through(string note) =>
        Assert.Empty(SourceProblems(Spec(note), path => path == "AGENTS.md"));

    [Theory]
    [InlineData("""<span class="note">stała produktu</span>""", "without its author first")]
    [InlineData("""<span class="note">Twoja decyzja</span>""", "neither a link nor a dated decision")]
    [InlineData("""<span class="note">Fakt: dokumentacja dostawcy</span>""", "neither a link nor a dated decision")]
    [InlineData("""<span class="note">Propozycja agenta: limit 3</span>""", "an agent's proposal in a built spec")]
    [InlineData(
        """<span class="note">Twoja decyzja: <a href="https://github.com/Manomenu/suwstocks/blob/master/docs/adr/0099-x.md">ADR</a></span>""",
        "does not exist"
    )]
    [InlineData("""<span class="note">Fakt: <a href="https://claude.ai/artifact/abc">research</a></span>""", "cites our own page")]
    [InlineData("", "has no source")]
    public void A_lead_that_cannot_be_followed_is_found(string note, string problem) =>
        Assert.Contains(problem, Assert.Single(SourceProblems(Spec(note), path => path == "AGENTS.md")), StringComparison.Ordinal);

    [Fact]
    public void A_decision_without_a_reason_is_found() =>
        Assert.Contains(
            "without its reason",
            Assert.Single(
                SourceProblems(
                    """<section data-role="goal"><h2>Cel i fakty</h2><p><b>Cel:</b> a. <span class="muted">Twój cel.</span></p><ul class="leads"><li><b>A rule.</b><span class="note">Twoja decyzja z 10 grudnia</span></li></ul></section>""",
                    _ => true
                )
            ),
            StringComparison.Ordinal
        );

    [Fact]
    public void An_agent_proposal_is_let_through_in_a_draft() =>
        Assert.Empty(
            SourceProblems(
                """<section data-role="goal"><h2>Cel i fakty</h2><p><b>Cel:</b> a. <span class="muted">Propozycja agenta.</span></p><ul class="leads"><li><b>A rule.</b> Why.<span class="note">Propozycja agenta: limit 3</span></li></ul></section>""",
                _ => true,
                built: false
            )
        );

    [Fact]
    public void A_goal_without_its_author_is_found() =>
        Assert.Contains(
            "goal without its author",
            Assert.Single(SourceProblems("""<section data-role="goal"><h2>Cel i fakty</h2><p><b>Cel:</b> a.</p></section>""", _ => true)),
            StringComparison.Ordinal
        );

    [Fact]
    public void A_goal_section_named_otherwise_is_found() =>
        Assert.Contains(
            "otherwise than",
            Assert.Single(
                SourceProblems(
                    """<section data-role="goal"><h2>Cel i stałe</h2><p><b>Cel:</b> a. <span class="muted">Twój cel.</span></p></section>""",
                    _ => true
                )
            ),
            StringComparison.Ordinal
        );

    [Fact]
    public void A_spec_without_a_goal_section_is_found() =>
        Assert.Contains(
            "Cel i fakty",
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
        $"""<section data-role="goal"><h2>Cel i fakty</h2><p><b>Cel:</b> a. <span class="muted">Twój cel.</span></p><ul class="leads"><li><b>A rule.</b> Why.{note}</li></ul></section>""";
}
