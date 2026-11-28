namespace BGAPI.Cosmic.Importer.Tests;

/// <summary>X01 stage 5: the import body = facts + the approved images of out/manifest.json, all of them (D60).</summary>
public class ImportPayloadTests
{
    private static CosmicObject Fact(string slug) => new()
    {
        Slug = slug, Name = "Andromeda Galaxy", Category = "galaxy", Magnitude = 3.44,
        Sources = [new("OpenNGC", "NGC0224", "CC-BY-SA-4.0", "https://github.com/mattiaverga/OpenNGC")],
    };

    private static ManifestImage I(string id) =>
        new("esahubble", id, "t", "https://u/" + id, "https://t/" + id, "credit " + id, "CC-BY-4.0", "https://esahubble.org/images/" + id + "/");

    private static ManifestFile M(params (string Slug, ManifestImage[] Images)[] objects) =>
        new("2026-11-28T10:00:00Z", objects.ToDictionary(o => o.Slug, o => new ManifestObject("2026-11-28T10:00:00Z", o.Images)));

    [Fact]
    public void Every_approved_image_goes_in_in_the_approved_order_with_the_facts()
    {
        var r = ImportPayload.Build([Fact("messier-31")], M(("messier-31", [I("a"), I("b"), I("c")])));
        var o = Assert.Single(r.Objects);
        Assert.Equal(["a", "b", "c"], o.Images.Select(i => i.Credit.Split(' ')[1]));
        Assert.Equal(("Andromeda Galaxy", "galaxy", 3.44), (o.Name, o.Category, o.Magnitude));
        Assert.Equal(new ImportImage("https://u/a", "https://t/a", "credit a", "CC-BY-4.0", "https://esahubble.org/images/a/"), o.Images[0]);
        Assert.Empty(r.Skipped);
    }

    [Fact]
    public void The_approved_description_goes_in_and_adds_no_source()
    {
        var m = new ManifestFile("on", new() { ["messier-31"] = new ManifestObject("on", [I("a")]) { Description = "barred spiral galaxy" } });
        var o = Assert.Single(ImportPayload.Build([Fact("messier-31")], m).Objects);
        Assert.Equal(("barred spiral galaxy", 1), (o.Description, o.Sources!.Count));
    }

    [Fact]
    public void Each_image_takes_the_text_of_its_page()
    {
        var r = ImportPayload.Build([Fact("messier-31")], M(("messier-31", [I("a") with { Description = " Page text of a. " }, I("b") with { Description = " " }])));
        Assert.Equal(["Page text of a.", null], Assert.Single(r.Objects).Images.Select(i => i.Description));
    }

    [Fact]
    public void A_page_text_with_html_becomes_plain_text() =>
        Assert.Equal("Read the NASA policy.\nFollow us on Twitter & more, 5 < 10",
            ImportPayload.ImageDescription("""Read the &lt;b&gt;NASA&lt;/b&gt; <b><a href="http://www.nasa.gov/x.html" rel="nofollow">policy.</a></b><br/>Follow us on <a href="http://t.co">Twitter</a> &amp; more, 5 &lt; 10"""));

    [Fact]
    public void A_page_text_longer_than_4000_is_cut()
    {
        var d = ImportPayload.ImageDescription(new string('x', 5000))!;
        Assert.Equal((4000, '…'), (d.Length, d[^1]));
        Assert.Equal(new string('y', 4000), ImportPayload.ImageDescription(new string('y', 4000)));
    }

    [Fact]
    public void An_object_that_is_not_approved_is_not_sent() =>
        Assert.Equal(["messier-31"], ImportPayload.Build([Fact("messier-31"), Fact("messier-42")], M(("messier-31", [I("a")]))).Objects.Select(o => o.Slug));

    [Fact]
    public void An_approved_object_with_no_image_is_not_sent()
    {
        var r = ImportPayload.Build([Fact("messier-31")], M(("messier-31", [])));
        Assert.Empty(r.Objects);
        Assert.Equal(["messier-31: no image"], r.Skipped);
    }

    [Fact]
    public void An_object_not_in_the_facts_is_listed() =>
        Assert.Equal(["messier-99: not in messier.json"], ImportPayload.Build([Fact("messier-31")], M(("messier-99", [I("a")]))).Skipped);

    [Fact]
    public void Batches_hold_at_most_1000()
    {
        var many = Enumerable.Range(0, 2001).Select(i => new ImportObject { Slug = "s" + i, Images = [] }).ToList();
        Assert.Equal([1000, 1000, 1], ImportPayload.Batches(many).Select(b => b.Count));
    }
}
