namespace BGAPI.Cosmic.Importer.Rules;

/// <summary>
/// One image a human marked as "other object": a real photo whose page shows another object.
/// Written in full (table marked, data/cosmic.db), so a new run cannot change it. It does not change the final set of the object.
/// </summary>
public sealed record MarkedImage(string Slug, string Source, string SourceId, string Title, string? Type,
    IReadOnlyList<string> NamesOnPage, string? Credit, string? SourcePage, string? Url, string? ThumbUrl, string MarkedOn)
{
    /// <summary>The text of the image page (NASA: AVAIL:Description).</summary>
    public string? Description { get; init; }
}
