namespace BGAPI.Cosmic.Importer.Rules;

/// <summary>
/// X01 D59: an image whose page "Name:" field names only other objects (N83B found by the search "Orion Nebula")
/// is a real image of another object. build-candidates lists it in the report (docs/images-report.md).
/// </summary>
public static class OtherObjects
{
    public sealed record Find(string Source, string SourceId, string Title, IReadOnlyList<string> NamesOnPage,
        string? Credit, string SourcePage, string RulesSay, string Slug, string SearchTerm);

    public static bool IsOther(IReadOnlyList<string> namesOnPage, IReadOnlyList<string> terms) =>
        namesOnPage.Count > 0 && !namesOnPage.Any(n => Pairing.Names(n, terms));
}
