using DanceVisualiser.Choreography.Model;
using DanceVisualiser.Choreography.Yaml;

namespace DanceVisualiser.Choreography.Tests;

[TestClass]
public class YamlTests
{
    [TestMethod]
    public void The_content_folder_loads_without_problems()
    {
        (Catalog? catalog, IReadOnlyList<string> errors) = ContentLoader.TryLoad(Content.Directory);
        Assert.AreEqual(0, errors.Count, string.Join("\n", errors));
        Assert.IsNotNull(catalog);
        Assert.AreEqual(2, catalog.Dances.Count);
        Assert.IsTrue(catalog.Figures.Count >= 7);
    }

    [TestMethod]
    public void A_dance_has_a_slug_for_its_address()
    {
        Assert.AreEqual("salsa", Content.Catalog.Dance("salsa-la").Slug);
        Assert.AreEqual("salsa-la", Content.Catalog.FindDanceBySlug("salsa")?.Id);

        IReadOnlyList<DanceStyle> dances = ContentYaml.ParseDances("""
            dances:
              - { id: tango, name: Tango, bpm: 120, separation: 0.3 }
            """);
        Assert.AreEqual("tango", dances[0].Slug, "without a slug the id is the address");
    }

    [TestMethod]
    public void A_slug_must_be_free_and_unique()
    {
        string directory = Path.Combine(Path.GetTempPath(), "dansen-slug-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "dances.yaml"), """
                dances:
                  - { id: salsa-la, slug: salsa, name: Salsa LA, bpm: 180, separation: 0.6 }
                  - { id: salsa-on2, slug: salsa, name: Salsa On2, bpm: 180, separation: 0.6 }
                  - { id: kizomba, slug: dagboek, name: Kizomba, bpm: 90, separation: 0.2 }
                  - { id: zouk, slug: Zouk!, name: Zouk, bpm: 90, separation: 0.3 }
                """);
            (_, IReadOnlyList<string> errors) = ContentLoader.TryLoad(directory);
            string all = string.Join("\n", errors);
            StringAssert.Contains(all, "slug 'salsa' hoort bij salsa-la en salsa-on2");
            StringAssert.Contains(all, "slug 'dagboek' is al een pagina van de site");
            StringAssert.Contains(all, "slug 'Zouk!' mag alleen kleine letters");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    public static IEnumerable<object[]> Figures() =>
        Content.Catalog.Figures.OrderBy(f => f.Key).Select(f => new object[] { f.Key });

    [TestMethod]
    [DynamicData(nameof(Figures), DynamicDataSourceType.Method)]
    public void Writing_a_figure_reads_back_as_the_same_figure(string key)
    {
        Figure figure = Content.Catalog.Figure(key);
        string yaml = FigureYamlWriter.Write(figure);
        Figure again = ContentYaml.ParseFigure(yaml, key);

        AssertSame(figure, again);
        Assert.AreEqual(yaml, FigureYamlWriter.Write(again), "writing is not stable");
    }

    [TestMethod]
    public void Unknown_keys_are_refused_with_the_line()
    {
        string yaml = """
            id: test
            name: Test
            dance: salsa-la
            lead:
              - count: 1
                left: { too: [0, 0.2] }
            """;
        ContentException e = Assert.ThrowsException<ContentException>(() => ContentYaml.ParseFigure(yaml, "test.yaml"));
        StringAssert.Contains(e.Message, "test.yaml:6");
        StringAssert.Contains(e.Message, "unknown key 'too'");
    }

    [TestMethod]
    public void A_foot_is_a_step_a_tap_or_a_pivot()
    {
        Figure figure = ContentYaml.ParseFigure("""
            id: test
            name: Test
            dance: bachata
            lead:
              - count: 1
                left: { to: [-0.3, 0], angle: 10, via: [-0.2, 0.1], half: true }
                right: { pivot: 90 }
              - count: 2
                right: { tap: [0.1, 0] }
                left: replace
              - count: 3
                left: half
                balance: [0, -0.3]
                hip: [0.04, 0]
                say: eigen tekst
            """);

        IReadOnlyList<CountStep> steps = figure.Lead.Steps;
        Assert.AreEqual(new FootAction(FootActionKind.Step, new Vec2(-0.3, 0), 10, new Vec2(-0.2, 0.1), true), steps[0].Left);
        Assert.AreEqual(new FootAction(FootActionKind.Pivot, Angle: 90), steps[0].Right);
        Assert.AreEqual(new FootAction(FootActionKind.Tap, new Vec2(0.1, 0), Half: true), steps[1].Right);
        Assert.AreEqual(FootAction.Replace, steps[1].Left);
        Assert.AreEqual(FootAction.HalfFoot, steps[2].Left);
        Assert.AreEqual(new Balance(false, new Vec2(0, -0.3)), steps[2].Balance);
        Assert.AreEqual("eigen tekst", steps[2].Say);
        Assert.AreEqual(RolePartKind.Opposite, figure.Follow.Kind);
    }

    [TestMethod]
    public void The_validator_explains_what_is_wrong()
    {
        Figure figure = new(
            "Fout Id", "", "salsa-la", "expert", "", [], false, 0.035,
            RolePart.Of([new CountStep(1, new FootAction(FootActionKind.Step, new Vec2(0, 0.2))), new CountStep(1), new CountStep(9, FootAction.Replace)]),
            RolePart.SameAs("bestaat-niet"));

        IReadOnlyList<string> errors = FigureValidator.Validate(figure, Content.Catalog);
        string all = string.Join("\n", errors);
        StringAssert.Contains(all, "alleen kleine letters");
        StringAssert.Contains(all, "naam");
        StringAssert.Contains(all, "samenvatting");
        StringAssert.Contains(all, "uitleg");
        StringAssert.Contains(all, "level 'expert'");
        StringAssert.Contains(all, "twee keer");
        StringAssert.Contains(all, "er gebeurt niets");
        StringAssert.Contains(all, "1 tot en met 8");
        StringAssert.Contains(all, "bestaat-niet");
    }

    [TestMethod]
    public void Text_that_looks_like_yaml_is_quoted()
    {
        foreach (string text in new[] { "links: voor", "true", "12", "- streepje", "# kop", "\"quote\"", "a #b", "eindigt op:" })
        {
            string yaml = $"id: t\nname: {FigureYamlWriter.Scalar(text)}\ndance: salsa-la\nlead: basisstap\n";
            Assert.AreEqual(text, ContentYaml.ParseFigure(yaml).Name, yaml);
        }
    }

    private static void AssertSame(Figure expected, Figure actual)
    {
        IReadOnlyList<TranscriptParagraph> none = [];
        Assert.AreEqual(expected with { Transcript = none, Lead = RolePart.Opposite, Follow = RolePart.Opposite },
            actual with { Transcript = none, Lead = RolePart.Opposite, Follow = RolePart.Opposite });
        CollectionAssert.AreEqual(expected.Transcript.ToList(), actual.Transcript.ToList());
        foreach ((RolePart e, RolePart a) in new[] { (expected.Lead, actual.Lead), (expected.Follow, actual.Follow) })
        {
            Assert.AreEqual(e.Kind, a.Kind);
            Assert.AreEqual(e.Reference, a.Reference);
            CollectionAssert.AreEqual(e.Steps.ToList(), a.Steps.ToList());
        }
    }
}
