using BGAPI.Cosmic.Importer.Sources;

namespace BGAPI.Cosmic.Importer.Rules;

/// <summary>One image candidate for one object (D46, D50, D57). Sizes: only links on an allowed host (D9).</summary>
public sealed record ImageCandidate(
    string Slug, string Source, string SourceId, string Title, string? Type, bool Named,
    string Credit, string CreditFrom, string License, string SourcePage, IReadOnlyList<ImageSize> Sizes,
    string? Url, string? ThumbUrl)
{
    public int Score { get; init; }
    public IReadOnlyList<string> Reasons { get; init; } = [];
    /// <summary>The text of the image page (NASA: AVAIL:Description). You can pick it as the object description.</summary>
    public string? Description { get; init; }
    /// <summary>The release date of the image page, yyyy-MM-dd.</summary>
    public string? Released { get; init; }
    /// <summary>"About the Object" of the image page (not NASA).</summary>
    public AboutObject? About { get; init; }
    /// <summary>The page puts the image only in other constellations ("the page says X, the object is in Y"). Used after the model (ConstellationRule).</summary>
    public string? OtherConstellation { get; init; }
}

/// <summary>An image a rule threw away (D57), with what is needed for a quick look in the review.</summary>
public sealed record DroppedImage(
    string Slug, string Source, string SourceId, string Title, string? Type, string By, string Reason,
    string? Credit, string? SourcePage, IReadOnlyList<ImageSize> Sizes, string? Url, string? ThumbUrl)
{
    public string? Description { get; init; }
    public string? Released { get; init; }
    public AboutObject? About { get; init; }
}

/// <summary>X01 stage 3: one hit becomes a candidate, or a dropped image with its reason (throw-away rules, D57).</summary>
public static class ImageCandidates
{
    public sealed record Result(ImageCandidate? Candidate, DroppedImage? Dropped)
    {
        public string? Refused => Dropped?.Reason;
    }

    /// <summary>objectConstellation: where our object is. A page that puts the image only in other constellations is still kept, with OtherConstellation set.</summary>
    public static Result FromDjangoplicity(string slug, string source, string site, SearchHit hit, DjangoplicityPage? page,
        IReadOnlyList<string> terms, IReadOnlyList<string> allowed, string? objectConstellation = null)
    {
        var sizes = Sizes(hit.Links.Concat(page?.Sizes.Select(s => s.Url) ?? []), allowed);
        var (url, thumb) = WebSizes.Pick(sizes);
        var sourcePage = site + hit.PagePath;
        Result No(string why) => new(null, new DroppedImage(slug, source, hit.Id, hit.Title, page?.Type, "rule", why,
            page?.Credit, sourcePage, sizes, url, thumb) { Description = page?.Description, Released = page?.Released, About = page?.About });

        if (page is null) return No("page not fetched");
        if (page.Credit is null) return No("missing credit");
        if (ImageRules.NotARealPicture(page.Type)) return No($"not a real picture (type {page.Type})");
        if (page.Credit.Length > 500) return No("credit longer than 500 characters");
        if (sizes.Count == 0) return No("no image on an allowed host");
        if (url is null || thumb is null) return No("no web size or no thumbnail on an allowed host");
        var places = page.About?.Constellations ?? [];
        var other = objectConstellation is not null && places.Count > 0 && !places.Any(p => Constellations.Same(p, objectConstellation))
            ? $"the page says {string.Join(", ", places)}, the object is in {objectConstellation}"
            : null;
        var named = Pairing.Names(hit.Title, terms) || page.Names.Any(n => Pairing.Names(n, terms));
        return new(new ImageCandidate(slug, source, hit.Id, hit.Title, page.Type, named,
            page.Credit, "credit", "CC-BY-4.0", sourcePage, sizes, url, thumb)
        { Description = page.Description, Released = page.Released, About = page.About, OtherConstellation = other }, null);
    }

    public static Result FromNasa(string slug, SearchHit hit, NasaInfo? info, IReadOnlyList<string> terms, IReadOnlyList<string> allowed)
    {
        var sizes = Sizes(hit.Links, allowed);
        var (url, thumb) = WebSizes.Pick(sizes);
        var sourcePage = $"https://images.nasa.gov/details/{Uri.EscapeDataString(hit.Id)}";
        Result No(string why) => new(null, new DroppedImage(slug, "nasa", hit.Id, hit.Title, null, "rule", why,
            info?.Credit, sourcePage, sizes, url, thumb) { Description = info?.Description, Released = info?.Released });

        if (info is null) return No("metadata not fetched");
        if (info.Refused is not null) return No(info.Refused);
        if (ImageRules.NasaTextSaysNotReal(info.Text) || ImageRules.NasaTextSaysNotReal(hit.Title)) return No("not a real picture (NASA text)");
        if (info.Credit!.Length > 500) return No("credit longer than 500 characters");
        if (sizes.Count == 0) return No("no image on an allowed host");
        if (url is null || thumb is null) return No("no web size or no thumbnail on an allowed host");
        var named = Pairing.Names(hit.Title, terms) || hit.Keywords.Any(k => Pairing.Names(k, terms));
        return new(new ImageCandidate(slug, "nasa", hit.Id, hit.Title, null, named,
            info.Credit, info.CreditFrom!, info.License!, sourcePage, sizes, url, thumb) { Description = info.Description, Released = info.Released }, null);
    }

    private static List<ImageSize> Sizes(IEnumerable<string> urls, IReadOnlyList<string> allowed) =>
        urls.Where(u => ImageRules.HostAllowed(u, allowed)).Distinct(StringComparer.Ordinal)
            .Select(u => new ImageSize(SourcePages.SizeName(u), u)).ToList();
}
