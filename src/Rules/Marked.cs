namespace BGAPI.Cosmic.Importer.Rules;

/// <summary>
/// One image a human marked as "other object": a real photo whose page shows another object.
/// Written in full, so a new run cannot change it. It does not change the final set of the object.
/// </summary>
public sealed record MarkedImage(string Slug, string Source, string SourceId, string Title, string? Type,
    IReadOnlyList<string> NamesOnPage, string? Credit, string? SourcePage, string? Url, string? ThumbUrl, string MarkedOn)
{
    /// <summary>The text of the image page (NASA: AVAIL:Description).</summary>
    public string? Description { get; init; }
}

/// <summary>docs/marked.json: the images marked "other object", to look at later.</summary>
public sealed record MarkedFile(string SavedOn, IReadOnlyList<MarkedImage> Images);

public static class Marked
{
    /// <summary>Mark (add, or replace the same image of the same object) or unmark (take it out). The order stays: oldest first.</summary>
    public static List<MarkedImage> Set(IReadOnlyList<MarkedImage> images, string slug, string source, string sourceId, MarkedImage? entry)
    {
        bool Same(MarkedImage m) => m.Slug == slug && m.Source == source && m.SourceId == sourceId;
        var next = images.ToList();
        var at = next.FindIndex(Same);
        if (entry is null) { if (at >= 0) next.RemoveAt(at); }
        else if (at >= 0) next[at] = entry;
        else next.Add(entry);
        return next;
    }
}
