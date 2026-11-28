namespace BGAPI.Cosmic.Importer.Tests;

/// <summary>Images marked "other object", kept in full to look at later.</summary>
public class MarkedTests
{
    private static MarkedImage M(string slug, string id, string on = "2026-11-28T10:00:00Z") =>
        new(slug, "noirlab", id, "t", "Observation", ["NGC 6027"], "c", "https://p", "https://u", "https://t", on);

    [Fact]
    public void Mark_adds_at_the_end()
    {
        var next = Marked.Set([M("messier-40", "a")], "messier-40", "noirlab", "b", M("messier-40", "b"));
        Assert.Equal(["a", "b"], next.Select(m => m.SourceId));
    }

    [Fact]
    public void Mark_again_replaces_and_does_not_add_twice()
    {
        var next = Marked.Set([M("messier-40", "a")], "messier-40", "noirlab", "a", M("messier-40", "a", "later"));
        Assert.Equal("later", Assert.Single(next).MarkedOn);
    }

    [Fact]
    public void The_same_image_for_another_object_is_another_mark()
    {
        var next = Marked.Set([M("messier-40", "a")], "messier-31", "noirlab", "a", M("messier-31", "a"));
        Assert.Equal(2, next.Count);
    }

    [Fact]
    public void Unmark_takes_out_only_that_one()
    {
        var next = Marked.Set([M("messier-40", "a"), M("messier-40", "b")], "messier-40", "noirlab", "a", null);
        Assert.Equal(["b"], next.Select(m => m.SourceId));
    }
}
