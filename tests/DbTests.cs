using BGAPI.Cosmic.Importer.Store;

namespace BGAPI.Cosmic.Importer.Tests;

/// <summary>data/cosmic.db: the human decisions, and the backup docs/decisions.jsonl. In memory here.</summary>
public class DbTests
{
    private static Db New() => new("Data Source=:memory:");

    private static MarkedImage M(string slug, string id, string on = "2026-11-28T10:00:00Z") =>
        new(slug, "noirlab", id, "t", "Observation", ["NGC 6027"], "c", "https://p", "https://u", "https://t", on) { Description = "Page text." };

    private static ManifestImage I(string id) =>
        new("esahubble", id, "t", "https://u/" + id, "https://t/" + id, "credit", "CC-BY-4.0", "https://p/" + id, "text " + id);

    private static ReviewServer.Choices C(string[] drop, string[] keep) =>
        new(drop.Select(d => new ReviewServer.Pick("eso", d)).ToList(), keep.Select(k => new ReviewServer.Pick("eso", k)).ToList());

    [Fact]
    public void Picks_of_one_object_change_only_that_object()
    {
        using var db = New();
        db.ReplacePicks(new Dictionary<string, ReviewServer.Choices> { ["messier-31"] = C(["a"], ["b"]), ["messier-40"] = C(["c"], []) });
        db.SetPicks("messier-31", C(["d"], []));
        var p = db.Picks();
        Assert.Equal(["d"], p["messier-31"].Drop.Select(x => x.Id));
        Assert.Empty(p["messier-31"].Keep);
        Assert.Equal(["c"], p["messier-40"].Drop.Select(x => x.Id));
        db.SetPicks("messier-31", null);
        Assert.Equal(["messier-40"], db.Picks().Keys);
    }

    [Fact]
    public void Replace_picks_takes_out_the_objects_that_are_not_sent()
    {
        using var db = New();
        db.ReplacePicks(new Dictionary<string, ReviewServer.Choices> { ["messier-31"] = C(["a"], []) });
        db.ReplacePicks(new Dictionary<string, ReviewServer.Choices> { ["messier-40"] = C(["a"], []) });
        Assert.Equal(["messier-40"], db.Picks().Keys);
    }

    [Fact]
    public void Mark_adds_at_the_end_and_mark_again_keeps_the_place()
    {
        using var db = New();
        db.SetMarked("messier-40", "noirlab", "a", M("messier-40", "a"));
        db.SetMarked("messier-40", "noirlab", "b", M("messier-40", "b"));
        db.SetMarked("messier-40", "noirlab", "a", M("messier-40", "a", "later"));
        Assert.Equal([("a", "later"), ("b", "2026-11-28T10:00:00Z")], db.Marked().Select(m => (m.SourceId, m.MarkedOn)));
    }

    [Fact]
    public void The_same_image_for_another_object_is_another_mark_and_unmark_takes_out_only_one()
    {
        using var db = New();
        db.SetMarked("messier-40", "noirlab", "a", M("messier-40", "a"));
        db.SetMarked("messier-31", "noirlab", "a", M("messier-31", "a"));
        db.SetMarked("messier-40", "noirlab", "a", null);
        Assert.Equal(["messier-31"], db.Marked().Select(m => m.Slug));
    }

    [Fact]
    public void Approve_again_replaces_only_that_object_and_unapprove_takes_it_out()
    {
        using var db = New();
        db.SetApproval("messier-31", new ManifestObject("on1", [I("a"), I("b")]) { Description = "galaxy" });
        db.SetApproval("messier-40", new ManifestObject("on1", [I("c")]));
        db.SetApproval("messier-31", new ManifestObject("on2", [I("b")]));
        var a = db.Approvals();
        Assert.Equal(("on2", null), (a["messier-31"].ApprovedOn, a["messier-31"].Description));
        Assert.Equal(["b"], a["messier-31"].Images.Select(i => i.SourceId));
        Assert.Equal("text c", Assert.Single(a["messier-40"].Images).Description);
        db.SetApproval("messier-31", null);
        Assert.Equal(["messier-40"], db.Approvals().Keys);
    }

    [Fact]
    public void An_export_loaded_into_a_new_database_gives_the_same_export()
    {
        using var db = New();
        db.ReplacePicks(new Dictionary<string, ReviewServer.Choices> { ["messier-31"] = C(["a"], ["b"]) });
        db.SetMarked("messier-40", "noirlab", "z", M("messier-40", "z"));
        db.SetMarked("messier-40", "noirlab", "y", M("messier-40", "y"));
        db.SetApproval("messier-31", new ManifestObject("on", [I("b"), I("a")]) { Description = "galaxy" });
        var lines = db.ExportLines().ToList();
        using var copy = New();
        copy.Load(lines);
        Assert.Equal(lines, copy.ExportLines());
        Assert.Equal(["b", "a"], copy.Approvals()["messier-31"].Images.Select(i => i.SourceId));
    }

    [Fact]
    public void Load_refuses_a_database_that_holds_decisions()
    {
        using var db = New();
        db.SetPicks("messier-31", C(["a"], []));
        Assert.Throws<InvalidOperationException>(() => db.Load(["""{"kind":"version","version":1}"""]));
    }
}
