using System;
using System.Collections.Immutable;

namespace MedievalWarfare.Content.Compiled;

/// <summary>How land units move.</summary>
public enum MovementModel : byte
{
    /// <summary>Steered with avoidance and soft pushes.</summary>
    Continuous = 0,

    /// <summary>One to a tile, stepping from tile to tile, waiting for or going round other units.</summary>
    Cells = 1,
}

/// <summary>How fast the members of a group move order travel.</summary>
public enum GroupMoveSpeed : byte
{
    /// <summary>The whole group moves at its slowest member's speed.</summary>
    Slowest = 0,

    /// <summary>Every member moves at its own speed.</summary>
    Own = 1,
}

/// <summary>A named starting-resource level (lobby "STARTING RESOURCES": low / normal / high; the <c>resources</c> table).</summary>
/// <param name="Key">Level key, e.g. <c>low</c>, <c>medium</c>, <c>high</c>.</param>
/// <param name="Amounts">Amount per resource type id.</param>
public sealed record StartingResources(string Key, ImmutableArray<int> Amounts);

/// <summary>Ruleset-wide gameplay constants. Values that are not in the engine data tables
/// are constants of the rules file.
/// </summary>
public sealed record GameplaySettings
{
    /// <summary>Defaults for a ruleset without gameplay rules (the movement test rulesets).</summary>
    public static GameplaySettings Default { get; } = new();

    /// <summary>Group move speed rule.</summary>
    public GroupMoveSpeed GroupMoveSpeed { get; init; } = GroupMoveSpeed.Slowest;

    /// <summary>How land units move: <see cref="MovementModel.Cells"/> one to a tile, stepping from tile to tile as
    /// the engine; <see cref="MovementModel.Continuous"/> steered with soft pushes. Ships and flyers move
    /// continuously in both.
    /// </summary>
    public MovementModel Movement { get; init; } = MovementModel.Continuous;

    /// <summary>Default population limit of a match (lobby "POPULATION LIMIT").</summary>
    public int PopulationLimit { get; init; } = 200;

    /// <summary>Starting-resource levels (empty = players start with nothing).</summary>
    public ImmutableArray<StartingResources> StartingResources { get; init; } = [];

    /// <summary>Index into <see cref="StartingResources"/> used when the lobby does not choose.</summary>
    public int DefaultStartingResources { get; init; }

    /// <summary>Smallest damage of a hit after defence.</summary>
    public int MinimumDamage { get; init; } = 1;

    /// <summary>
    /// How far (world units, edge to edge) a worker or a unit on an errand may be from a target without a footprint (a
    /// cow, a ship, an item, meat, a fish patch) it works on, boards or picks up.
    /// </summary>
    public int InteractionReachUnits { get; init; } = 2048;

    /// <summary>
    /// How far (world units, edge to edge) a unit that has stopped may be from the footprint of a structure it works on,
    /// boards or fights hand to hand: with units one to a tile, the neighbouring tiles only.
    /// </summary>
    public int StructureReachUnits { get; init; } = 2048;

    /// <summary>
    /// The reach (world units, edge to edge) to a structure of a unit still walking to it: it works on, fights or boards
    /// it only once it stands next to it; one that has stopped (arrived, or blocked by others) has
    /// <see cref="StructureReachUnits"/>.
    /// </summary>
    public int InteractionTouchUnits { get; init; } = 768;

    /// <summary>How far (world units, edge to edge) a melee attacker reaches.</summary>
    public int MeleeReachUnits { get; init; } = 512;

    /// <summary>Time between two target scans of an idle armed unit.</summary>
    public int AcquireIntervalMs { get; init; } = 200;

    /// <summary>An auto-acquired target (or one of an attack-move) further than this percent of the attacker's sight
    /// radius is dropped.
    /// </summary>
    public int AutoChaseLeashPercent { get; init; } = 200;

    /// <summary>Radius in tiles in which a worker looks for another node of the same resource when its node is gone.</summary>
    public int NodeSearchRadiusTiles { get; init; } = 12;

    /// <summary>Share of the cost refunded when a construction site is cancelled (basis points).</summary>
    public int ConstructionRefundBasisPoints { get; init; } = 10_000;

    /// <summary>The share of a building's cost given back when it is taken down.</summary>
    public int DismantleRefundBasisPoints { get; init; } = 7_500;

    /// <summary>The shortest taking down.</summary>
    public int DismantleBaseMs { get; init; } = 5_000;

    /// <summary>The longest taking down.</summary>
    public int DismantleMaxMs { get; init; } = 10_000;

    /// <summary>Milliseconds a hit point of the building adds to its taking down.</summary>
    public int DismantleMsPerHealth { get; init; } = 1;

    /// <summary>Share of the cost refunded when a queued unit is cancelled (basis points).</summary>
    public int ProductionRefundBasisPoints { get; init; } = 10_000;

    /// <summary>Share of the cost refunded when a queued research or upgrade is cancelled (basis points).</summary>
    public int ResearchRefundBasisPoints { get; init; } = 10_000;

    /// <summary>
    ///: a capturing peasant's cycle, its capture picture's time (the
    /// three peasants' <c>*_peon_capture</c> and <c>e_peon_dig</c>: 1196 ms).
    /// </summary>
    public int CaptureCycleMs { get; init; } = 1_196;

    /// <summary>what a cycle takes from a building's resistance, or gives back to a friendly one.</summary>
    public int CaptureStep { get; init; } = 5;

    /// <summary>how often a building's resistance moves toward its target.</summary>
    public int ResistancePulseMs { get; init; } = 2_000;

    /// <summary>how far it moves at each pulse.</summary>
    public int ResistancePulseStep { get; init; } = 10;

    /// <summary>A full repair by one peasant takes this share of the build time.</summary>
    public int RepairTimeBasisPoints { get; init; } = 10_000;

    /// <summary>Radius in tiles in which a builder looks for the next unfinished segment of the wall it built.</summary>
    public int WallContinueRadiusTiles { get; init; } = 6;

    /// <summary>Most segments one dragged wall may place.</summary>
    public int MaxWallSegments { get; init; } = 64;

    /// <summary>How long a peasant stands idle before it finds work by itself.</summary>
    public int IdleWorkAfterMs { get; init; } = 10_000;

    /// <summary>
    ///: idle this long, a peasant of a kingdom a person plays takes up
    /// the work of the nearest of its kingdom's peasants within twice its sight.
    /// </summary>
    public int IdleCopyAfterMs { get; init; } = 30_000;

    /// <summary>Radius in tiles in which an idle peasant looks for work.</summary>
    public int IdleWorkRadiusTiles { get; init; } = 12;

    /// <summary>
    /// An automatic gate closes while a land unit of a kingdom not allied to its own is within this many tiles of its door,
    /// and stands open otherwise.
    /// </summary>
    public int GateWatchTiles { get; init; } = 4;

    /// <summary>After an order to open or close it, an automatic gate leaves its own rule alone this long.</summary>
    public int GateOrderHoldMs { get; init; } = 10_000;

    /// <summary>Least time between two state changes of one gate (orders earlier are rejected).</summary>
    public int GateChangeIntervalMs { get; init; } = 1000;

    /// <summary>Most gate state changes applied per tick (the rest wait: bounded navigation work).</summary>
    public int MaxGateChangesPerTick { get; init; } = 4;

    /// <summary>A full repair (0 → max) costs this share of the effective construction cost, charged pro rata.</summary>
    public int RepairCostBasisPoints { get; init; } = 5_000;

    /// <summary>
    /// Each further repairer on one entity adds this many basis points less than the one before: with 2,500 the
    /// first four add 100%, 75%, 50%, 25% and more add nothing.
    /// </summary>
    public int RepairerFalloffBasisPoints { get; init; } = 2_500;

    /// <summary>
    /// Repairers work in blows, one every this many ms each. A blow restores
    /// max × blow / (build time × <see cref="RepairTimeBasisPoints"/>), rounded down, at least 1.
    /// </summary>
    public int RepairBlowMs { get; init; } = 1_250;

    /// <summary>How long a spy keeps one look until its disguise meter is full, 0 → 100. The radius in which another
    /// kingdom's spy unmasks it shrinks as the meter grows.
    /// </summary>
    public int DisguiseMasteryMs { get; init; } = 125_000;

    /// <summary>
    /// How close a spy of the copied kingdom must come, in front of it, to unmask a disguise with an empty meter, in
    /// percent of a tile.
    /// </summary>
    public int UnmaskReachFreshTilePercent { get; init; } = 400;

    /// <summary>The same with a full meter.</summary>
    public int UnmaskReachFullTilePercent { get; init; } = 100;

    /// <summary>The hit points one repairer's blow restores on an entity of <paramref name="maxHealth"/> built in
    /// <paramref name="buildTimeMs"/>: max × blow / (build time × repair time), rounded down, at least 1. The
    /// engine's is max / (4 × TIME).
    /// </summary>
    public int RepairBlowHp(int maxHealth, int buildTimeMs)
        => (int)Math.Max(1L, (long)maxHealth * RepairBlowMs * 10_000 / ((long)Math.Max(buildTimeMs, 1000) * RepairTimeBasisPoints));

    internal void Validate(int resourceTypes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ResearchRefundBasisPoints);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ResearchRefundBasisPoints, 10_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(CaptureCycleMs, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(CaptureStep, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(ResistancePulseMs, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(ResistancePulseStep);
        ArgumentOutOfRangeException.ThrowIfLessThan(RepairTimeBasisPoints, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(RepairTimeBasisPoints, 1_000_000);
        ArgumentOutOfRangeException.ThrowIfNegative(IdleWorkAfterMs);
        ArgumentOutOfRangeException.ThrowIfNegative(IdleCopyAfterMs);
        ArgumentOutOfRangeException.ThrowIfNegative(IdleWorkRadiusTiles);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(IdleWorkRadiusTiles, 64);
        ArgumentOutOfRangeException.ThrowIfNegative(WallContinueRadiusTiles);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(WallContinueRadiusTiles, 64);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxWallSegments, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(MaxWallSegments, 256);
        ArgumentOutOfRangeException.ThrowIfNegative(GateWatchTiles);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(GateWatchTiles, 16);
        ArgumentOutOfRangeException.ThrowIfNegative(GateOrderHoldMs);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(GateOrderHoldMs, 12_000);
        ArgumentOutOfRangeException.ThrowIfNegative(GateChangeIntervalMs);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(GateChangeIntervalMs, 600_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxGateChangesPerTick, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(MaxGateChangesPerTick, 4096);
        ArgumentOutOfRangeException.ThrowIfNegative(RepairCostBasisPoints);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(RepairCostBasisPoints, 100_000);
        ArgumentOutOfRangeException.ThrowIfNegative(RepairerFalloffBasisPoints);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(RepairerFalloffBasisPoints, 10_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(RepairBlowMs, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(RepairBlowMs, 60_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(DisguiseMasteryMs, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(UnmaskReachFullTilePercent);
        ArgumentOutOfRangeException.ThrowIfLessThan(UnmaskReachFreshTilePercent, UnmaskReachFullTilePercent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(UnmaskReachFreshTilePercent, 6_400);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(DisguiseMasteryMs, 3_600_000);

        if (GroupMoveSpeed > GroupMoveSpeed.Own)
        {
            throw new ArgumentOutOfRangeException(nameof(GroupMoveSpeed));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(PopulationLimit);
        ArgumentOutOfRangeException.ThrowIfNegative(MinimumDamage);
        ArgumentOutOfRangeException.ThrowIfNegative(InteractionReachUnits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(InteractionReachUnits, 8 * 2048);
        ArgumentOutOfRangeException.ThrowIfNegative(StructureReachUnits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(StructureReachUnits, 8 * 2048);
        ArgumentOutOfRangeException.ThrowIfNegative(InteractionTouchUnits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(InteractionTouchUnits, StructureReachUnits);
        ArgumentOutOfRangeException.ThrowIfNegative(MeleeReachUnits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(MeleeReachUnits, 8 * 2048);
        ArgumentOutOfRangeException.ThrowIfLessThan(AcquireIntervalMs, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(AcquireIntervalMs, 60_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(AutoChaseLeashPercent, 100);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(AutoChaseLeashPercent, 10_000);
        ArgumentOutOfRangeException.ThrowIfNegative(NodeSearchRadiusTiles);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(NodeSearchRadiusTiles, 64);
        ArgumentOutOfRangeException.ThrowIfNegative(ConstructionRefundBasisPoints);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ConstructionRefundBasisPoints, 10_000);
        ArgumentOutOfRangeException.ThrowIfNegative(DismantleRefundBasisPoints);
        ArgumentOutOfRangeException.ThrowIfLessThan(DismantleBaseMs, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(DismantleMaxMs, DismantleBaseMs);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(DismantleMaxMs, 600_000);
        ArgumentOutOfRangeException.ThrowIfNegative(DismantleMsPerHealth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(DismantleRefundBasisPoints, 10_000);
        ArgumentOutOfRangeException.ThrowIfNegative(ProductionRefundBasisPoints);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ProductionRefundBasisPoints, 10_000);
        if (StartingResources.IsDefault)
        {
            throw new ArgumentException("Starting resources must not be default.", nameof(StartingResources));
        }

        foreach (StartingResources level in StartingResources)
        {
            ArgumentException.ThrowIfNullOrEmpty(level.Key);
            if (level.Amounts.IsDefault || level.Amounts.Length != resourceTypes)
            {
                throw new ArgumentException($"Starting resources '{level.Key}' need one amount per resource type.", nameof(StartingResources));
            }

            foreach (int amount in level.Amounts)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(amount);
            }
        }

        if (StartingResources.Length > 0)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(DefaultStartingResources);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(DefaultStartingResources, StartingResources.Length);
        }
    }
}
