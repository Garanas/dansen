using DanceVisualiser.Choreography.Engine;
using DanceVisualiser.Choreography.Model;

namespace DanceVisualiser.Choreography.Tests;

[TestClass]
public class EngineTests
{
    private const double Step = 0.05;

    public static IEnumerable<object[]> Choices()
    {
        foreach (Figure figure in Content.Catalog.Figures.OrderBy(f => f.Key))
        {
            yield return [figure.Key, new[] { new RoutineItem(figure.Key, 1) }];
        }

        foreach (Routine routine in Content.Catalog.Routines)
        {
            yield return [routine.Id, routine.Items.Select(i => i with { Figure = $"{routine.Dance}/{i.Figure}" }).ToArray()];
        }
    }

    [TestMethod]
    [DynamicData(nameof(Choices), DynamicDataSourceType.Method)]
    public void Poses_are_finite_and_feet_never_overlap(string name, RoutineItem[] items)
    {
        foreach (double variation in new[] { 0, 0.35, 1 })
        {
            foreach (int seed in new[] { 1, 7, 42 })
            {
                Timeline timeline = TimelineBuilder.Build(Content.Catalog, items, 24, seed, variation);
                for (double t = 0.001; t < timeline.End; t += Step)
                {
                    foreach (Role role in new[] { Role.Lead, Role.Follow })
                    {
                        DancerPose p = Sampler.Pose(timeline, role, t);
                        double[] values = [p.Left.X, p.Left.Y, p.Left.A, p.Right.X, p.Right.Y, p.Right.A, p.Weight, p.Hx, p.Hy];
                        Assert.IsTrue(values.All(double.IsFinite), $"{name}: NaN for {role} at t={t:0.00}");

                        double feet = Geometry.Length(p.Left.X - p.Right.X, p.Left.Y - p.Right.Y);
                        Assert.IsTrue(feet > 0.07, $"{name} (variation {variation}, seed {seed}): {role}'s feet {feet:0.000} m apart at t={t:0.00}");
                    }
                }
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Choices), DynamicDataSourceType.Method)]
    public void A_half_foot_never_carries_weight(string name, RoutineItem[] items)
    {
        Timeline timeline = TimelineBuilder.Build(Content.Catalog, items, 24, variation: 0.35);
        foreach (Role role in new[] { Role.Lead, Role.Follow })
        {
            // Between counts every move has landed: a foot on the ball then has none of the weight.
            for (int count = 1; count < timeline.End; count++)
            {
                double t = count + 0.1;
                DancerPose p = Sampler.Pose(timeline, role, t);
                if (p.Left.Half)
                {
                    Assert.IsTrue(p.Weight < 0.01, $"{name}: {role} has weight {p.Weight:0.00} on a half left foot at t={t}");
                }

                if (p.Right.Half)
                {
                    Assert.IsTrue(p.Weight > 0.99, $"{name}: {role} has weight {1 - p.Weight:0.00} on a half right foot at t={t}");
                }
            }
        }
    }

    [TestMethod]
    public void Two_cross_body_leads_bring_the_couple_back_without_drift()
    {
        Timeline timeline = TimelineBuilder.Build(Content.Catalog, [new RoutineItem("salsa-la/cross-body-lead", 2)], 16, variation: 1);
        Assert.AreEqual(16, timeline.End);

        // Variation moves every landing, but the next figure starts from the written positions.
        TimelineBuilder exact = new(Content.Catalog, [new RoutineItem("salsa-la/cross-body-lead", 2)], variation: 0);
        exact.EnsureUntil(16);
        DancerPose lead = Sampler.Pose(exact.Timeline, Role.Lead, 16.5);
        Assert.AreEqual(0, (lead.Left.X + lead.Right.X) / 2, 1e-9);
        Assert.AreEqual(0, (lead.Left.Y + lead.Right.Y) / 2, 1e-9);
        Assert.AreEqual(-360, lead.H, 1e-9);

        // After 50 passes the varied couple is still where the exact one is, within a step.
        TimelineBuilder varied = new(Content.Catalog, [new RoutineItem("salsa-la/cross-body-lead", 2)], variation: 1);
        varied.EnsureUntil(800);
        DancerPose late = Sampler.Pose(varied.Timeline, Role.Lead, 800.5);
        Assert.IsTrue(Geometry.Length(late.Hx, late.Hy) < 0.3, $"drifted to ({late.Hx:0.00}, {late.Hy:0.00})");
    }

    [TestMethod]
    public void The_same_seed_gives_the_same_dance()
    {
        RoutineItem[] items = [new("salsa-la/basisstap", 2)];
        Timeline a = TimelineBuilder.Build(Content.Catalog, items, 16, seed: 3, variation: 0.5);
        Timeline b = TimelineBuilder.Build(Content.Catalog, items, 16, seed: 3, variation: 0.5);
        Timeline c = TimelineBuilder.Build(Content.Catalog, items, 16, seed: 4, variation: 0.5);
        CollectionAssert.AreEqual(a.Lead.Left.Moves, b.Lead.Left.Moves);
        CollectionAssert.AreNotEqual(a.Lead.Left.Moves, c.Lead.Left.Moves);
    }

    [TestMethod]
    public void The_balance_point_is_held_behind_the_heels_in_the_lean()
    {
        Timeline timeline = TimelineBuilder.Build(Content.Catalog, [new RoutineItem("bachata/contrabalans", 1)], 8, variation: 0);
        DancerPose p = Sampler.Pose(timeline, Role.Lead, 3);
        double heels = Math.Min(p.Left.Y, p.Right.Y) - 0.13;
        Assert.IsTrue(p.Hy < heels, $"balance at y={p.Hy:0.00}, heels at {heels:0.00}");

        DancerPose back = Sampler.Pose(timeline, Role.Lead, 6);
        double between = (back.Left.Y + back.Right.Y) / 2;
        Assert.AreEqual(between, back.Hy, 0.05);
    }

    [TestMethod]
    public void Counts_are_described_in_plain_dutch()
    {
        Timeline timeline = TimelineBuilder.Build(Content.Catalog, [new RoutineItem("salsa-la/basisstap", 1)], 8, variation: 0);
        Assert.AreEqual("links voor, rechts op de bal (halve voet)", timeline.Notes[1].Lead);
        Assert.AreEqual("rechts achter, links op de bal (halve voet)", timeline.Notes[1].Follow);
        Assert.AreEqual("gewicht terug op rechts", timeline.Notes[2].Lead);
        Assert.AreEqual("links sluit", timeline.Notes[3].Lead);
        Assert.IsFalse(timeline.Notes.ContainsKey(4));
    }

    [TestMethod]
    public void A_timeline_holds_one_dance()
    {
        Assert.ThrowsException<ArgumentException>(() =>
            TimelineBuilder.Build(Content.Catalog, [new RoutineItem("salsa-la/basisstap", 1), new RoutineItem("bachata/box", 1)], 8));
    }
}
