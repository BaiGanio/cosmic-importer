using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using BGAPI.Cosmic.Importer.Rules;
using Microsoft.Data.Sqlite;

namespace BGAPI.Cosmic.Importer.Store;

/// <summary>
/// data/cosmic.db: the human decisions in one SQLite file (not in git). Picks (drop / keep), images marked
/// "other object", and the approved set (the official set that send reads). One write changes only its own rows.
/// Backup: docs/decisions.jsonl (in git), one line per row, no timestamps of the export itself, so a diff shows only
/// real changes. A new, empty database loads that file by itself.
/// </summary>
public sealed class Db : IDisposable
{
    public const int Version = 1;
    private readonly SqliteConnection _c;

    public static string FileIn(string importer) => Path.Combine(importer, "data", "cosmic.db");
    public static string ExportIn(string importer) => Path.Combine(importer, "docs", "decisions.jsonl");

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS pick (
            slug TEXT NOT NULL, source TEXT NOT NULL, source_id TEXT NOT NULL,
            choice TEXT NOT NULL CHECK (choice IN ('drop', 'keep')),
            PRIMARY KEY (slug, source, source_id)) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS marked (
            slug TEXT NOT NULL, source TEXT NOT NULL, source_id TEXT NOT NULL, json TEXT NOT NULL,
            UNIQUE (slug, source, source_id));
        CREATE TABLE IF NOT EXISTS approval (
            slug TEXT NOT NULL PRIMARY KEY, approved_on TEXT NOT NULL, description TEXT) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS approved_image (
            slug TEXT NOT NULL REFERENCES approval (slug) ON DELETE CASCADE, position INTEGER NOT NULL, json TEXT NOT NULL,
            PRIMARY KEY (slug, position)) WITHOUT ROWID;
        """;

    private static readonly JsonSerializerOptions Line = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>A connection string: "Data Source=:memory:" for tests.</summary>
    public Db(string connectionString)
    {
        _c = new SqliteConnection(connectionString);
        _c.Open();
        Exec("PRAGMA foreign_keys = ON;");
        Exec(Schema);
    }

    /// <summary>Opens data/cosmic.db. A new file loads docs/decisions.jsonl, when it exists.</summary>
    public static Db Open(string importer)
    {
        var file = FileIn(importer);
        var isNew = !File.Exists(file);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var db = new Db($"Data Source={file}");
        db.Exec("PRAGMA journal_mode = WAL;");
        var export = ExportIn(importer);
        if (isNew && File.Exists(export))
        {
            db.Load(File.ReadLines(export));
            Console.WriteLine($"New database {file}: loaded {export}");
        }
        return db;
    }

    // ---- picks

    public Dictionary<string, ReviewServer.Choices> Picks()
    {
        var all = new Dictionary<string, ReviewServer.Choices>(StringComparer.Ordinal);
        using var cmd = Cmd("SELECT slug, source, source_id, choice FROM pick ORDER BY slug, source, source_id");
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            if (!all.TryGetValue(r.GetString(0), out var c)) all[r.GetString(0)] = c = new([], []);
            (r.GetString(3) == "drop" ? c.Drop : c.Keep).Add(new(r.GetString(1), r.GetString(2)));
        }
        return all;
    }

    /// <summary>The choices of one object. Null or empty: it has none.</summary>
    public void SetPicks(string slug, ReviewServer.Choices? choices) => InTx(() => WritePicks(slug, choices));

    /// <summary>All choices at once (the Save of the code filter page sends all objects).</summary>
    public void ReplacePicks(IReadOnlyDictionary<string, ReviewServer.Choices> picks) => InTx(() =>
    {
        Exec("DELETE FROM pick");
        foreach (var (slug, c) in picks) WritePicks(slug, c);
    });

    private void WritePicks(string slug, ReviewServer.Choices? c)
    {
        Exec("DELETE FROM pick WHERE slug = $s", ("$s", slug));
        foreach (var p in (c?.Drop ?? []).Distinct()) InsertPick(slug, p, "drop");
        foreach (var p in (c?.Keep ?? []).Distinct()) InsertPick(slug, p, "keep");
    }

    private void InsertPick(string slug, ReviewServer.Pick p, string choice) =>
        Exec("INSERT OR REPLACE INTO pick VALUES ($s, $src, $id, $c)", ("$s", slug), ("$src", p.Source), ("$id", p.Id), ("$c", choice));

    // ---- marked "other object"

    /// <summary>Oldest first. A mark again keeps its place.</summary>
    public List<MarkedImage> Marked()
    {
        using var cmd = Cmd("SELECT json FROM marked ORDER BY rowid");
        using var r = cmd.ExecuteReader();
        var all = new List<MarkedImage>();
        while (r.Read()) all.Add(JsonSerializer.Deserialize<MarkedImage>(r.GetString(0), Line)!);
        return all;
    }

    public int MarkedCount() => Convert.ToInt32(Scalar("SELECT count(*) FROM marked"));

    /// <summary>
    /// You mark (entry: add the tag "you"; your entry replaces the saved fields) or unmark (null: take the tag "you" out).
    /// A row with no tag left goes. Tags set by build-candidates stay.
    /// </summary>
    public void SetMarked(string slug, string source, string sourceId, MarkedImage? entry) =>
        InTx(() => SetTag(slug, source, sourceId, Rules.Marked.You, entry is null ? null : entry with { Tags = new Dictionary<string, string>() }, Rules.Marked.YouReason));

    /// <summary>
    /// A rule of build-candidates (tag) for some objects: the tag goes from every row of these objects, then each entry
    /// gets it, with its reason (entry.Tags[tag]). A row that is there already keeps its fields and its date. Other objects stay.
    /// </summary>
    public void SetTagged(string tag, IEnumerable<string> slugs, IReadOnlyList<MarkedImage> entries) => InTx(() =>
    {
        foreach (var slug in slugs.Distinct())
            foreach (var m in MarkedOf(slug).Where(m => m.Tags.ContainsKey(tag)))
                SetTag(m.Slug, m.Source, m.SourceId, tag, null, null);
        foreach (var e in entries)
            SetTag(e.Slug, e.Source, e.SourceId, tag, e, e.Tags.GetValueOrDefault(tag) ?? tag);
    });

    private void SetTag(string slug, string source, string sourceId, string tag, MarkedImage? entry, string? reason)
    {
        var old = MarkedOne(slug, source, sourceId);
        var tags = new SortedDictionary<string, string>(old?.Tags.ToDictionary() ?? [], StringComparer.Ordinal);
        if (entry is null)
        {
            if (old is null || !tags.Remove(tag)) return;
            if (tags.Count == 0) { Exec("DELETE FROM marked WHERE slug = $s AND source = $src AND source_id = $id", ("$s", slug), ("$src", source), ("$id", sourceId)); return; }
            PutMarked(old with { Tags = tags });
            return;
        }
        tags[tag] = reason ?? tag;
        PutMarked((tag == Rules.Marked.You || old is null ? entry : old) with { Tags = tags });
    }

    private List<MarkedImage> MarkedOf(string slug)
    {
        using var cmd = Cmd("SELECT json FROM marked WHERE slug = $s ORDER BY rowid", ("$s", slug));
        using var r = cmd.ExecuteReader();
        var all = new List<MarkedImage>();
        while (r.Read()) all.Add(JsonSerializer.Deserialize<MarkedImage>(r.GetString(0), Line)!);
        return all;
    }

    private MarkedImage? MarkedOne(string slug, string source, string sourceId)
    {
        using var cmd = Cmd("SELECT json FROM marked WHERE slug = $s AND source = $src AND source_id = $id", ("$s", slug), ("$src", source), ("$id", sourceId));
        return cmd.ExecuteScalar() is string json ? JsonSerializer.Deserialize<MarkedImage>(json, Line) : null;
    }

    /// <summary>Add, or replace the row of the same image of the same object (it keeps its place).</summary>
    private void PutMarked(MarkedImage m) =>
        Exec("""
            INSERT INTO marked (slug, source, source_id, json) VALUES ($s, $src, $id, $j)
            ON CONFLICT (slug, source, source_id) DO UPDATE SET json = excluded.json
            """, ("$s", m.Slug), ("$src", m.Source), ("$id", m.SourceId), ("$j", JsonSerializer.Serialize(m, Line)));

    // ---- the approved set (the official set)

    public Dictionary<string, ManifestObject> Approvals()
    {
        var images = new Dictionary<string, List<ManifestImage>>(StringComparer.Ordinal);
        using (var cmd = Cmd("SELECT slug, json FROM approved_image ORDER BY slug, position"))
        using (var r = cmd.ExecuteReader())
            while (r.Read())
            {
                if (!images.TryGetValue(r.GetString(0), out var list)) images[r.GetString(0)] = list = [];
                list.Add(JsonSerializer.Deserialize<ManifestImage>(r.GetString(1), Line)!);
            }
        var all = new Dictionary<string, ManifestObject>(StringComparer.Ordinal);
        using (var cmd = Cmd("SELECT slug, approved_on, description FROM approval ORDER BY slug"))
        using (var r = cmd.ExecuteReader())
            while (r.Read())
                all[r.GetString(0)] = new ManifestObject(r.GetString(1), images.GetValueOrDefault(r.GetString(0)) ?? [])
                    { Description = r.IsDBNull(2) ? null : r.GetString(2) };
        return all;
    }

    /// <summary>Approve (write the final set of one object, in full) or unapprove (entry null). The other objects stay.</summary>
    public void SetApproval(string slug, ManifestObject? entry) => InTx(() =>
    {
        Exec("DELETE FROM approval WHERE slug = $s", ("$s", slug));
        if (entry is null) return;
        Exec("INSERT INTO approval VALUES ($s, $on, $d)", ("$s", slug), ("$on", entry.ApprovedOn), ("$d", entry.Description));
        for (var i = 0; i < entry.Images.Count; i++)
            Exec("INSERT INTO approved_image VALUES ($s, $p, $j)", ("$s", slug), ("$p", i), ("$j", JsonSerializer.Serialize(entry.Images[i], Line)));
    });

    // ---- backup: docs/decisions.jsonl

    /// <summary>One JSON line per row: version, then picks, marks, approvals, approved images; each sorted.</summary>
    public IEnumerable<string> ExportLines()
    {
        yield return LineOf("version", new JsonObject { ["version"] = Version });
        foreach (var (slug, c) in Picks())
        {
            foreach (var p in c.Drop) yield return LineOf("pick", new JsonObject { ["slug"] = slug, ["source"] = p.Source, ["sourceId"] = p.Id, ["choice"] = "drop" });
            foreach (var p in c.Keep) yield return LineOf("pick", new JsonObject { ["slug"] = slug, ["source"] = p.Source, ["sourceId"] = p.Id, ["choice"] = "keep" });
        }
        foreach (var m in Marked()) yield return LineOf("marked", JsonSerializer.SerializeToNode(m, Line)!.AsObject());
        var approvals = Approvals();
        foreach (var (slug, a) in approvals)
        {
            var o = new JsonObject { ["slug"] = slug, ["approvedOn"] = a.ApprovedOn };
            if (a.Description is not null) o["description"] = a.Description;
            yield return LineOf("approval", o);
        }
        foreach (var (slug, a) in approvals)
            for (var i = 0; i < a.Images.Count; i++)
            {
                var o = JsonSerializer.SerializeToNode(a.Images[i], Line)!.AsObject();
                o.Insert(0, "position", i);
                o.Insert(0, "slug", slug);
                yield return LineOf("approvedImage", o);
            }
    }

    /// <summary>Writes docs/decisions.jsonl. Returns the number of lines.</summary>
    public int Export(string file)
    {
        var lines = ExportLines().ToList();
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file + ".part", string.Join("\n", lines) + "\n");
        File.Move(file + ".part", file, overwrite: true);
        return lines.Count;
    }

    /// <summary>Loads an export into this database. The database must hold no decisions yet.</summary>
    public void Load(IEnumerable<string> lines) => InTx(() =>
    {
        if (Convert.ToInt64(Scalar("SELECT (SELECT count(*) FROM pick) + (SELECT count(*) FROM marked) + (SELECT count(*) FROM approval)")) > 0)
            throw new InvalidOperationException("The database holds decisions already: not loaded.");
        var images = new List<(string Slug, int Position, ManifestImage Image)>();
        foreach (var (line, n) in lines.Select((l, i) => (l, i + 1)).Where(x => x.l.Length > 0))
        {
            var o = JsonNode.Parse(line)!.AsObject();
            string S(string k) => o[k]?.GetValue<string>() ?? throw new InvalidDataException($"line {n}: no {k}");
            switch (S("kind"))
            {
                case "version":
                    if (o["version"]!.GetValue<int>() != Version) throw new InvalidDataException($"line {n}: version {o["version"]}, this code reads {Version}");
                    break;
                case "pick": InsertPick(S("slug"), new(S("source"), S("sourceId")), S("choice")); break;
                case "marked":
                    PutMarked(o.Deserialize<MarkedImage>(Line)!);
                    break;
                case "approval":
                    Exec("INSERT INTO approval VALUES ($s, $on, $d)", ("$s", S("slug")), ("$on", S("approvedOn")), ("$d", o["description"]?.GetValue<string>()));
                    break;
                case "approvedImage": images.Add((S("slug"), o["position"]!.GetValue<int>(), o.Deserialize<ManifestImage>(Line)!)); break;
                default: throw new InvalidDataException($"line {n}: unknown kind {S("kind")}");
            }
        }
        foreach (var (slug, position, image) in images)
            Exec("INSERT INTO approved_image VALUES ($s, $p, $j)", ("$s", slug), ("$p", position), ("$j", JsonSerializer.Serialize(image, Line)));
    });

    private static string LineOf(string kind, JsonObject o)
    {
        o.Insert(0, "kind", kind);
        return o.ToJsonString(Line);
    }

    // ---- SQL helpers

    private SqliteTransaction? _tx;

    private void InTx(Action work)
    {
        if (_tx is not null) { work(); return; }
        using var tx = _c.BeginTransaction();
        _tx = tx;
        try { work(); tx.Commit(); }
        finally { _tx = null; }
    }

    private SqliteCommand Cmd(string sql, params (string Name, object? Value)[] args)
    {
        var cmd = _c.CreateCommand();
        cmd.CommandText = sql;
        cmd.Transaction = _tx;
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    private void Exec(string sql, params (string, object?)[] args) { using var cmd = Cmd(sql, args); cmd.ExecuteNonQuery(); }

    private object? Scalar(string sql) { using var cmd = Cmd(sql); return cmd.ExecuteScalar(); }

    public void Dispose() => _c.Dispose();
}
