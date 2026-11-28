using System.Net;
using System.Text;
using System.Text.Json;
using BGAPI.Cosmic.Importer.Rules;

namespace BGAPI.Cosmic.Importer;

/// <summary>
/// X01 stage 3 to 4: a local review page (D52, D57). Tab "Kept": the ranked images the rules kept;
/// untick to drop. Tab "Dropped": what a rule threw away, and why; tick to bring back. Save writes
/// docs/picks.json: per slug, the human "drop" and "keep" (brought back) lists. The final set
/// of an object = its kept images - drop + keep, so a new ranking run keeps the human choices. Listens on http://localhost:5199/ only, until Ctrl+C. No tests (D24).
/// The model page (/model): what the model said about each kept image, next to the code score. A model drop counts
/// only when the human agrees; an agree is saved at once as a drop in docs/picks.json (ModelReview). An agree with an
/// R9 drop (another object) also marks it "other object" in docs/marked.json, unless the human turned that off on the card.
/// Run: dotnet run --project src -- review [model]
/// </summary>
public static class ReviewServer
{
    private const string Prefix = "http://localhost:5199/";
    private const int MaxBody = 5_000_000;

    public sealed record Pick(string Source, string Id);
    public sealed record Choices(List<Pick> Drop, List<Pick> Keep)
    {
        public bool IsEmpty => Drop.Count + Keep.Count == 0;
    }
    public sealed record PicksFile(string SavedOn, Dictionary<string, Choices> Objects);
    private sealed record SaveBody(Dictionary<string, Choices>? Objects);
    /// <summary>Mark: some of Images to mark "other object" too (agree) or to unmark (undo). The model page sends the R9 drops.</summary>
    private sealed record AgreeBody(string? Slug, List<Pick>? Images, bool Agree, List<Pick>? Mark);
    private sealed record ApproveBody(string? Slug, bool Approve);
    private sealed record MarkBody(string? Slug, string? Source, string? Id, bool Mark);

    public static async Task<int> RunAsync(string importer, string docs, string[] args)
    {
        var model = args.Length > 0 ? args[0] : AgentRun.DefaultModel;
        var html = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Review", "review.html"));
        var modelHtml = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Review", "model.html"));
        var markedHtml = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Review", "marked.html"));
        var downloads = Path.Combine(importer, "downloads");
        var candidatesFile = Path.Combine(importer, "out", "image-candidates.json");
        var picksFile = Path.Combine(docs, "picks.json");
        var manifestFile = Path.Combine(importer, "out", "manifest.json");
        var markedFile = Path.Combine(docs, "marked.json");
        var read = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var candidates = JsonSerializer.Deserialize<BuildCandidates.CandidatesFile>(await File.ReadAllTextAsync(candidatesFile), read)!;
        var kept = candidates.Objects.ToDictionary(o => o.Slug, o => o.Candidates.Select(c => (c.Source, c.SourceId)).ToHashSet());
        var dropped = candidates.Objects.ToDictionary(o => o.Slug, o => o.Dropped.Select(c => (c.Source, c.SourceId)).ToHashSet());
        var facts = SearchMeasure.Load(importer, candidates.Objects.Select(o => o.Slug)).ToDictionary(o => o.Slug);
        var pageText = new Dictionary<(string, string), (IReadOnlyList<string> Names, string? Description)>();

        using var listener = new HttpListener();
        listener.Prefixes.Add(Prefix);
        listener.Start();
        Console.WriteLine($"Code filter page: {Prefix}");
        Console.WriteLine($"Model page:       {Prefix}model  (model {model}, answers in out/agent/{model.Replace(':', '_')}/)");
        Console.WriteLine($"Marked page:      {Prefix}marked  (images marked \"other object\", in {markedFile})");
        Console.WriteLine($"Picks: {picksFile}");
        Console.WriteLine($"Official file (Approve writes it, send reads it): {manifestFile}  (Ctrl+C to stop)");
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); listener.Stop(); };

        while (!stop.IsCancellationRequested)
        {
            HttpListenerContext ctx;
            try { ctx = await listener.GetContextAsync(); }
            catch (Exception) when (stop.IsCancellationRequested) { break; }
            catch (HttpListenerException) { break; }
            try { await HandleAsync(ctx); }
            catch (Exception e)
            {
                // The browser can close the connection while we answer. Then the error answer fails too.
                // That must not stop the server.
                try { await SendAsync(ctx, 500, "text/plain", e.Message); }
                catch (Exception) { ctx.Response.Abort(); }
            }
        }
        return 0;

        async Task HandleAsync(HttpListenerContext ctx)
        {
            var path = ctx.Request.Url?.AbsolutePath ?? "/";
            if (ctx.Request.HttpMethod == "GET" && path == "/")
                await SendAsync(ctx, 200, "text/html; charset=utf-8", html);
            else if (ctx.Request.HttpMethod == "GET" && path == "/data")
            {
                var picks = await ReadPicksAsync();
                await SendAsync(ctx, 200, "application/json",
                    JsonSerializer.Serialize(new { objects = candidates.Objects, picks, approval = await ApprovalAsync(), marked = await MarkedKeysAsync() }, BuildCandidates.Json));
            }
            else if (ctx.Request.HttpMethod == "GET" && path == "/marked")
                await SendAsync(ctx, 200, "text/html; charset=utf-8", markedHtml);
            else if (ctx.Request.HttpMethod == "GET" && path == "/marked/data")
                await SendAsync(ctx, 200, "application/json", JsonSerializer.Serialize(new { images = await ReadMarkedAsync() }, BuildCandidates.Json));
            else if (ctx.Request.HttpMethod == "POST" && path == "/mark")
            {
                if (ctx.Request.ContentLength64 > MaxBody) { await SendAsync(ctx, 413, "text/plain", "too big"); return; }
                using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                var body = JsonSerializer.Deserialize<MarkBody>(await reader.ReadToEndAsync(), read);
                if (body?.Slug is not { } slug || body.Source is not { } source || body.Id is not { } id)
                { await SendAsync(ctx, 400, "text/plain", "slug, source and id are needed"); return; }
                MarkedImage? entry = null;
                if (body.Mark && (entry = MarkEntry(slug, source, id)) is null)
                { await SendAsync(ctx, 400, "text/plain", $"unknown image {source} {id} for {slug}"); return; }
                var next = Marked.Set(await ReadMarkedAsync(), slug, source, id, entry);
                await WriteMarkedAsync(next);
                await SendAsync(ctx, 200, "text/plain", $"{(body.Mark ? "marked" : "unmarked")} {source} {id}: {next.Count} marked in docs/marked.json");
            }
            else if (ctx.Request.HttpMethod == "GET" && path == "/approval")
                await SendAsync(ctx, 200, "application/json", JsonSerializer.Serialize(await ApprovalAsync(), BuildCandidates.Json));
            else if (ctx.Request.HttpMethod == "POST" && path == "/approve")
            {
                if (ctx.Request.ContentLength64 > MaxBody) { await SendAsync(ctx, 413, "text/plain", "too big"); return; }
                using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                var body = JsonSerializer.Deserialize<ApproveBody>(await reader.ReadToEndAsync(), read);
                var o = candidates.Objects.FirstOrDefault(x => x.Slug == body?.Slug);
                if (o is null) { await SendAsync(ctx, 400, "text/plain", $"unknown object {body?.Slug}"); return; }
                var now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
                // The final set from the saved choices, written in full: a new run of build-candidates or agent cannot change it.
                var final = Manifest.FinalSet(o, (await ReadPicksAsync()).GetValueOrDefault(o.Slug));
                var next = Manifest.Set(await ReadManifestAsync(), o.Slug, body!.Approve
                    ? new ManifestObject(now, final.Images) { Description = facts[o.Slug].Description }
                    : null);
                Directory.CreateDirectory(Path.GetDirectoryName(manifestFile)!);
                await File.WriteAllTextAsync(manifestFile, JsonSerializer.Serialize(new ManifestFile(now, next), BuildCandidates.Json) + "\n");
                await SendAsync(ctx, 200, "text/plain", body.Approve
                    ? $"approved {o.Slug}: {final.Images.Count} images in out/manifest.json" + (final.NotSent.Count > 0 ? $"; not sendable: {final.NotSent.Count}" : "")
                    : $"{o.Slug} taken out of out/manifest.json");
                Console.WriteLine($"Saved {manifestFile}");
            }
            else if (ctx.Request.HttpMethod == "GET" && path == "/model")
                await SendAsync(ctx, 200, "text/html; charset=utf-8", modelHtml);
            else if (ctx.Request.HttpMethod == "GET" && path == "/model/data")
            {
                // Read again on every load: the agent can run while the page is open, and the rules file can change.
                var rules = await File.ReadAllTextAsync(Path.Combine(docs, "image-rules.md"));
                var ruleIds = AgentCheck.RuleIds(rules);
                var drops = (await ReadPicksAsync()).ToDictionary(p => p.Key, p => (p.Value.Drop ?? []).Select(x => (x.Source, x.Id)).ToHashSet());
                var objects = candidates.Objects.Select(o => new
                {
                    o.Slug,
                    o.Name,
                    Cards = o.Candidates.Select(c =>
                    {
                        var view = ViewFor(o.Slug, c, rules, ruleIds);
                        return new
                        {
                            Image = c,
                            view.Answer,
                            State = view.State switch { ModelState.Drop => "drop", ModelState.Keep => "keep", _ => "notChecked" },
                            view.OldRules,
                            Dropped = drops.TryGetValue(o.Slug, out var d) && d.Contains((c.Source, c.SourceId)),
                        };
                    }).ToList(),
                }).ToList();
                await SendAsync(ctx, 200, "application/json", JsonSerializer.Serialize(new { model, objects, approval = await ApprovalAsync(), marked = await MarkedKeysAsync() }, BuildCandidates.Json));
            }
            else if (ctx.Request.HttpMethod == "POST" && path == "/model/agree")
            {
                if (ctx.Request.ContentLength64 > MaxBody) { await SendAsync(ctx, 413, "text/plain", "too big"); return; }
                using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                var body = JsonSerializer.Deserialize<AgreeBody>(await reader.ReadToEndAsync(), read);
                if (body?.Slug is not { } slug || !kept.TryGetValue(slug, out var k))
                { await SendAsync(ctx, 400, "text/plain", $"unknown object {body?.Slug}"); return; }
                var images = body.Images ?? [];
                var bad = images.FirstOrDefault(p => !k.Contains((p.Source, p.Id)));
                if (bad is not null) { await SendAsync(ctx, 400, "text/plain", $"unknown image {bad.Source} {bad.Id} for {slug}"); return; }
                var mark = (body.Mark ?? []).Distinct().ToList();
                var badMark = mark.FirstOrDefault(p => !images.Contains(p));
                if (badMark is not null) { await SendAsync(ctx, 400, "text/plain", $"mark {badMark.Source} {badMark.Id} is not in the images of this agree"); return; }
                // Read the file again, so choices saved on the code filter page in the meantime stay.
                var next = ModelReview.SetAgree(await ReadPicksAsync(), slug, images, body.Agree);
                await File.WriteAllTextAsync(picksFile,
                    JsonSerializer.Serialize(new PicksFile(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"), next), BuildCandidates.Json) + "\n");
                Console.WriteLine($"Saved {picksFile}");
                var marks = "";
                if (mark.Count > 0)
                {
                    // Agree: the model says R9 (another object), and the human agrees, so it is marked too. Undo: the mark goes too.
                    var all = await ReadMarkedAsync();
                    foreach (var p in mark) all = Marked.Set(all, slug, p.Source, p.Id, body.Agree ? MarkEntry(slug, p.Source, p.Id) : null);
                    await WriteMarkedAsync(all);
                    marks = $" {(body.Agree ? "Marked" : "Unmarked")} \"other object\": {mark.Count} ({all.Count} in marked.json).";
                }
                await SendAsync(ctx, 200, "text/plain",
                    $"{(body.Agree ? "agreed" : "undone")}: {images.Count} for {slug}. Drops of {slug} in picks.json: {(next.TryGetValue(slug, out var c) ? c.Drop.Count : 0)}.{marks}");
            }
            else if (ctx.Request.HttpMethod == "POST" && path == "/save")
            {
                if (ctx.Request.ContentLength64 > MaxBody) { await SendAsync(ctx, 413, "text/plain", "too big"); return; }
                using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                var body = JsonSerializer.Deserialize<SaveBody>(await reader.ReadToEndAsync(), read);
                var clean = new Dictionary<string, Choices>();
                foreach (var (slug, choices) in body?.Objects ?? [])
                {
                    if (!kept.TryGetValue(slug, out var k) || !dropped.TryGetValue(slug, out var d))
                    { await SendAsync(ctx, 400, "text/plain", $"unknown object {slug}"); return; }
                    var badDrop = (choices.Drop ?? []).FirstOrDefault(p => !k.Contains((p.Source, p.Id)));
                    var badKeep = (choices.Keep ?? []).FirstOrDefault(p => !d.Contains((p.Source, p.Id)));
                    if (badDrop is not null || badKeep is not null)
                    {
                        var bad = badDrop ?? badKeep!;
                        await SendAsync(ctx, 400, "text/plain", $"unknown image {bad.Source} {bad.Id} for {slug}");
                        return;
                    }
                    var c = new Choices((choices.Drop ?? []).Distinct().ToList(), (choices.Keep ?? []).Distinct().ToList());
                    if (!c.IsEmpty) clean[slug] = c;
                }
                var file = new PicksFile(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"), clean);
                await File.WriteAllTextAsync(picksFile, JsonSerializer.Serialize(file, BuildCandidates.Json) + "\n");
                await SendAsync(ctx, 200, "text/plain",
                    $"{clean.Sum(p => p.Value.Drop.Count)} dropped by you, {clean.Sum(p => p.Value.Keep.Count)} brought back");
                Console.WriteLine($"Saved {picksFile}");
            }
            else await SendAsync(ctx, 404, "text/plain", "not found");
        }

        async Task<IReadOnlyList<MarkedImage>> ReadMarkedAsync() =>
            File.Exists(markedFile)
                ? JsonSerializer.Deserialize<MarkedFile>(await File.ReadAllTextAsync(markedFile), read)!.Images
                : [];

        // Kept or dropped by the code: both can be marked. Written in full, so a new run cannot change it. Null: not an image of this object.
        MarkedImage? MarkEntry(string slug, string source, string id)
        {
            var o = candidates.Objects.FirstOrDefault(x => x.Slug == slug);
            var k = o?.Candidates.FirstOrDefault(c => c.Source == source && c.SourceId == id);
            var d = o?.Dropped.FirstOrDefault(c => c.Source == source && c.SourceId == id);
            if (k is null && d is null) return null;
            var (names, text) = AgentRun.PageText(downloads, source, id);
            var now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            return k is not null
                ? new MarkedImage(slug, source, id, k.Title, k.Type, names, k.Credit, k.SourcePage, k.Url, k.ThumbUrl, now) { Description = k.Description }
                : new MarkedImage(slug, source, id, d!.Title, d.Type, names, d.Credit, d.SourcePage, d.Url, d.ThumbUrl, now) { Description = text };
        }

        async Task WriteMarkedAsync(IReadOnlyList<MarkedImage> images)
        {
            await File.WriteAllTextAsync(markedFile,
                JsonSerializer.Serialize(new MarkedFile(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"), images), BuildCandidates.Json) + "\n");
            Console.WriteLine($"Saved {markedFile}");
        }

        async Task<List<string>> MarkedKeysAsync() =>
            (await ReadMarkedAsync()).Select(m => $"{m.Slug}|{m.Source}|{m.SourceId}").ToList();

        async Task<Dictionary<string, ManifestObject>> ReadManifestAsync() =>
            File.Exists(manifestFile)
                ? JsonSerializer.Deserialize<ManifestFile>(await File.ReadAllTextAsync(manifestFile), read)!.Objects
                : new Dictionary<string, ManifestObject>();

        // Per object: the final set now (from the saved choices), and what the official file holds.
        async Task<Dictionary<string, object>> ApprovalAsync()
        {
            var picks = await ReadPicksAsync();
            var approved = await ReadManifestAsync();
            return candidates.Objects.ToDictionary(o => o.Slug, o =>
            {
                var final = Manifest.FinalSet(o, picks.GetValueOrDefault(o.Slug));
                var description = facts[o.Slug].Description;
                approved.TryGetValue(o.Slug, out var a);
                return (object)new
                {
                    FinalCount = final.Images.Count,
                    final.NotSent,
                    ApprovedOn = a?.ApprovedOn,
                    ApprovedCount = a?.Images.Count,
                    Same = a is not null && Manifest.Same(a, final, description),
                    Description = description,
                };
            });
        }

        async Task<Dictionary<string, Choices>> ReadPicksAsync() =>
            File.Exists(picksFile)
                ? JsonSerializer.Deserialize<PicksFile>(await File.ReadAllTextAsync(picksFile), read)!.Objects
                : new Dictionary<string, Choices>();

        // The same prompt the agent builds, so a changed rules file or page text shows as "old rules".
        ModelView ViewFor(string slug, ImageCandidate c, string rules, IReadOnlyList<string> ruleIds)
        {
            var cacheFile = AgentRun.CacheFile(importer, model, slug, c.Source, c.SourceId);
            if (!File.Exists(cacheFile)) return ModelReview.View(null, null, "", ruleIds);
            var cached = JsonSerializer.Deserialize<AgentRun.Cached>(File.ReadAllText(cacheFile), read);
            if (!pageText.TryGetValue((c.Source, c.SourceId), out var text))
                pageText[(c.Source, c.SourceId)] = text = AgentRun.PageText(downloads, c.Source, c.SourceId);
            var obj = facts[slug];
            var prompt = AgentCheck.Prompt(rules, obj.Name ?? slug, obj.Aliases ?? [], c.Source, c.SourceId, c.Title, c.Type,
                text.Names, text.Description, c.Credit);
            return ModelReview.View(cached?.Raw, cached?.PromptSha256, AgentRun.Sha(prompt), ruleIds);
        }
    }

    private static async Task SendAsync(HttpListenerContext ctx, int status, string type, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = type;
        ctx.Response.Headers["Cache-Control"] = "no-store";
        ctx.Response.ContentLength64 = bytes.Length;
        await ctx.Response.OutputStream.WriteAsync(bytes);
        ctx.Response.Close();
    }
}
