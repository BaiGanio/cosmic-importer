namespace BGAPI.Cosmic.Importer.Rules;

/// <summary>
/// Decided 2026-11-28: the constellation rule runs after the model. A kept image that the model kept, whose page puts it
/// only in other constellations (ImageCandidate.OtherConstellation), is dropped with that reason and goes to the "other
/// objects" (tag "constellation"). Not checked by the model yet, dropped by the model, or dropped by you: no change.
/// You can bring it back on the code filter page (a "keep"): then the rule leaves it alone.
/// </summary>
public static class ConstellationRule
{
    public static Dictionary<(string Source, string Id), string> Drops(BuildCandidates.ObjectCandidates o, ReviewServer.Choices? choice,
        Func<ImageCandidate, ModelState> model)
    {
        var yours = (choice?.Drop ?? []).Concat(choice?.Keep ?? []).Select(p => (p.Source, p.Id)).ToHashSet();
        return o.Candidates
            .Where(c => c.OtherConstellation is not null && !yours.Contains((c.Source, c.SourceId)) && model(c) == ModelState.Keep)
            .ToDictionary(c => (c.Source, c.SourceId), c => Reason(c.OtherConstellation!));
    }

    public static string Reason(string otherConstellation) => $"constellation and object do not match: {otherConstellation}";
}
