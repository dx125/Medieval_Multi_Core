using System;
using System.Collections.Immutable;

namespace MedievalWarfare.Content.Compiled;

/// <summary>What kind of thing an entity type is (selection, targeting and placement rules differ).</summary>
public enum EntityCategory : byte
{
    /// <summary>Scenery, effects and test objects without gameplay role.</summary>
    Other = 0,

    /// <summary>A unit (peasant, soldier, ship...).</summary>
    Unit = 1,

    /// <summary>A building (castle, house, barracks, field...).</summary>
    Building = 2,

    /// <summary>A resource object (tree, gold or stone rock); never a combat target.</summary>
    Resource = 3,
}

/// <summary>Damage classes of the engine (<c>[damage]</c> sections of the object INIs: 00 sword, 01 arrow, 02
/// cannon).
/// </summary>
public enum DamageClass : byte
{
    /// <summary>Hand-to-hand (00).</summary>
    Sword = 0,

    /// <summary>Arrows and bolts (01).</summary>
    Arrow = 1,

    /// <summary>Siege and cannon (02).</summary>
    Cannon = 2,
}

/// <summary>Trait <c>Armament</c>: how an entity attacks.</summary>
/// <param name="Attack">Damage per hit before defence and bonuses (TSV <c>ATTACK</c>).</param>
/// <param name="RangeUnits">Reach in world units measured from the attacker's edge to the target's edge; 0 = melee (contact).</param>
/// <param name="CooldownMs">Time between two hits.</param>
/// <param name="HitDelayMs">Time from the start of a swing to the hit; at most <paramref name="CooldownMs"/>.</param>
/// <param name="DamageClass">Damage class (holders split damage by class).</param>
/// <param name="AutoAcquire">Whether an idle entity picks targets in sight by itself (workers do not).</param>
public sealed record ArmamentDefinition(int Attack, int RangeUnits, int CooldownMs, int HitDelayMs, DamageClass DamageClass, bool AutoAcquire)
{
    /// <summary>Least reach (edge to edge, world units): closer targets cannot be hit.</summary>
    public int MinRangeUnits { get; init; }

    /// <summary>Most damage of a hit before defence (OBJECTS <c>max_damage</c>, towers;: a hit rolls in [attack, max]); 0 = fixed.</summary>
    public int MaxAttack { get; init; }

    /// <summary>The projectile of a ranged attack (<see cref="Ruleset.Projectiles"/>), or -1 (the hit lands at the hit frame).</summary>
    public int Projectile { get; init; } = -1;

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegative(MinRangeUnits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(MinRangeUnits, Math.Max(RangeUnits, 0));
        ArgumentOutOfRangeException.ThrowIfNegative(MaxAttack);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(MaxAttack, 1_000_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(Projectile, -1);
        ArgumentOutOfRangeException.ThrowIfNegative(Attack);
        ArgumentOutOfRangeException.ThrowIfNegative(RangeUnits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(RangeUnits, 64 * 2048);
        ArgumentOutOfRangeException.ThrowIfLessThan(CooldownMs, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(HitDelayMs);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(HitDelayMs, CooldownMs);
        if (DamageClass > DamageClass.Cannon)
        {
            throw new ArgumentOutOfRangeException(nameof(DamageClass));
        }
    }
}

/// <summary>Trait <c>Harvester</c>: gathers resources from nodes and carries them to a drop-off.</summary>
/// <param name="Capacity">Units carried per trip.</param>
/// <param name="GatherMs">Time to gather one unit, per resource type id; 0 = cannot gather that type.</param>
public sealed record HarvesterDefinition(int Capacity, ImmutableArray<int> GatherMs)
{
    /// <summary>Whether the harvester can gather resource type <paramref name="resource"/>.</summary>
    public bool CanGather(int resource) => (uint)resource < (uint)GatherMs.Length && GatherMs[resource] > 0;

    internal void Validate(int resourceTypes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(Capacity, 1);
        if (GatherMs.IsDefault || GatherMs.Length != resourceTypes)
        {
            throw new ArgumentException($"Harvester needs one gather time per resource type ({resourceTypes}).");
        }

        foreach (int ms in GatherMs)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(ms);
        }
    }
}

/// <summary>Trait <c>Producer</c>: trains units in a queue.</summary>
/// <param name="Produces">Type ids this building trains, ascending.</param>
/// <param name="QueueCapacity">Most different items queued at once; any number of each.</param>
public sealed record ProducerDefinition(ImmutableArray<ushort> Produces, int QueueCapacity)
{
    /// <summary>Most queue entries (different items) the sim stores per building.</summary>
    public const int MaxQueueCapacity = 24;

    /// <summary>Technology ids researched here, ascending.</summary>
    public ImmutableArray<ushort> Researches { get; init; } = [];

    /// <summary>Upgrade ids the entity can buy for itself, ascending.</summary>
    public ImmutableArray<ushort> Upgrades { get; init; } = [];

    /// <summary>Whether the building trains <paramref name="typeId"/>.</summary>
    public bool CanProduce(ushort typeId) => Produces.BinarySearch(typeId) >= 0;

    /// <summary>Whether technology <paramref name="technology"/> is researched here.</summary>
    public bool CanResearch(ushort technology) => !Researches.IsDefault && Researches.BinarySearch(technology) >= 0;

    /// <summary>Whether the entity can buy upgrade <paramref name="upgrade"/>.</summary>
    public bool CanUpgrade(ushort upgrade) => !Upgrades.IsDefault && Upgrades.BinarySearch(upgrade) >= 0;
}

/// <summary>
/// Trait <c>ResourceNode</c>: a tree, rock, field, fish patch, cow (milk) or meat pile holding a resource.
/// Nodes with a footprint are reached at their footprint; footprint-less nodes (fish, meat, cows) at their position.
/// </summary>
/// <param name="Resource">Resource type id.</param>
/// <param name="Amount">Units it holds; <see cref="Unlimited"/> for fields.</param>
public sealed record ResourceNodeDefinition(int Resource, int Amount)
{
    /// <summary><see cref="Amount"/> of a node that never depletes.</summary>
    public const int Unlimited = -1;

    /// <summary>Time to regrow one unit up to <see cref="Amount"/> (cows' milk); 0 = never regrows.</summary>
    public int RegenMs { get; init; }

    /// <summary>Gather time per unit from this node, overriding the harvester's time for the resource; 0 = the harvester's.</summary>
    public int GatherMs { get; init; }

    /// <summary>
    /// Units a harvester carries per trip from this node, overriding the harvester's capacity (before technology
    /// effects); 0 = the harvester's. Cows: 50.
    /// </summary>
    public int CarryLoad { get; init; }

    /// <summary>Whether the node stays when empty (cows wait for their milk to regrow) instead of being removed.</summary>
    public bool KeepWhenEmpty { get; init; }

    /// <summary>How many workers may work the node at once; 0 = any number. Fields: 1.</summary>
    public int MaxWorkers { get; init; }

    /// <summary>
    ///: a load comes after a countdown of this many work cycles at
    /// least (fields: 12), drawn up to <see cref="LoadCyclesMax"/>, each <see cref="CycleMs"/> long; 0 = by the gather time.
    /// </summary>
    public int LoadCyclesMin { get; init; }

    /// <summary>at most this many cycles (fields: 18).</summary>
    public int LoadCyclesMax { get; init; }

    /// <summary>a work cycle (a field: the dig picture, 1196 ms).</summary>
    public int CycleMs { get; init; }

    /// <summary>a node nobody works grows by this share of what it holds (fish patches: 5 %).</summary>
    public int GrowPercent { get; init; }

    /// <summary>every this long (fish patches: 10 s); 0 = never.</summary>
    public int GrowEveryMs { get; init; }

    /// <summary>up to this (fish patches: 2000).</summary>
    public int GrowMax { get; init; }
}

/// <summary>Which workers may deliver to a drop-off (trait <c>DropOff.access</c>; harbors take fish from boats).</summary>
[Flags]
public enum DropOffAccess : byte
{
    /// <summary>Nobody.</summary>
    None = 0,

    /// <summary>Land workers (peasants).</summary>
    Land = 1,

    /// <summary>Ships (fishing boats).</summary>
    Water = 2,
}

/// <summary>Where a building may be placed.</summary>
public enum PlacementKind : byte
{
    /// <summary>Every blocked tile on walkable land (default).</summary>
    Land = 0,

    /// <summary>On land with water next to the footprint (harbors): ships dock at the water side.</summary>
    Coast = 1,

    /// <summary>Across water (bridges): the end tiles on land, the deck over water.</summary>
    Bridge = 2,
}

/// <summary>Trait <c>Capturable</c>: peasants can take the entity over (OBJECTS <c>type = building, capture</c>).</summary>
/// <param name="Instant">Taken over at once when a capturer reaches it (cows under Cow Poaching) instead of by digging.</param>
/// <param name="RequiredTechnology">Technology the capturing player needs (-1 = none).</param>
public sealed record CapturableDefinition(bool Instant, int RequiredTechnology);

/// <summary>Trait <c>InfluenceEmitter</c> (buildings TSV <c>EMIT (own/other)</c>): the building adds
/// <see cref="Own"/> to the capture resistance of its owner's buildings nearby and <see cref="Other"/> (usually
/// negative) to other kingdoms' buildings nearby, fading with distance.
/// </summary>
/// <param name="Own">Influence on its owner's buildings.
/// </param>
/// <param name="Other">Influence on other owners' buildings.
/// </param>
public sealed record InfluenceDefinition(int Own, int Other);

/// <summary>Trait <c>ManaPool</c>.</summary>
/// <param name="Max">Most mana.</param>
/// <param name="RegenPerMinute">Mana regrown per minute of game time.</param>
public sealed record ManaPoolDefinition(int Max, int RegenPerMinute);

/// <summary>Trait <c>Gate</c>: the footprint tiles that open (row-major, same size as the footprint).</summary>
/// <param name="Passage">1 = the tile is the gate's passage (blocked while closed), 0 = a post.</param>
public sealed record GateDefinition(ImmutableArray<byte> Passage)
{
    /// <summary>The passage of the gate turned (row-major over <see cref="EntityTypeDefinition.Turned"/>).</summary>
    public ImmutableArray<byte> TurnedPassage { get; init; } = [];

    /// <summary>The passage as placed, turned or not.</summary>
    public ReadOnlySpan<byte> PassageOf(bool turned) => turned && !TurnedPassage.IsDefaultOrEmpty ? TurnedPassage.AsSpan() : Passage.AsSpan();

    /// <summary>The tiles before the door that its site also needs clear, in each of the four facings: where the
    /// drawbridge comes down. Empty: none.
    /// </summary>
    public ImmutableArray<byte> ApproachTiles { get; init; } = [];

    /// <summary>The tiles before the door in <paramref name="facing"/> (0 to 3).</summary>
    public int ApproachOf(int facing) => (uint)facing < (uint)ApproachTiles.Length ? ApproachTiles[facing] : 0;
}

/// <summary>Trait <c>Decay</c>: a field nobody works withers and disappears, and its farmer grows it back.
/// </summary>
/// <param name="AfterMs">Untended time before the withering starts.
/// </param>
/// <param name="EveryMs">How often a withering field loses <paramref name="Health"/>; at 0 it disappears.
/// </param>
/// <param name="Health">Hit points lost each <paramref name="EveryMs"/>, and won back each <paramref name="GrowMs"/>
/// of work.
/// </param>
/// <param name="GrowMs">The farmer's work that grows a field short of its health by <paramref name="Health"/> (one
/// dig).
/// </param>
public sealed record DecayDefinition(int AfterMs, int EveryMs, int Health, int GrowMs);

/// <summary>
/// The gameplay traits of a compiled entity type. Every array is immutable; ids refer to the
/// owning <see cref="Ruleset"/> (resource type ids, entity type ids). <see cref="None"/> = a type without gameplay
/// (scenery, the movement test types).
/// </summary>
public sealed partial record EntityTraits
{
    /// <summary>No traits.</summary>
    public static EntityTraits None { get; } = new();

    /// <summary>What the type is.</summary>
    public EntityCategory Category { get; init; }

    /// <summary>The engine class name (<c>peon</c>, <c>barrack</c>...), a stable key; empty if none.
    /// </summary>
    public string ClassKey { get; init; } = string.Empty;

    /// <summary>Civilization key (<c>west</c>, <c>east</c>, <c>south</c>, <c>common</c>); empty if none.</summary>
    public string Civilization { get; init; } = string.Empty;

    /// <summary>Cost per resource type id (empty = free).</summary>
    public ImmutableArray<int> Cost { get; init; } = [];

    /// <summary>Training or construction time (TSV <c>TIME</c>, seconds → ms).</summary>
    public int BuildTimeMs { get; init; }

    /// <summary>Sight radius in world units (trait <c>RevealsShroud</c>; also the auto-acquire radius).</summary>
    public int SightUnits { get; init; }

    /// <summary>Defence (TSV <c>DEFENCE</c>; trait <c>Armor</c>).</summary>
    public int Defence { get; init; }

    /// <summary>
    /// Building resistance (buildings TSV <c>RESISTANCE</c>; trait <c>Armor</c>): reduces the damage the building takes
    /// and, later, its capture resistance.
    /// </summary>
    public int Resistance { get; init; }

    /// <summary>How it attacks, or null.</summary>
    public ArmamentDefinition? Armament { get; init; }

    /// <summary>Gathering, or null.</summary>
    public HarvesterDefinition? Harvester { get; init; }

    /// <summary>Building types it can construct (ascending type ids); empty = not a builder.</summary>
    public ImmutableArray<ushort> Builds { get; init; } = [];

    /// <summary>Training, or null.</summary>
    public ProducerDefinition? Producer { get; init; }

    /// <summary>Resource held, or null.</summary>
    public ResourceNodeDefinition? ResourceNode { get; init; }

    /// <summary>Resource types accepted as a drop-off (bit = resource type id); 0 = not a drop-off.</summary>
    public int DropOffMask { get; init; }

    /// <summary>Population the entity uses.</summary>
    public int PopulationCost { get; init; }

    /// <summary>Population room a completed building provides (object INI <c>pop_count</c>).</summary>
    public int PopulationProvided { get; init; }

    /// <summary>Building types the owner must have completed before it can build or train this type (TSV <c>DEPENDS
    /// ON</c>).
    /// </summary>
    public ImmutableArray<ushort> RequiredTypes { get; init; } = [];

    /// <summary>Technology that must be researched first (TSV <c>DEPENDS ON</c>, e.g. <c>tech_halberd</c>); empty = none.</summary>
    public string RequiredTechnology { get; init; } = string.Empty;

    /// <summary>
    /// Prerequisites by civilization of the actor (builder or producer; <c>TECHTREE &lt;civ&gt;</c> and the TSV
    /// <c>DEPENDS ON</c>), in addition to <see cref="RequiredTypes"/>.
    /// </summary>
    public ImmutableArray<RequirementSet> Requirements { get; init; } = [];

    /// <summary>Mana the caster pays to summon the type.</summary>
    public int ManaCost { get; init; }

    /// <summary>Mana pool of casters (OBJECTS <c>max_mana</c>), or null.</summary>
    public ManaPoolDefinition? ManaPool { get; init; }

    /// <summary>Who may deliver to the drop-off (<see cref="DropOffMask"/>).</summary>
    public DropOffAccess DropOffAccess { get; init; } = DropOffAccess.Land;

    /// <summary>Whether the builders of a completed building start gathering nearby at once (1.05: storage, lumber mill).</summary>
    public bool AutoGather { get; init; }

    /// <summary>Placement rule of a building.</summary>
    public PlacementKind Placement { get; init; }

    /// <summary>
    /// A <see cref="PlacementKind.Coast"/> building needs water for its ships within this many tiles of its footprint
    ///.
    /// </summary>
    public int CoastReachTiles { get; init; } = 2;

    /// <summary>Capture by peasants, or null.</summary>
    public CapturableDefinition? Capturable { get; init; }

    /// <summary>Whether the type captures (peasants).</summary>
    public bool IsCapturer { get; init; }

    /// <summary>Capture influence (EMIT own/other), or null.</summary>
    public InfluenceDefinition? Influence { get; init; }

    /// <summary>Whether builders can repair the type.</summary>
    public bool IsRepairable { get; init; }

    /// <summary>Whether the type burns while badly damaged.</summary>
    public bool Burnable { get; init; }

    /// <summary>Whether a destroyed entity leaves a ruin decal.</summary>
    public bool LeavesRuin { get; init; }

    /// <summary>
    /// Whether its ruin lasts (<c>RuinOnDeath.lasting</c>): walls and gates leave rubble that stays on the ground for the
    /// rest of the match.
    /// </summary>
    public bool RuinLasts { get; init; }

    /// <summary>
    /// Whether the type is a kingdom's seat (trait <c>Seat</c>; base: the castle): the "destroy the castles" victory
    /// defeats a kingdom that has none left. A mod names its own seats in data.
    /// </summary>
    public bool IsSeat { get; init; }

    /// <summary>
    /// Whether the type does not keep its kingdom in the game (trait <c>Minor</c>; base: caravans, fishing boats and the
    /// training dummy). Walls, gates, bridges and fields never do either.
    /// </summary>
    public bool IsMinor { get; init; }

    /// <summary>
    /// Whether the type is a kingdom's starting worker (trait <c>StartingWorker</c>; base: the peasant): map builders
    /// place it next to the seat (<see cref="Ruleset.StartingWorkerTypeId"/>). A mod names its own in data.
    /// </summary>
    public bool IsStartingWorker { get; init; }

    /// <summary>Whether the type is a wall segment that can be placed by dragging a line.</summary>
    public bool IsWall { get; init; }

    /// <summary>Gate passage, or null.</summary>
    public GateDefinition? Gate { get; init; }

    /// <summary>Whether the type is a bridge: its deck makes water passable for land units.</summary>
    public bool IsBridge { get; init; }

    /// <summary>Whether deleting it needs Shift + Delete.</summary>
    public bool ProtectedDelete { get; init; }

    /// <summary>
    /// Whether units walk over the footprint (fields: their farmer works on them). Nothing can be built on it, and it
    /// blocks nobody's way.
    /// </summary>
    public bool WalkableFootprint { get; init; }

    /// <summary>
    /// Trait <c>ReadyAtOnce</c>: the structure is placed finished,
    /// at full health, with no site to build (a field: the peasants that placed it farm it at once).
    /// </summary>
    public bool ReadyAtOnce { get; init; }

    /// <summary>Neglect decay (fields), or null.</summary>
    public DecayDefinition? Decay { get; init; }

    /// <summary>Type spawned where the entity dies (a cow's meat), or -1.</summary>
    public int SpawnOnDeath { get; init; } = -1;

    /// <summary>
    /// The meat a living animal grows and leaves as <see cref="SpawnOnDeath"/> items when it dies, or null for a
    /// single spawn.
    /// </summary>
    public MeatDefinition? Meat { get; init; }

    /// <summary>Lifetime of the entity (meat rots), 0 = unlimited.</summary>
    public int LifetimeMs { get; init; }

    /// <summary>World traits (trade, tavern, claims, animals, detection).</summary>
    public WorldTraits World { get; init; } = WorldTraits.None;

    /// <summary>Whether the type is a builder.</summary>
    public bool IsBuilder => !Builds.IsDefaultOrEmpty;

    /// <summary>Whether the type can construct <paramref name="typeId"/>.</summary>
    public bool CanBuild(ushort typeId) => IsBuilder && Builds.BinarySearch(typeId) >= 0;

    /// <summary>Whether the type accepts resource <paramref name="resource"/> as a drop-off.</summary>
    public bool AcceptsDropOff(int resource) => (uint)resource < 32 && (DropOffMask & (1 << resource)) != 0;
}

/// <summary>
/// Meat an animal grows: <paramref name="Start"/> when it
/// appears, <paramref name="PerSecond"/> more each second it can act, up to <paramref name="Max"/>; when it dies it leaves
/// items of at most <paramref name="Piece"/> each.
/// </summary>
/// <param name="Start">Meat at the start (300).</param>
/// <param name="PerSecond">Meat grown each second (2).</param>
/// <param name="Max">Most meat (600).</param>
/// <param name="Piece">Most meat of one item left (100).</param>
public sealed record MeatDefinition(int Start, int PerSecond, int Max, int Piece);
