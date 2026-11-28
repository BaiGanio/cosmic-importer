namespace BGAPI.Cosmic.Importer.Tests;

/// <summary>The official set: final images = code kept - drop + keep (D57), frozen at the approve.</summary>
public class ManifestTests
{
    private static ImageCandidate C(string id, string? url = "https://u/") =>
        new("messier-31", "esahubble", id, "t " + id, "Observation", true, "credit " + id, "credit", "CC-BY-4.0",
            "https://esahubble.org/images/" + id + "/", [], url is null ? null : url + id, "https://t/" + id);

    private static DroppedImage D(string id) =>
        new("messier-31", "esahubble", id, "t", "Collage", "rule", "not a real picture", "c", "https://p", [], "https://u", "https://t");

    private static BuildCandidates.ObjectCandidates O(IReadOnlyList<ImageCandidate> kept, IReadOnlyList<DroppedImage>? dropped = null) =>
        new("messier-31", "Andromeda Galaxy", kept, dropped ?? []);

    private static ReviewServer.Pick P(string id) => new("esahubble", id);

    [Fact]
    public void With_no_choices_every_kept_image_is_in_the_kept_order_written_in_full()
    {
        var f = Manifest.FinalSet(O([C("a"), C("b")]), null);
        Assert.Equal(["a", "b"], f.Images.Select(i => i.SourceId));
        Assert.Equal(new ManifestImage("esahubble", "a", "t a", "https://u/a", "https://t/a", "credit a", "CC-BY-4.0", "https://esahubble.org/images/a/", null), f.Images[0]);
        Assert.Empty(f.NotSent);
    }

    [Fact]
    public void A_drop_takes_the_image_out() =>
        Assert.Equal(["a"], Manifest.FinalSet(O([C("a"), C("b")]), new([P("b")], [])).Images.Select(i => i.SourceId));

    [Fact]
    public void A_brought_back_image_is_listed_not_sent_because_it_has_no_license()
    {
        var f = Manifest.FinalSet(O([C("a")], [D("x")]), new([], [P("x")]));
        Assert.Single(f.Images);
        Assert.Contains(f.NotSent, s => s.Contains("esahubble x"));
    }

    [Fact]
    public void An_image_without_a_web_size_is_listed_not_sent()
    {
        var f = Manifest.FinalSet(O([C("a"), C("b", url: null)]), null);
        Assert.Equal(["a"], f.Images.Select(i => i.SourceId));
        Assert.Contains(f.NotSent, s => s.Contains("esahubble b"));
    }

    [Fact]
    public void Same_means_the_same_images_in_the_same_order()
    {
        var ab = Manifest.FinalSet(O([C("a"), C("b")]), null).Images;
        var ba = Manifest.FinalSet(O([C("b"), C("a")]), null).Images;
        Assert.True(Manifest.Same(ab, ab));
        Assert.False(Manifest.Same(ab, ba));
    }

    [Fact]
    public void Every_approved_image_keeps_its_page_text()
    {
        var f = Manifest.FinalSet(O([C("a") with { Description = "Page text of a." }, C("b")]), null);
        Assert.Equal(["Page text of a.", null], f.Images.Select(i => i.Description));
    }

    [Fact]
    public void A_new_wikidata_description_means_the_approved_object_is_not_the_same()
    {
        var final = Manifest.FinalSet(O([C("a")]), null);
        var approved = new ManifestObject("on", final.Images) { Description = "w" };
        Assert.True(Manifest.Same(approved, final, "w"));
        Assert.False(Manifest.Same(approved, final, "new"));
    }

    [Fact]
    public void Approve_replaces_only_that_object_and_unapprove_takes_it_out()
    {
        var one = new ManifestObject("2026-11-28T10:00:00Z", []);
        var two = new ManifestObject("2026-11-28T11:00:00Z", []);
        var start = new Dictionary<string, ManifestObject> { ["messier-31"] = one, ["messier-40"] = one };
        var next = Manifest.Set(start, "messier-31", two);
        Assert.Equal((two, one), (next["messier-31"], next["messier-40"]));
        Assert.False(Manifest.Set(next, "messier-31", null).ContainsKey("messier-31"));
        Assert.Equal(2, start.Count);
    }
}
