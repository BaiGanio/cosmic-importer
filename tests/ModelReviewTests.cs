namespace BGAPI.Cosmic.Importer.Tests;

/// <summary>The model page: a model drop counts only when the human agrees; an agree is a drop in docs/picks.json.</summary>
public class ModelReviewTests
{
    private static readonly string[] Rules = ["R1", "R9"];
    private static ReviewServer.Pick P(string id) => new("esahubble", id);

    [Fact]
    public void No_cached_answer_is_not_checked()
    {
        var v = ModelReview.View(null, null, "sha", Rules);
        Assert.Equal((ModelState.NotChecked, false), (v.State, v.OldRules));
    }

    [Fact]
    public void A_drop_with_the_same_prompt_is_a_drop_with_current_rules()
    {
        var v = ModelReview.View("""{"keep": false, "broken": ["R9"], "score": 1, "reason": "another object"}""", "sha", "sha", Rules);
        Assert.Equal((ModelState.Drop, false), (v.State, v.OldRules));
        Assert.Equal(["R9"], v.Answer!.Broken);
    }

    [Fact]
    public void A_keep_with_another_prompt_is_a_keep_with_old_rules()
    {
        var v = ModelReview.View("""{"keep": true, "broken": [], "score": 9, "reason": "fine"}""", "old", "new", Rules);
        Assert.Equal((ModelState.Keep, true), (v.State, v.OldRules));
    }

    [Fact]
    public void An_answer_with_a_rule_that_is_gone_is_not_checked()
    {
        var v = ModelReview.View("""{"keep": false, "broken": ["R4"], "score": 1, "reason": "x"}""", "old", "new", Rules);
        Assert.Equal(ModelState.NotChecked, v.State);
    }

    [Fact]
    public void Agree_adds_drops_once_and_keeps_the_other_choices()
    {
        var picks = new Dictionary<string, ReviewServer.Choices>
        {
            ["messier-31"] = new([P("a")], [P("z")]),
            ["messier-42"] = new([P("q")], []),
        };
        var next = ModelReview.SetAgree(picks, "messier-31", [P("a"), P("b"), P("b")], true);
        Assert.Equal([P("a"), P("b")], next["messier-31"].Drop);
        Assert.Equal([P("z")], next["messier-31"].Keep);
        Assert.Equal([P("q")], next["messier-42"].Drop);
    }

    [Fact]
    public void Agree_on_an_object_with_no_choices_adds_it()
    {
        var next = ModelReview.SetAgree(new Dictionary<string, ReviewServer.Choices>(), "messier-40", [P("a")], true);
        Assert.Equal([P("a")], next["messier-40"].Drop);
    }

    [Fact]
    public void Undo_removes_only_those_drops_and_an_empty_object_goes()
    {
        var picks = new Dictionary<string, ReviewServer.Choices> { ["messier-31"] = new([P("a"), P("b")], []) };
        var once = ModelReview.SetAgree(picks, "messier-31", [P("a")], false);
        Assert.Equal([P("b")], once["messier-31"].Drop);
        Assert.False(ModelReview.SetAgree(once, "messier-31", [P("b")], false).ContainsKey("messier-31"));
    }
}
