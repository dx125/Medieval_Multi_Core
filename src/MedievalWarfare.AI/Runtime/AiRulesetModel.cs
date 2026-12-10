using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using MedievalWarfare.Content.Compiled;

namespace MedievalWarfare.AI.Runtime;

/// <summary>What the AI knows about a compiled ruleset: the engine object classes the scripts name (<c>footman</c>,
/// <c>barrack</c>…) and, per entity type, its class, producers, builders and role. Built once per ruleset; immutable.
/// </summary>
public sealed class AiRulesetModel
{
    private readonly int[] _classOfType;
    private readonly ushort[][] _typesOfClass;
    private readonly ushort[][] _producersOf;
    private readonly ushort[][] _buildersOf;
    private readonly Dictionary<string, int> _classIds = new(StringComparer.Ordinal);
    private readonly bool[] _classIsBuilding;
    private readonly bool[] _isArmy;
    private readonly bool[] _isWorker;
    private readonly bool[] _isMilitary;

    /// <summary>Builds the model.</summary>
    public AiRulesetModel(Ruleset ruleset)
    {
        ArgumentNullException.ThrowIfNull(ruleset);
        Ruleset = ruleset;
        int n = ruleset.EntityTypes.Count;
        _classOfType = new int[n];
        var names = new List<string>();
        var members = new List<List<ushort>>();
        var producers = new List<ushort>[n];
        var builders = new List<ushort>[n];
        _isArmy = new bool[n];
        _isWorker = new bool[n];
        for (int t = 0; t < n; t++)
        {
            producers[t] = [];
            builders[t] = [];
        }

        for (int t = 0; t < n; t++)
        {
            EntityTypeDefinition type = ruleset.EntityTypes[t];
            EntityTraits traits = type.Traits;
            string key = traits.ClassKey.ToLowerInvariant();
            _classOfType[t] = -1;
            if (key.Length > 0 && traits.Category is EntityCategory.Unit or EntityCategory.Building)
            {
                if (!_classIds.TryGetValue(key, out int id))
                {
                    id = names.Count;
                    _classIds[key] = id;
                    names.Add(key);
                    members.Add([]);
                }

                _classOfType[t] = id;
                members[id].Add((ushort)t);
            }

            _isWorker[t] = traits.Harvester is not null || traits.IsBuilder;
            _isArmy[t] = type.IsMobile && traits.Armament is not null && !_isWorker[t] && traits.Category == EntityCategory.Unit;
            if (traits.Producer is { } producer)
            {
                foreach (ushort produced in producer.Produces)
                {
                    producers[produced].Add((ushort)t);
                }
            }

            foreach (ushort built in traits.Builds)
            {
                builders[built].Add((ushort)t);
            }
        }

        ClassNames = [.. names];
        _typesOfClass = new ushort[names.Count][];
        _classIsBuilding = new bool[names.Count];
        for (int c = 0; c < names.Count; c++)
        {
            _typesOfClass[c] = [.. members[c]];
            _classIsBuilding[c] = ruleset.EntityTypes[members[c][0]].Traits.Category == EntityCategory.Building;
        }

        _producersOf = new ushort[n][];
        _buildersOf = new ushort[n][];
        for (int t = 0; t < n; t++)
        {
            _producersOf[t] = [.. producers[t]];
            _buildersOf[t] = [.. builders[t]];
        }

        // What the war half of the AI makes: units that neither work nor trade, towers, walls, gates and buildings
        // that train only such units.
        _isMilitary = new bool[n];
        for (int t = 0; t < n; t++)
        {
            EntityTraits traits = ruleset.EntityTypes[t].Traits;
            _isMilitary[t] = traits.Category == EntityCategory.Unit && !_isWorker[t] && traits.World.Trader is null;
        }

        for (int t = 0; t < n; t++)
        {
            EntityTraits traits = ruleset.EntityTypes[t].Traits;
            if (traits.Category == EntityCategory.Building)
            {
                bool trainsOnlyTroops = traits.Producer is { Produces.Length: > 0 } p && p.Produces.All(u => _isMilitary[u]);
                _isMilitary[t] = traits.Armament is not null || traits.IsWall || traits.Gate is not null || trainsOnlyTroops;
            }
        }

        ResourceCount = ruleset.ResourceTypes.Count;
    }

    /// <summary>
    /// Whether the war half of the AI makes this type (troops and military buildings); the economy half makes the
    /// rest.
    /// </summary>
    public bool IsMilitary(int typeId) => _isMilitary[typeId];

    /// <summary>The ruleset.</summary>
    public Ruleset Ruleset { get; }

    /// <summary>Class names (lower case), by class id.
    /// </summary>
    public ImmutableArray<string> ClassNames { get; }

    /// <summary>Number of classes.</summary>
    public int ClassCount => ClassNames.Length;

    /// <summary>Number of resource types.</summary>
    public int ResourceCount { get; }

    /// <summary>The class of a type, or -1.</summary>
    public int ClassOf(int typeId) => _classOfType[typeId];

    /// <summary>The types of a class over all civilizations (ascending ids).</summary>
    public ReadOnlySpan<ushort> TypesOf(int classId) => _typesOfClass[classId];

    /// <summary>Whether the class is a building class.</summary>
    public bool IsBuildingClass(int classId) => _classIsBuilding[classId];

    /// <summary>Producer types that train <paramref name="typeId"/>.</summary>
    public ReadOnlySpan<ushort> ProducersOf(int typeId) => _producersOf[typeId];

    /// <summary>Builder types that construct <paramref name="typeId"/>.</summary>
    public ReadOnlySpan<ushort> BuildersOf(int typeId) => _buildersOf[typeId];

    /// <summary>Whether entities of the type fight as soldiers (mobile, armed, neither harvester nor builder).</summary>
    public bool IsArmy(int typeId) => _isArmy[typeId];

    /// <summary>Whether entities of the type harvest or build.</summary>
    public bool IsWorker(int typeId) => _isWorker[typeId];

    /// <summary>The class a plan's name means (case-insensitive), or -1.</summary>
    public int ClassId(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _classIds.TryGetValue(name.ToLowerInvariant(), out int id) ? id : -1;
    }

    /// <summary>The civilization key of a plan's civilization name (case-insensitive).</summary>
    public static string CivilizationKey(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.ToLowerInvariant();
    }

    /// <summary>Whether a type belongs to the civilization (its own types and the common ones: <see cref="Ruleset.CommonCivilization"/> or none).</summary>
    public bool IsOfCivilization(int typeId, string civilizationKey)
    {
        string civ = Ruleset.EntityTypes[typeId].Traits.Civilization;
        return civ.Length == 0 || string.Equals(civ, Ruleset.CommonCivilization, StringComparison.Ordinal) || string.Equals(civ, civilizationKey, StringComparison.Ordinal);
    }
}
