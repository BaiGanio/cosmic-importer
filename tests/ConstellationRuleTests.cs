using BGAPI.Cosmic.Importer.Sources;

namespace BGAPI.Cosmic.Importer.Tests;

/// <summary>The constellation rule runs after the model: only images the model kept, and you did not decide on.</summary>
public class ConstellationRuleTests
{
    private static ImageCandidate C(string id, string? other) =>
        new("messier-31", "esahubble", id, "t", "Observation", true, "credit", "credit", "CC-BY-4.0", "https://p/" + id,
            [new ImageSize("screen", "https://u/" + id)], "https://u/" + id, "https://t/" + id) { OtherConstellation = other };

    private static readonly BuildCandidates.ObjectCandidates O = new("messier-31", "Andromeda Galaxy",
        [C("m33", "the page says Triangulum, the object is in Andromeda"), C("m31", null), C("new", "the page says Pavo, the object is in Andromeda")], []);

    private static ModelState Model(ImageCandidate c) => c.SourceId == "new" ? ModelState.NotChecked : ModelState.Keep;

    [Fact]
    public void A_model_kept_image_in_another_constellation_is_dropped_with_the_reason()
    {
        var d = ConstellationRule.Drops(O, null, Model);
        Assert.Equal("constellation and object do not match: the page says Triangulum, the object is in Andromeda", Assert.Single(d).Value);
    }

    [Fact]
    public void Not_checked_by_the_model_or_dropped_by_the_model_is_left_alone()
    {
        Assert.Empty(ConstellationRule.Drops(O, null, _ => ModelState.NotChecked));
        Assert.Empty(ConstellationRule.Drops(O, null, _ => ModelState.Drop));
    }

    [Fact]
    public void Your_drop_or_keep_wins()
    {
        Assert.Empty(ConstellationRule.Drops(O, new([new("esahubble", "m33")], []), Model));
        Assert.Empty(ConstellationRule.Drops(O, new([], [new("esahubble", "m33")]), Model));
    }

    [Fact]
    public void The_final_set_leaves_out_the_rule_drops()
    {
        var f = Manifest.FinalSet(O, null, ConstellationRule.Drops(O, null, Model));
        Assert.Equal(["m31", "new"], f.Images.Select(i => i.SourceId));
    }
}
