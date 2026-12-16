using Cv.Server.Content;

namespace Cv.Server.Tests;

[TestClass]
public sealed class ResumeTests
{
    private const string Profile = "profile: { name: A, headline: B, intro: C, description: D, email: e@f.nl }\n";

    [TestMethod]
    public void Newest_first_and_what_still_runs_on_top()
    {
        Resume resume = Load("""
            work:
              - { title: Oud, from: 2010-01, to: 2012-05 }
              - { title: Nu, from: 2020-03 }
              - { title: Midden, from: 2012-06, to: 2020-02 }
            """);
        CollectionAssert.AreEqual(new[] { "Nu", "Midden", "Oud" }, resume.Work.Select(item => item.Title).ToArray());
        Assert.AreEqual("mrt 2020 – heden", resume.Work[0].When);
        Assert.AreEqual("jun 2012 – feb 2020", resume.Work[1].When);
    }

    [TestMethod]
    public void Jobs_at_the_same_time_get_a_side_track_that_joins_where_they_began()
    {
        Resume resume = Load("""
            work:
              - { title: Baan, from: 2025-06, earlier: [{ from: 2022-12, to: 2024-12 }] }
              - { title: Eigen zaak, from: 2021-05 }
              - { title: Vrijwilliger, from: 2021-02, to: 2024-10 }
              - { title: Kort, from: 2022-05, to: 2022-12 }
              - { title: Studie, from: 2018-09, to: 2022-02 }
              - { title: Bijbaan, from: 2016-02, to: 2020-10 }
            """);
        Sidings sidings = Sidings.Of(resume.Work);

        CollectionAssert.AreEqual(new[] { 0, 1, 2, 0, 0, 1 }, Enumerable.Range(0, 6).Select(sidings.LaneOf).ToArray());
        Assert.AreEqual(3, sidings.Lanes);
        // Still running: from the top of the line down to the last job that ended after it began.
        Assert.AreEqual(new Siding(1, 1, 0, 4, true), sidings.All[0]);
        // Ended: from its own row, at a buffer stop.
        Assert.AreEqual(new Siding(2, 2, 2, 4, false), sidings.All[1]);
        Assert.AreEqual(new Siding(1, 5, 5, 5, false), sidings.All[2]);
        Assert.AreEqual(1, Sidings.Of(Load("work: [{ title: Een, from: 2020-01, to: 2021-01 }, { title: Twee, from: 2018-01, to: 2019-12 }]").Work).Lanes);
    }

    [TestMethod]
    public void An_earlier_period_in_the_same_job_shows_behind_the_current_one()
    {
        Resume resume = Load("work: [{ title: Terug, from: 2025-06, earlier: [{ from: 2022-12, to: 2024-12 }] }]");
        Assert.AreEqual("jun 2025 – heden, dec 2022 – dec 2024", resume.Work[0].When);
        string message = Assert.ThrowsExactly<InvalidDataException>(() => Load("work: [{ title: Open, from: 2025-06, earlier: [{ from: 2022-12 }] }]")).Message;
        Assert.Contains("(Open): een periode in earlier", message);
    }

    [TestMethod]
    public void Drafts_show_only_when_asked()
    {
        const string yaml = "work: [{ title: Verzonnen, draft: true }, { title: Echt }]";
        Assert.HasCount(1, Load(yaml).Work);
        Assert.HasCount(2, Load(yaml, showDrafts: true).Work);
    }

    [TestMethod]
    public void Lists_every_problem_at_once()
    {
        string message = Assert.ThrowsExactly<InvalidDataException>(() => Load("""
            work:
              - { organisation: Zonder titel }
              - { title: Datum, from: 2024-13 }
              - { title: Omgekeerd, from: 2024-05, to: 2024-01 }
            projects:
              - { title: Link, link: "http://example.com" }
            """)).Message;
        foreach (string part in new[] { "work, item 1: title", "2024-13", "(Omgekeerd)", "projects, item 1 (Link): link" })
        {
            Assert.Contains(part, message);
        }
    }

    [TestMethod]
    public void A_typing_mistake_in_a_key_is_not_ignored()
    {
        string message = Assert.ThrowsExactly<InvalidDataException>(() => Load("work:\n  - titel: Fout")).Message;
        Assert.Contains("regel 3", message);
        Assert.Contains("titel", message);
    }

    private static Resume Load(string yaml, bool showDrafts = false) => Resume.Load(Profile + yaml, showDrafts);
}
