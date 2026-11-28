using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BGAPI.Cosmic.Importer.Rules;

/// <summary>One image in the brief's shape. Description: the text of its image page (optional, max 4000 characters).</summary>
public sealed record ImportImage(string Url, string ThumbUrl, string Credit, string License, string SourcePage, string? Description = null);

/// <summary>One object in the brief's shape, with its images: what POST /api/cosmic/import takes (X01 stage 5).</summary>
public sealed record ImportObject
{
    public required string Slug { get; init; }
    public string? Name { get; init; }
    public IReadOnlyList<string>? Aliases { get; init; }
    public string? Category { get; init; }
    public string? Subcategory { get; init; }
    public string? Constellation { get; init; }
    public string? Ra { get; init; }
    public string? Dec { get; init; }
    public double? DistanceLy { get; init; }
    public double? Magnitude { get; init; }
    public string? Discovered { get; init; }
    public string? Description { get; init; }
    public IReadOnlyList<Fact>? Facts { get; init; }
    public required IReadOnlyList<ImportImage> Images { get; init; }
    public IReadOnlyList<Source>? Sources { get; init; }
}

/// <summary>
/// X01 stage 5: joins the facts (out/messier.json) with the approved images (out/manifest.json). Only approved
/// objects go in, with every approved image (D60), in the approved order, and the approved description (Wikidata).
/// Each image takes the text of its page (BaiGanio/baiganio-platform#6), cut to MaxImageDescription. An object with no image is not sent
/// (the brief rejects it) and is listed in Skipped.
/// </summary>
public static class ImportPayload
{
    public const int MaxBatch = 1000;

    /// <summary>The brief: image description, max 4000 characters.</summary>
    public const int MaxImageDescription = 4000;

    public sealed record Result(IReadOnlyList<ImportObject> Objects, IReadOnlyList<string> Skipped);

    public static Result Build(IReadOnlyList<CosmicObject> facts, ManifestFile manifest)
    {
        var bySlug = facts.ToDictionary(f => f.Slug, StringComparer.Ordinal);
        var objects = new List<ImportObject>();
        var skipped = new List<string>();
        foreach (var (slug, approved) in manifest.Objects.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            if (!bySlug.TryGetValue(slug, out var f)) { skipped.Add($"{slug}: not in messier.json"); continue; }
            if (approved.Images.Count == 0) { skipped.Add($"{slug}: no image"); continue; }
            objects.Add(new ImportObject
            {
                Slug = f.Slug, Name = f.Name, Aliases = f.Aliases, Category = f.Category, Subcategory = f.Subcategory,
                Constellation = f.Constellation, Ra = f.Ra, Dec = f.Dec, DistanceLy = f.DistanceLy,
                Magnitude = f.Magnitude, Discovered = f.Discovered, Facts = f.Facts,
                Description = approved.Description, Sources = f.Sources,
                Images = approved.Images.Select(i => new ImportImage(i.Url, i.ThumbUrl, i.Credit, i.License, i.SourcePage, ImageDescription(i.Description))).ToList(),
            });
        }
        return new Result(objects, skipped);
    }

    /// <summary>
    /// The page text as plain text (the brief: no HTML): entities are decoded first (so an encoded tag goes too), a line break tag becomes a new line, other tags go.
    /// Trimmed; empty is null; longer than the brief allows is cut, with "…" at the end. NASA texts hold HTML.
    /// </summary>
    public static string? ImageDescription(string? text)
    {
        var t = text is null ? null : Tag.Replace(LineBreak.Replace(WebUtility.HtmlDecode(text), "\n"), "").Trim();
        if (string.IsNullOrEmpty(t)) return null;
        return t.Length <= MaxImageDescription ? t : t[..(MaxImageDescription - 1)].TrimEnd() + "…";
    }

    private static readonly Regex LineBreak = new(@"<br\s*/?>", RegexOptions.IgnoreCase);
    private static readonly Regex Tag = new(@"</?[a-zA-Z][^>]*>");

    /// <summary>Batches of at most <see cref="MaxBatch"/> objects (D9: more is a 400).</summary>
    public static IReadOnlyList<IReadOnlyList<ImportObject>> Batches(IReadOnlyList<ImportObject> objects) =>
        objects.Chunk(MaxBatch).Select(c => (IReadOnlyList<ImportObject>)c).ToList();

    /// <summary>The body of POST /api/cosmic/import, as send writes it. Checked against docs/briefs/cosmic.schema.json (ContractTests).</summary>
    public static string ToJson(IReadOnlyList<ImportObject> objects) =>
        JsonSerializer.Serialize(new { objects }, BuildCandidates.Json);
}
