using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.Vfs;

namespace MedievalWarfare.Content.Rules;

/// <summary>An INI section of an imported table: name and entries in order.</summary>
internal sealed record IniSection(string? Name, IReadOnlyList<KeyValuePair<string?, string>> Entries)
{
    /// <summary>The first value of <paramref name="key"/> (case-insensitive), or null.</summary>
    public string? Get(string key)
    {
        foreach (KeyValuePair<string?, string> e in Entries)
        {
            if (e.Key is not null && string.Equals(e.Key.Trim(), key, StringComparison.OrdinalIgnoreCase))
            {
                return e.Value.Trim();
            }
        }

        return null;
    }
}

/// <summary>An imported INI table.</summary>
internal sealed record IniTable(string Path, IReadOnlyList<IniSection> Sections)
{
    /// <summary>The first section named <paramref name="name"/> (case-insensitive), or null.</summary>
    public IniSection? Section(string name)
    {
        foreach (IniSection s in Sections)
        {
            if (s.Name is not null && string.Equals(s.Name.Trim(), name, StringComparison.OrdinalIgnoreCase))
            {
                return s;
            }
        }

        return null;
    }
}

/// <summary>An imported TSV table (cells trimmed; blank separator rows dropped).</summary>
internal sealed record TsvTable(string Path, IReadOnlyList<string> Header, IReadOnlyList<IReadOnlyList<string>> Rows);

/// <summary>A footprint grid of a sprite's <c>.DAT</c>.</summary>
internal sealed record TableFootprint(int Width, int Height, IReadOnlyList<int> Grid);

/// <summary>Read access to the engine tables as the importer stores them in the base package:
/// <c>tables/&lt;source&gt;.json</c> for INI/TSV files (as data, order and duplicates kept), the sprite index
/// (<c>manifests/sprite-index.json</c>, every the <c>images</c> table entry with its properties) and the DAT footprints
/// (<c>manifests/footprints.json</c>). Lookups by name are case-insensitive, like the engine.
/// </summary>
internal sealed class RuleTables
{
    /// <summary>Package folder of the imported tables.</summary>
    public const string TablesRoot = "tables/";

    private readonly VirtualFileSystem _vfs;

    // Lookup only, never iterated (MWD004).
    private readonly Dictionary<string, IniTable> _iniCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IniTable> _objectsByClass = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _sprites = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TableFootprint> _footprints = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(string Set, string Name, string Image, string Box, int Points)> _scenery = [];

    private RuleTables(VirtualFileSystem vfs)
    {
        _vfs = vfs;
    }

    /// <summary>Whether the VFS holds imported tables.
    /// </summary>
    public static bool Available(VirtualFileSystem vfs)
    {
        ArgumentNullException.ThrowIfNull(vfs);
        return vfs.Enumerate(TablesRoot.TrimEnd('/')).Count > 0;
    }

    /// <summary>Indexes the object INIs, the sprite index and the footprints.</summary>
    public static RuleTables Load(VirtualFileSystem vfs)
    {
        ArgumentNullException.ThrowIfNull(vfs);
        var tables = new RuleTables(vfs);
        foreach (string path in vfs.Enumerate(TablesRoot + "objects"))
        {
            if (!path.EndsWith(".json", StringComparison.Ordinal) || path.IndexOf('/', (TablesRoot + "objects/").Length) >= 0)
            {
                continue;
            }

            IniTable ini = tables.ReadIni(path);
            string? cls = ini.Section("general")?.Get("class");
            if (!string.IsNullOrEmpty(cls))
            {
                tables._objectsByClass.TryAdd(cls, ini); // the first file in path order wins for duplicate classes
            }
        }

        try
        {
            tables.LoadManifests(vfs);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or IndexOutOfRangeException)
        {
            throw new RulesException("tables:manifests", 0, "malformed sprite index or footprints: " + ex.Message);
        }

        return tables;
    }

    private void LoadManifests(VirtualFileSystem vfs)
    {
        RuleTables tables = this;
        if (vfs.Exists("manifests/sprite-index.json"))
        {
            using JsonDocument doc = JsonDocument.Parse(vfs.ReadAllBytes("manifests/sprite-index.json"));
            foreach (JsonElement entry in doc.RootElement.EnumerateArray())
            {
                string? name = entry.GetProperty("name").GetString();
                if (name is not null && SceneryOf(entry, name) is { } scenery)
                {
                    tables._scenery.Add(scenery);
                }

                if (name is null || tables._sprites.ContainsKey(name))
                {
                    continue;
                }

                var properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (entry.TryGetProperty("image", out JsonElement image) && image.GetString() is { } imagePath)
                {
                    properties["image"] = imagePath;
                }

                if (entry.TryGetProperty("properties", out JsonElement props))
                {
                    foreach (JsonProperty p in props.EnumerateObject())
                    {
                        if (p.Value.ValueKind == JsonValueKind.Array && p.Value.GetArrayLength() > 0)
                        {
                            properties[p.Name] = p.Value[0].GetString() ?? string.Empty;
                        }
                    }
                }

                tables._sprites.Add(name, properties);
            }
        }

        if (vfs.Exists("manifests/footprints.json"))
        {
            using JsonDocument doc = JsonDocument.Parse(vfs.ReadAllBytes("manifests/footprints.json"));
            foreach (JsonElement entry in doc.RootElement.EnumerateArray())
            {
                string? source = entry.GetProperty("source").GetString();
                int w = entry.GetProperty("gridWidth").GetInt32();
                int h = entry.GetProperty("gridHeight").GetInt32();
                var grid = new List<int>();
                foreach (JsonElement cell in entry.GetProperty("grid").EnumerateArray())
                {
                    grid.Add(cell.GetInt32());
                }

                if (source is not null && w > 0 && h > 0 && w <= 64 && h <= 64 && grid.Count == w * h)
                {
                    tables._footprints.TryAdd(source, new TableFootprint(w, h, grid));
                }
            }
        }
    }

    // A decoration picture of a terrain set's the images table that may close cells: a ground object (go_) or a ruin (gr_), not
    // a shadow or colour companion, with an object box.
    private static (string Set, string Name, string Image, string Box, int Points)? SceneryOf(JsonElement entry, string name)
    {
        const string Prefix = "images/terrain/", Suffix = ".scenery";
        if (!entry.TryGetProperty("ini", out JsonElement iniElement) || iniElement.GetString() is not { } ini
            || !ini.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) || !ini.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase)
            || !(name.StartsWith("go_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("gr_", StringComparison.OrdinalIgnoreCase))
            || name.EndsWith("_s", StringComparison.OrdinalIgnoreCase) || name.EndsWith("_shadow", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith("_c", StringComparison.OrdinalIgnoreCase)
            || !entry.TryGetProperty("image", out JsonElement image) || image.GetString() is not { Length: > 0 } imagePath
            || !entry.TryGetProperty("properties", out JsonElement props) || !props.TryGetProperty("object", out JsonElement box)
            || box.ValueKind != JsonValueKind.Array || box.GetArrayLength() == 0 || box[0].GetString() is not { } boxText)
        {
            return null;
        }

        int points = props.TryGetProperty("ruinpoints", out JsonElement rp) && rp.ValueKind == JsonValueKind.Array && rp.GetArrayLength() > 0
            && int.TryParse(rp[0].GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int p) ? p : 0;
        return (ini[Prefix.Length..^Suffix.Length].ToLowerInvariant(), name, imagePath, boxText, points);
    }

    /// <summary>The cells the decoration pictures of the terrain sets cover: the <c>object</c> box in whole tiles,
    /// and per cell whether it stays free: the picture's <c>.dat</c> grid (bit 2) read row by row at the box's width,
    /// as the engine reads it; a picture without a grid closes every cell.
    /// </summary>
    public IReadOnlyList<SceneryShape> SceneryShapes()
    {
        var shapes = new List<SceneryShape>(_scenery.Count);
        foreach ((string set, string name, string image, string boxText, _) in _scenery)
        {
            string[] parts = boxText.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length != 4 || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int bw)
                || !int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int bh))
            {
                continue;
            }

            int w = Math.Clamp(bw / 32, 1, 64), h = Math.Clamp(bh / 32, 1, 64);
            TableFootprint? grid = Footprint("images/" + ContentPath.ChangeExtension(ContentPath.Normalize(image), ".footprint"));
            var free = new bool[w * h];
            for (int i = 0; i < free.Length; i++)
            {
                // Cells past the grid's bytes are taken as closed.
                free[i] = grid is not null && i < grid.Grid.Count && (grid.Grid[i] & 2) != 0;
            }

            shapes.Add(new SceneryShape(set, name, w, h, [.. free]));
        }

        return shapes;
    }

    /// <summary>
    /// The ruins of the terrain sets: the <c>gr_</c> pictures with their <c>ruinpoints</c>, each name
    /// once (the first set's in manifest order), with their cells as <see cref="SceneryShapes"/> gives them.
    /// </summary>
    public IReadOnlyList<(string Name, int Points, SceneryShape Shape)> Ruins()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ruins = new List<(string, int, SceneryShape)>();
        IReadOnlyList<SceneryShape> shapes = SceneryShapes();
        foreach ((string set, string name, _, _, int points) in _scenery)
        {
            if (!name.StartsWith("gr_", StringComparison.OrdinalIgnoreCase) || !seen.Add(name))
            {
                continue;
            }

            foreach (SceneryShape shape in shapes)
            {
                if (shape.Set == set && string.Equals(shape.Image, name, StringComparison.OrdinalIgnoreCase))
                {
                    ruins.Add((name, points, shape));
                    break;
                }
            }
        }

        return ruins;
    }

    /// <summary>The object INI whose <c>[general] class</c> is <paramref name="cls"/>, or null.</summary>
    public IniTable? ObjectOf(string cls) => _objectsByClass.TryGetValue(cls, out IniTable? ini) ? ini : null;

    /// <summary>The properties of the the <c>images</c> table entry <paramref name="name"/> (first value per key, plus <c>image</c>), or null.</summary>
    public IReadOnlyDictionary<string, string>? Sprite(string name) => _sprites.TryGetValue(name, out IReadOnlyDictionary<string, string>? p) ? p : null;

    /// <summary>The DAT footprint grid stored for <paramref name="datSource"/> (e.g. <c>images/building/west barrack.dat</c>), or null.</summary>
    public TableFootprint? Footprint(string datSource) => _footprints.TryGetValue(datSource, out TableFootprint? f) ? f : null;

    /// <summary>Whether a table exists (<paramref name="source"/> like <c>resources</c>).</summary>
    public bool Has(string source) => _vfs.Exists("tables/" + source + ".json");

    /// <summary>Reads an INI table by its source path (<c>resources</c>).</summary>
    /// <exception cref="RulesException">The table is missing or malformed.</exception>
    public IniTable Ini(string source) => ReadIni("tables/" + source + ".json");

    /// <summary>Reads a TSV table by its source path (<c>west-units</c>).</summary>
    /// <exception cref="RulesException">The table is missing or malformed.</exception>
    public TsvTable Tsv(string source)
    {
        string path = "tables/" + source + ".json";
        if (!_vfs.Exists(path))
        {
            throw new RulesException("tables:" + source, 0, "table not found");
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(_vfs.ReadAllBytes(path));
            var header = new List<string>();
            foreach (JsonElement cell in doc.RootElement.GetProperty("header").EnumerateArray())
            {
                header.Add((cell.GetString() ?? string.Empty).Trim());
            }

            var rows = new List<IReadOnlyList<string>>();
            foreach (JsonElement row in doc.RootElement.GetProperty("rows").EnumerateArray())
            {
                var cells = new List<string>();
                bool blank = true;
                foreach (JsonElement cell in row.EnumerateArray())
                {
                    string text = (cell.GetString() ?? string.Empty).Trim();
                    blank &= text.Length == 0;
                    cells.Add(text);
                }

                if (!blank)
                {
                    rows.Add(cells);
                }
            }

            return new TsvTable(source, header, rows);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or IndexOutOfRangeException)
        {
            throw new RulesException("tables:" + source, 0, "malformed table: " + ex.Message);
        }
    }

    private IniTable ReadIni(string path)
    {
        if (_iniCache.TryGetValue(path, out IniTable? cached))
        {
            return cached;
        }

        string source = path.StartsWith("tables/", StringComparison.Ordinal) && path.EndsWith(".json", StringComparison.Ordinal)
            ? path["tables/".Length..^".json".Length]
            : path;
        if (!_vfs.Exists(path))
        {
            throw new RulesException("tables:" + source, 0, "table not found");
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(_vfs.ReadAllBytes(path));
            var sections = new List<IniSection>();
            foreach (JsonElement section in doc.RootElement.GetProperty("sections").EnumerateArray())
            {
                JsonElement nameElement = section.GetProperty("name");
                string? name = nameElement.ValueKind == JsonValueKind.Null ? null : nameElement.GetString();
                var entries = new List<KeyValuePair<string?, string>>();
                foreach (JsonElement entry in section.GetProperty("entries").EnumerateArray())
                {
                    JsonElement key = entry[0];
                    entries.Add(new KeyValuePair<string?, string>(key.ValueKind == JsonValueKind.Null ? null : key.GetString(), entry[1].GetString() ?? string.Empty));
                }

                sections.Add(new IniSection(name, entries));
            }

            var ini = new IniTable(source, sections);
            _iniCache.Add(path, ini);
            return ini;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or IndexOutOfRangeException)
        {
            throw new RulesException("tables:" + source, 0, "malformed table: " + ex.Message);
        }
    }
}
