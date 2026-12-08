using BGAPI.Cosmic.Importer.Sources;

namespace BGAPI.Cosmic.Importer.Rules;

/// <summary>
/// One image of another object (or one we do not know what to do with yet), found while checking Slug. Kept in full
/// (table marked, data/cosmic.db), so a new run cannot change it. It does not change the final set of the object.
/// Tags: why it is here, tag -> reason. "you": you marked it on a review page. "constellation": set by the review (ConstellationRule).
/// </summary>
public sealed record MarkedImage(string Slug, string Source, string SourceId, string Title, string? Type,
    IReadOnlyList<string> NamesOnPage, string? Credit, string? SourcePage, string? Url, string? ThumbUrl, string MarkedOn)
{
    /// <summary>The text of the image page (NASA: AVAIL:Description).</summary>
    public string? Description { get; init; }
    public string? Released { get; init; }
    public AboutObject? About { get; init; }
    /// <summary>Tag -> reason. A mark saved before tags existed was made by you.</summary>
    public IReadOnlyDictionary<string, string> Tags { get; init; } = new Dictionary<string, string> { [Marked.You] = Marked.YouReason };
}

public static class Marked
{
    /// <summary>You marked it on a review page.</summary>
    public const string You = "you";
    public const string YouReason = "marked by you";
    /// <summary>The model kept it, but its page puts it in another constellation: dropped (ConstellationRule).</summary>
    public const string Constellation = "constellation";
}
