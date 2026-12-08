using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using BGAPI.Cosmic.Importer.Rules;

namespace BGAPI.Cosmic.Importer.Sources;

public sealed record ImageSize(string Name, string Url);

/// <summary>
/// The "About the Object" box of an image page, as the page writes it: what the image shows. Types: one per line
/// ("Milky Way : Nebula : Type : Star Formation"). Distance as written ("1400 light years").
/// </summary>
public sealed record AboutObject(IReadOnlyList<string> Names, IReadOnlyList<string> Types, string? Distance,
    IReadOnlyList<string> Constellations, IReadOnlyList<string> Categories);

/// <summary>What one ESA/Hubble, ESA/Webb, ESO or NOIRLab image page says.</summary>
public sealed record DjangoplicityPage(string? Credit, string? Type, IReadOnlyList<string> Names, IReadOnlyList<ImageSize> Sizes)
{
    /// <summary>The page's text between its title and its credit, plain (D57: the model reads it).</summary>
    public string? Description { get; init; }
    /// <summary>"About the Object". Null: the page has no such box.</summary>
    public AboutObject? About { get; init; }
    /// <summary>"Release date", as yyyy-MM-dd (ReleaseDate).</summary>
    public string? Released { get; init; }
}

/// <summary>What one NASA metadata.json says (D54). Refused: why the item cannot be used, or null.</summary>
public sealed record NasaInfo(string? Credit, string? CreditFrom, string? License, string? Refused, string Text)
{
    /// <summary>AVAIL:Description alone: the text a person can read.</summary>
    public string? Description { get; init; }
    /// <summary>The date the item was made, as yyyy-MM-dd (ReleaseDate). NASA has no release date field.</summary>
    public string? Released { get; init; }
}

/// <summary>X01 stage 3: reads the cached detail answers. Values as the source writes them, except CleanCredit (D53).</summary>
public static partial class SourcePages
{
    [GeneratedRegex(@"<div class=""credit"">([\s\S]*?)</div>")] private static partial Regex CreditBox();
    // ESA/Hubble and ESA/Webb: <table aria-describedby="About the Image"><tr><th>Type:</th> (often after other text).
    // ESO and NOIRLab: <h3>About the Image</h3><div><table><tr><td class="title">Type:</td>.
    [GeneratedRegex(@"(?:aria-describedby=""About the Image""|About the Image</h3>\s*<div>\s*<table)>([\s\S]*?)</table>")] private static partial Regex ImageTable();
    [GeneratedRegex(@"(?:aria-describedby=""About the Object""|About the Object</h3>\s*<div>\s*<table)>([\s\S]*?)</table>")] private static partial Regex ObjectTable();
    [GeneratedRegex(@"class=""archive_dl_text""><a href=""([^""]+)""")] private static partial Regex SizeLink();
    [GeneratedRegex(@"<[^>]+>")] private static partial Regex Tag();

    public static DjangoplicityPage Djangoplicity(string html)
    {
        var credit = CreditBox().Match(html);
        var image = ImageTable().Match(html);
        var obj = ObjectTable().Match(html);
        var names = obj.Success ? Row(obj.Groups[1].Value, "Name") : null;
        var nameList = names is null ? [] : names.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
        return new DjangoplicityPage(
            credit.Success ? ImageRules.CleanCredit(credit.Groups[1].Value) : null,
            image.Success ? Row(image.Groups[1].Value, "Type") : null,
            nameList,
            SizeLink().Matches(html).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value))
                .Select(u => new ImageSize(SizeName(u), u)).ToList())
        {
            Description = Description(html),
            About = obj.Success
                ? new AboutObject(nameList, Lines(Cell(obj.Groups[1].Value, "Type")), Text(Cell(obj.Groups[1].Value, "Distance")),
                    Items(Cell(obj.Groups[1].Value, "Constellation")), Items(Cell(obj.Groups[1].Value, "Category")))
                : null,
            Released = image.Success ? ReleaseDate.Parse(Row(image.Groups[1].Value, "Release date")) : null,
        };
    }

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)] private static partial Regex LineBreak();
    [GeneratedRegex(@"<a\b[^>]*>([\s\S]*?)</a>", RegexOptions.IgnoreCase)] private static partial Regex Link();

    /// <summary>The inner HTML of the cell next to "label:", or null.</summary>
    private static string? Cell(string table, string label)
    {
        var m = Regex.Match(table, @"<t[hd][^>]*>\s*" + Regex.Escape(label) + @":\s*</t[hd]>\s*<td[^>]*>([\s\S]*?)</td>");
        return m.Success ? m.Groups[1].Value : null;
    }

    /// <summary>Plain text: tags out, entities decoded, spaces made one. Empty is null.</summary>
    private static string? Text(string? cellHtml)
    {
        if (cellHtml is null) return null;
        var t = Spaces().Replace(WebUtility.HtmlDecode(Tag().Replace(LineBreak().Replace(cellHtml, " "), "")), " ").Trim();
        return t.Length == 0 ? null : t;
    }

    /// <summary>One item per line (br).</summary>
    private static IReadOnlyList<string> Lines(string? cellHtml) =>
        cellHtml is null ? [] : LineBreak().Split(cellHtml).Select(Text).OfType<string>().ToList();

    /// <summary>One item per link ("<a>Nebulae</a><a>Star Clusters</a>"); with no link, one per line.</summary>
    private static IReadOnlyList<string> Items(string? cellHtml)
    {
        if (cellHtml is null) return [];
        var links = Link().Matches(cellHtml).Select(m => Text(m.Groups[1].Value)).OfType<string>().ToList();
        return links.Count > 0 ? links : Lines(cellHtml);
    }

    [GeneratedRegex(@"<div class=""archive-image[\s\S]*?</a>\s*</div>")] private static partial Regex ImageBox();
    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();

    private static string? Description(string html)
    {
        var credit = html.IndexOf("<strong>Credit:</strong>", StringComparison.Ordinal);
        if (credit < 0) return null;
        var h1 = html.LastIndexOf("</h1>", credit, StringComparison.Ordinal);
        if (h1 < 0) return null;
        var part = ImageBox().Replace(html[(h1 + 5)..credit], " ");
        part = Regex.Replace(part, @"</?(p|div|br|li|ul|ol|h\d|tr|td|table)\b[^>]*>", " ", RegexOptions.IgnoreCase);
        var text = Spaces().Replace(WebUtility.HtmlDecode(Tag().Replace(part, "")), " ").Trim();
        text = Regex.Replace(text, @" ([.,;:!?])", "$1");
        return text.Length == 0 ? null : text;
    }

    private static string? Row(string table, string label) =>
        Cell(table, label) is { } cell ? WebUtility.HtmlDecode(Tag().Replace(cell, "")).Trim() : null;

    [GeneratedRegex(@"~([A-Za-z0-9]+)\.[A-Za-z0-9]+$")] private static partial Regex NasaSize();
    [GeneratedRegex(@"/([^/]+)/[^/]+$")] private static partial Regex Folder();

    /// <summary>NASA: the ~suffix (thumb, small, medium, large, orig). Others: the folder (thumb300y, screen, large, ...).</summary>
    public static string SizeName(string url)
    {
        var n = NasaSize().Match(url);
        if (n.Success) return n.Groups[1].Value;
        var f = Folder().Match(url);
        return f.Success ? f.Groups[1].Value : url;
    }

    [GeneratedRegex(@"^Creative Commons Attribution (\d\.\d)\b")] private static partial Regex CcBy();

    public static NasaInfo NasaMetadata(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        (string? credit, string? from) = First(root, ("XMP:Credit", "credit"), ("AVAIL:Creator", "creator"),
            ("XMP:Creator", "creator"), ("AVAIL:Photographer", "photographer"));
        credit = credit is null ? "NASA" : ImageRules.CleanCredit(credit);
        from ??= "fallback";

        var text = string.Join("\n", new[] { Str(root, "AVAIL:Title") ?? Str(root, "XMP:Title"), Str(root, "AVAIL:Description"),
            Str(root, "AVAIL:Keywords") }.OfType<string>());

        string? refused = null, license = null;
        var flag = root.TryGetProperty("Photoshop:CopyrightFlag", out var f)
            && (f.ValueKind == JsonValueKind.True || (f.ValueKind == JsonValueKind.String && bool.TryParse(f.GetString(), out var b) && b));
        if (flag || !string.IsNullOrWhiteSpace(Str(root, "AVAIL:Copyright")))
            refused = "third-party copyright";
        else if (Str(root, "XMP:UsageTerms") is { } terms && terms.Trim().Length > 0)
        {
            var cc = CcBy().Match(terms);
            if (cc.Success) license = $"CC-BY-{cc.Groups[1].Value}";
            else refused = $"unknown usage terms: {terms}";
        }
        else license = "public-domain";

        var description = Str(root, "AVAIL:Description")?.Trim();
        var released = new[] { "AVAIL:DateCreated", "XMP:DateCreated", "IPTC:DateCreated", "Composite:DateTimeOriginal" }
            .Select(k => ReleaseDate.Parse(Str(root, k))).FirstOrDefault(d => d is not null);
        return new NasaInfo(credit, from, license, refused, text) { Description = string.IsNullOrEmpty(description) ? null : description, Released = released };
    }

    private static (string?, string?) First(JsonElement root, params (string Key, string From)[] keys)
    {
        foreach (var (key, from) in keys)
            if (Str(root, key) is { } v && v.Trim().Length > 0) return (v, from);
        return (null, null);
    }

    /// <summary>A string, or an array of strings joined by ", ". Null for null, a missing key, or another kind.</summary>
    private static string? Str(JsonElement root, string key) =>
        !root.TryGetProperty(key, out var v) ? null
        : v.ValueKind == JsonValueKind.String ? v.GetString()
        : v.ValueKind == JsonValueKind.Array ? string.Join(", ", v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()))
        : null;
}
