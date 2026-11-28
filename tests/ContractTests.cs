using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;

namespace BGAPI.Cosmic.Importer.Tests;

/// <summary>
/// The contract (BaiGanio/baiganio-platform#5): every body that send POSTs to /api/cosmic/import passes
/// docs/briefs/cosmic.schema.json, $defs/importRequest. A copy of the platform file: do not edit it here.
/// </summary>
public class ContractTests
{
    private static readonly JsonSchema ImportRequest = LoadImportRequest();

    private static JsonSchema LoadImportRequest()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "cosmic-importer.sln"))) dir = dir.Parent;
        if (dir is null) throw new InvalidOperationException("cosmic-importer.sln not found above the test folder");
        var root = JsonNode.Parse(File.ReadAllText(Path.Combine(dir.FullName, "docs", "briefs", "cosmic.schema.json")))!.AsObject();
        root["$ref"] = "#/$defs/importRequest";
        return JsonSchema.FromText(root.ToJsonString());
    }

    private static IReadOnlyList<string> Errors(string json)
    {
        var result = ImportRequest.Evaluate(JsonDocument.Parse(json).RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
        return result.IsValid ? [] : (result.Details ?? []).Where(d => d.Errors is not null)
            .SelectMany(d => d.Errors!.Select(e => $"{d.InstanceLocation}: {e.Key} {e.Value}")).ToList();
    }

    private static ManifestImage I(string id) =>
        new("esahubble", id, "t", "https://cdn.esahubble.org/" + id + ".jpg", "https://cdn.esahubble.org/thumb/" + id + ".jpg",
            "ESA/Hubble", "CC-BY-4.0", "https://esahubble.org/images/" + id + "/");

    private static ManifestFile M(string slug, string? description, params ManifestImage[] images) =>
        new("2026-11-28T10:00:00Z", new() { [slug] = new ManifestObject("2026-11-28T10:00:00Z", images) { Description = description } });

    /// <summary>Every field the facts can hold, set.</summary>
    private static readonly CosmicObject Full = new()
    {
        Slug = "messier-31", Name = "Andromeda Galaxy", Aliases = ["M31", "NGC 224"], Category = "galaxy",
        Subcategory = "spiral", Constellation = "Andromeda", Ra = "00:42:44.3", Dec = "+41:16:09", DistanceLy = 2_537_000,
        Magnitude = 3.44, Discovered = "964",
        Facts = [new("diameter", "Diameter", "152000", "ly"), new("type", "Hubble type", "SA(s)b", null)],
        Sources = [new("OpenNGC", "NGC0224", "CC-BY-SA-4.0", "https://github.com/mattiaverga/OpenNGC")],
    };

    /// <summary>Only what the brief requires: the optional fields are null, so they are not written.</summary>
    private static readonly CosmicObject Bare = new()
    {
        Slug = "messier-40", Name = "Winnecke 4", Category = "star",
        Sources = [new("Wikidata", "Q1155012", "CC0-1.0", "https://www.wikidata.org/wiki/Q1155012")],
    };

    private static IEnumerable<string> Bodies(CosmicObject facts, ManifestFile manifest) =>
        ImportPayload.Batches(ImportPayload.Build([facts], manifest).Objects).Select(ImportPayload.ToJson);

    [Fact]
    public void A_payload_with_every_field_passes_the_schema() =>
        Assert.All(Bodies(Full, M("messier-31", "barred spiral galaxy", I("a") with { Description = new string('x', 5000) }, I("b") with { Description = "Page text." })), b => Assert.Empty(Errors(b)));

    [Fact]
    public void A_payload_with_only_the_required_fields_passes_the_schema() =>
        Assert.All(Bodies(Bare, M("messier-40", null, I("c"))), b => Assert.Empty(Errors(b)));

    [Fact]
    public void Every_batch_of_a_large_import_passes_the_schema()
    {
        var facts = Enumerable.Range(1, 1001).Select(i => Bare with { Slug = "object-" + i }).ToList();
        var manifest = new ManifestFile("on", facts.ToDictionary(f => f.Slug, _ => new ManifestObject("on", [I("c")])));
        var bodies = ImportPayload.Batches(ImportPayload.Build(facts, manifest).Objects).Select(ImportPayload.ToJson).ToList();
        Assert.Equal(2, bodies.Count);
        Assert.All(bodies, b => Assert.Empty(Errors(b)));
    }

    /// <summary>The check is not empty: a renamed field fails (additionalProperties: false).</summary>
    [Fact]
    public void A_renamed_field_fails_the_schema()
    {
        var body = Bodies(Full, M("messier-31", null, I("a"))).Single().Replace("\"credit\":", "\"credits\":");
        Assert.NotEmpty(Errors(body));
    }
}
