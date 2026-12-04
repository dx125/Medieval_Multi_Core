using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using MedievalWarfare.Content.Compiled;

namespace MedievalWarfare.Content.MapGen;

/// <summary>What a placed object is for; the catalog maps each role to an entity type.</summary>
public enum MapObjectRole : byte
{
    /// <summary>A kingdom's castle: bound to a ruleset, its seat (trait <c>Seat</c>); else the key template with <c>{civ}</c>.</summary>
    Castle = 0,

    /// <summary>A kingdom's starting peasant: bound to a ruleset, its starting worker (trait <c>StartingWorker</c>); else the key template.</summary>
    Peasant,

    /// <summary>A tree.</summary>
    Tree,

    /// <summary>A gold rock.</summary>
    Gold,

    /// <summary>A stone rock.</summary>
    Stone,

    /// <summary>A fish patch (on water).</summary>
    FishPatch,

    /// <summary>A cow (food).</summary>
    Cow,

    /// <summary>A bear (hostile animal).</summary>
    Bear,

    /// <summary>A magic gateway.</summary>
    Gateway,

    /// <summary>A neutral tower guarding a spot.</summary>
    Tower,

    /// <summary>A neutral house of a guarded town.</summary>
    TownHouse,

    /// <summary>A magic item on the ground.</summary>
    Item,

    /// <summary>A decorative ground object that blocks its tile.</summary>
    GroundObject,

    /// <summary>A decorative ground patch without a footprint.</summary>
    GroundPatch,

    /// <summary>A weapon or shield on the ground.</summary>
    Weapon,

    /// <summary>A spell book on the ground.</summary>
    Book,

    /// <summary>A potion on the ground.</summary>
    Potion,
}

/// <summary>An entity type the generator places for a role.</summary>
/// <param name="KeyTemplate">Ruleset key; <c>{civ}</c> is replaced by the civilization (<c>west.castle</c>).</param>
/// <param name="Width">Footprint width in tiles, 0 for objects without one (units, fish, items, patches).</param>
/// <param name="Height">Footprint height in tiles.</param>
public readonly record struct MapObjectKind(string KeyTemplate, int Width, int Height)
{
    /// <summary>Whether the object blocks the tiles under it.</summary>
    public bool HasFootprint => Width > 0 && Height > 0;

    /// <summary>
    /// Keys per civilization that take the template's place: a catalog bound to a ruleset names each civilization's seat
    /// and starting worker by their traits (code review 2026-10, rules as data), not by <c>&lt;civ&gt;.castle</c>.
    /// </summary>
    public ImmutableSortedDictionary<string, string>? Keys { get; init; }

    /// <summary>The ruleset key for <paramref name="civilization"/>.</summary>
    public string KeyFor(string civilization)
        => Keys is not null && Keys.TryGetValue(civilization, out string? key) ? key : KeyTemplate.Replace("{civ}", civilization, StringComparison.Ordinal);
}

/// <summary>The entity types a random map uses, per <see cref="MapObjectRole"/>. A role without a kind is not placed.
/// <see cref="Base"/> names the <c>base</c> ruleset's keys with fixed footprints, so maps
/// can be generated and hashed without data; <see cref="RestrictTo"/> takes the footprints a compiled
/// ruleset defines and drops the roles it does not.
/// </summary>
public sealed class MapGenCatalog
{
    /// <summary>The number of roles.</summary>
    public const int RoleCount = (int)MapObjectRole.Potion + 1;

    private readonly MapObjectKind?[] _kinds;

    /// <summary>Creates a catalog.</summary>
    /// <param name="civilizations">Civilizations a kingdom may have (non-empty; <c>random</c> picks among them).</param>
    /// <param name="kinds">Kind per role, indexed by <see cref="MapObjectRole"/> (missing or null = not placed).</param>
    /// <param name="startingPeasants">Peasants next to each castle.</param>
    /// <exception cref="ArgumentException">No civilization, or a footprint outside 0…<see cref="EntityTypeDefinition.MaxFootprintTiles"/>.</exception>
    public MapGenCatalog(IReadOnlyList<string> civilizations, IReadOnlyList<MapObjectKind?> kinds, int startingPeasants)
    {
        ArgumentNullException.ThrowIfNull(civilizations);
        ArgumentNullException.ThrowIfNull(kinds);
        ArgumentOutOfRangeException.ThrowIfNegative(startingPeasants);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(startingPeasants, 50);
        if (civilizations.Count == 0)
        {
            throw new ArgumentException("A catalog needs at least one civilization.", nameof(civilizations));
        }

        Civilizations = [.. civilizations];
        _kinds = new MapObjectKind?[RoleCount];
        for (int i = 0; i < Math.Min(kinds.Count, RoleCount); i++)
        {
            if (kinds[i] is { } k)
            {
                if (string.IsNullOrEmpty(k.KeyTemplate) || (uint)k.Width > EntityTypeDefinition.MaxFootprintTiles || (uint)k.Height > EntityTypeDefinition.MaxFootprintTiles)
                {
                    throw new ArgumentException($"Invalid kind for role {(MapObjectRole)i}.", nameof(kinds));
                }

                _kinds[i] = k;
            }
        }

        StartingPeasants = startingPeasants;
    }

    /// <summary>The <c>base</c> ruleset's types. Footprints are fixed; five starting peasants.
    /// </summary>
    public static MapGenCatalog Base { get; } = new(
        ["west", "south", "east"], // the base ruleset's order; bound to a ruleset, its own list replaces it
        [
            new MapObjectKind("{civ}.castle", 5, 5),
            new MapObjectKind("{civ}.peon", 0, 0),
            new MapObjectKind("common.tree", 1, 1),
            new MapObjectKind("common.res_gold", 2, 2),
            new MapObjectKind("common.res_stone", 2, 2),
            new MapObjectKind("common.fishpatch", 0, 0),
            null, //: random maps place no cows
            new MapObjectKind("common.bear", 0, 0),
            new MapObjectKind("common.portal", 3, 3),
            new MapObjectKind("common.tower_stone", 2, 2),
            new MapObjectKind("west.house", 2, 2),
            new MapObjectKind("common.item", 0, 0),
            new MapObjectKind("common.ground_object", 1, 1),
            new MapObjectKind("common.ground_patch", 0, 0),
            new MapObjectKind("common.item_plusplus", 0, 0),
            new MapObjectKind("common.item_magic", 0, 0),
            new MapObjectKind("common.item_health", 0, 0),
        ],
        startingPeasants: 5);

    /// <summary>Civilizations a kingdom may have.</summary>
    public ImmutableArray<string> Civilizations { get; }

    /// <summary>Peasants placed next to each castle.</summary>
    public int StartingPeasants { get; }

    /// <summary>The kind placed for <paramref name="role"/>, or null when the role is not placed.</summary>
    public MapObjectKind? Kind(MapObjectRole role) => (uint)role < RoleCount ? _kinds[(int)role] : null;

    /// <summary>
    /// This catalog for <paramref name="ruleset"/>: civilizations with a castle and a peasant, roles whose type exists
    /// (for every kept civilization), footprints from the ruleset's types. The castle is the civilization's seat and the
    /// peasant its starting worker (<see cref="Ruleset.SeatTypeId"/>, <see cref="Ruleset.StartingWorkerTypeId"/>); a
    /// ruleset without those traits falls back to the key templates.
    /// </summary>
    /// <exception cref="ArgumentException">No civilization has both a castle and a peasant type in the ruleset.</exception>
    public MapGenCatalog RestrictTo(Ruleset ruleset)
    {
        ArgumentNullException.ThrowIfNull(ruleset);
        // The ruleset's playable civilizations in its order; the catalog's list for a
        // ruleset that lists none.
        IEnumerable<string> candidates = ruleset.Civilizations.Count > 0 ? ruleset.Civilizations.Where(ruleset.IsPlayableCivilization) : Civilizations;
        var civs = new List<string>();
        foreach (string civ in candidates)
        {
            if (Exists(ruleset, MapObjectRole.Castle, civ) && Exists(ruleset, MapObjectRole.Peasant, civ))
            {
                civs.Add(civ);
            }
        }

        if (civs.Count == 0)
        {
            throw new ArgumentException($"Ruleset '{ruleset.Name}' defines no castle and peasant of any catalog civilization.", nameof(ruleset));
        }

        var kinds = new MapObjectKind?[RoleCount];
        for (int r = 0; r < RoleCount; r++)
        {
            if (_kinds[r] is not { } kind)
            {
                continue;
            }

            int width = 0, height = 0;
            bool all = true;
            var keys = ImmutableSortedDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
            foreach (string civ in civs)
            {
                int id = TypeOf(ruleset, (MapObjectRole)r, civ);
                if (id < 0)
                {
                    all = false;
                    break;
                }

                if ((MapObjectRole)r is MapObjectRole.Castle or MapObjectRole.Peasant)
                {
                    keys[civ] = ruleset.EntityTypes[id].Key;
                }

                // One footprint per role for every civilization: the envelope (widest × tallest) covers each of them.
                EntityTypeDefinition t = ruleset.EntityTypes[id];
                width = Math.Max(width, t.FootprintWidth);
                height = Math.Max(height, t.FootprintHeight);
            }

            if (all)
            {
                kinds[r] = kind with { Width = width, Height = height, Keys = keys.Count > 0 ? keys.ToImmutable() : null };
            }
        }

        return new MapGenCatalog(civs, kinds, StartingPeasants);
    }

    private bool Exists(Ruleset ruleset, MapObjectRole role, string civ) => TypeOf(ruleset, role, civ) >= 0;

    // The type the role places for civ: the seat or the starting worker when the ruleset marks one, else the template's key.
    private int TypeOf(Ruleset ruleset, MapObjectRole role, string civ)
    {
        if (Kind(role) is not { } kind)
        {
            return -1;
        }

        int marked = role switch
        {
            MapObjectRole.Castle => ruleset.SeatTypeId(civ),
            MapObjectRole.Peasant => ruleset.StartingWorkerTypeId(civ),
            _ => -1,
        };
        return marked >= 0 ? marked : ruleset.EntityTypeId(kind.KeyFor(civ));
    }
}
