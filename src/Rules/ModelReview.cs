namespace BGAPI.Cosmic.Importer.Rules;

public enum ModelState { NotChecked, Keep, Drop }

/// <summary>What the model said about one image. OldRules: the answer was given to another prompt (the rules or the page text changed).</summary>
public sealed record ModelView(AgentAnswer? Answer, bool OldRules)
{
    public ModelState State => Answer is null ? ModelState.NotChecked : Answer.Keep ? ModelState.Keep : ModelState.Drop;
}

/// <summary>
/// The model page (review, /model). A model drop counts only when the human agrees. An agree is a
/// normal drop in docs/picks.json, so the code filter page shows it too. No agree: the image stays as the code decided.
/// </summary>
public static class ModelReview
{
    /// <summary>The view of one cached answer. No cache: not checked. An answer that the rules file cannot read: not checked.</summary>
    public static ModelView View(string? raw, string? cachedSha, string currentSha, IReadOnlyList<string> ruleIds)
    {
        if (raw is null) return new(null, false);
        return new(AgentCheck.Parse(raw, ruleIds), cachedSha != currentSha);
    }

    /// <summary>Agree (add a drop) or undo (remove the drop) for some images of one object. The other choices stay.</summary>
    public static Dictionary<string, ReviewServer.Choices> SetAgree(IReadOnlyDictionary<string, ReviewServer.Choices> picks,
        string slug, IReadOnlyList<ReviewServer.Pick> images, bool agree)
    {
        var next = picks.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        next.TryGetValue(slug, out var old);
        var drop = (old?.Drop ?? []).Where(p => !images.Contains(p)).ToList();
        if (agree) drop.AddRange(images.Distinct());
        var choices = new ReviewServer.Choices(drop, old?.Keep ?? []);
        if (choices.Drop.Count + choices.Keep.Count == 0) next.Remove(slug);
        else next[slug] = choices;
        return next;
    }
}
