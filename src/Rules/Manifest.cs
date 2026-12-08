using BGAPI.Cosmic.Importer.Sources;

namespace BGAPI.Cosmic.Importer.Rules;

/// <summary>
/// One approved image, written in full, so a new run cannot change it. Description: the text of its page.
/// Released: the release date of its page. About: "About the Object" of its page.
/// </summary>
public sealed record ManifestImage(string Source, string SourceId, string Title, string Url, string ThumbUrl,
    string Credit, string License, string SourcePage, string? Description = null, string? Released = null, AboutObject? About = null);

/// <summary>One approved object: its final images and its description (Wikidata) at the moment of the approve.</summary>
public sealed record ManifestObject(string ApprovedOn, IReadOnlyList<ManifestImage> Images)
{
    public string? Description { get; init; }
}

/// <summary>The official set (APPROACH.md stage 4), as send reads it from data/cosmic.db (Db.Approvals). Only "Approve" on a review page writes it.</summary>
public sealed record ManifestFile(string SavedOn, Dictionary<string, ManifestObject> Objects);

/// <summary>
/// The final images of one object = the images the code kept - your drops (and agreed model drops) + brought back
/// (D57), in the kept order. A brought-back image carries no license, so it cannot be sent yet: it is listed in NotSent.
/// An image without a web size or a thumbnail cannot be sent either.
/// </summary>
public static class Manifest
{
    public sealed record Final(IReadOnlyList<ManifestImage> Images, IReadOnlyList<string> NotSent);

    /// <summary>ruleDrops: kept images a rule after the model dropped (ConstellationRule).</summary>
    public static Final FinalSet(BuildCandidates.ObjectCandidates o, ReviewServer.Choices? choice,
        IReadOnlyDictionary<(string Source, string Id), string>? ruleDrops = null)
    {
        var drop = (choice?.Drop ?? []).Select(p => (p.Source, p.Id)).ToHashSet();
        var keep = (choice?.Keep ?? []).Select(p => (p.Source, p.Id)).ToHashSet();
        var images = new List<ManifestImage>();
        var notSent = new List<string>();
        foreach (var c in o.Candidates.Where(c => !drop.Contains((c.Source, c.SourceId))
                     && (ruleDrops is null || !ruleDrops.ContainsKey((c.Source, c.SourceId)))))
        {
            if (c.Url is null || c.ThumbUrl is null) { notSent.Add($"{c.Source} {c.SourceId}: no web size or no thumbnail"); continue; }
            images.Add(new ManifestImage(c.Source, c.SourceId, c.Title, c.Url, c.ThumbUrl, c.Credit, c.License, c.SourcePage, c.Description, c.Released, c.About));
        }
        foreach (var d in o.Dropped.Where(d => keep.Contains((d.Source, d.SourceId))))
            notSent.Add($"{d.Source} {d.SourceId}: brought back, but a dropped image has no license");
        return new Final(images, notSent);
    }

    /// <summary>The same images in the same order.</summary>
    public static bool Same(IReadOnlyList<ManifestImage> a, IReadOnlyList<ManifestImage> b) =>
        a.Select(i => (i.Source, i.SourceId)).SequenceEqual(b.Select(i => (i.Source, i.SourceId)));

    /// <summary>The approved object still matches the final set and the description of now.</summary>
    public static bool Same(ManifestObject approved, Final final, string? description) =>
        Same(approved.Images, final.Images) && approved.Description == description;
}
