using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using MedievalWarfare.Content.Compiled;

namespace MedievalWarfare.Content.Rules;

/// <summary>Reads the <c>gameplay:</c> section (ruleset-wide constants and the compile-time conversion factors).</summary>
internal sealed class GameplayReader
{
    private static readonly string[] KnownFields =
    [
        "groupMoveSpeed", "movement", "populationLimit", "startingResources", "defaultStartingResources", "minimumDamage",
        "interactionReachPx", "structureReachPx", "interactionTouchPx", "meleeReachPx", "acquireIntervalMs", "autoChaseLeashPercent", "nodeSearchRadiusTiles", "constructionRefundPercent", "dismantleRefundPercent", "dismantleBaseMs", "dismantleMaxMs", "dismantleMsPerHealth",
        "productionRefundPercent", "queueCapacity", "speedPixelsPerSecondPerPoint", "attackCycleMs", "hitDelayPercent",
        "researchRefundPercent", "captureCycleMs", "captureStep", "resistancePulseMs", "resistancePulseStep",
        "repairTimePercent", "wallContinueRadiusTiles", "maxWallSegments",
        "gateWatchTiles", "manaRegenPerMinute", "gateOrderHoldMs", "gateChangeIntervalMs", "maxGateChangesPerTick",
        "repairCostPercent", "repairerFalloffPercent", "idleWorkAfterMs", "idleCopyAfterMs", "idleWorkRadiusTiles", "disguiseMasteryMs",
        "repairBlowMs", "unmaskReachFreshPercent", "unmaskReachFullPercent",
    ];

    private readonly RulesetCompiler.SectionSet _settings;
    private readonly List<string> _resources;

    public GameplayReader(RulesetCompiler.SectionSet settings, List<string> resources)
    {
        _settings = settings;
        _resources = resources;
        if (settings.Mapping("gameplay") is { } map)
        {
            foreach (KeyValuePair<string, YamlNode> f in map.Entries)
            {
                if (Array.IndexOf(KnownFields, f.Key) < 0)
                {
                    throw new RulesException(settings.FieldSource("gameplay", f.Key), f.Value.Line, $"gameplay.{f.Key}: unknown setting");
                }
            }
        }
    }

    /// <summary><c>SPEED</c> point → px/s.
    /// </summary>
    public int SpeedPixelsPerSecondPerPoint => Positive("speedPixelsPerSecondPerPoint", 12);

    /// <summary>Attack cycle at <c>RATE</c> 1; the cooldown is this divided by RATE.</summary>
    public int AttackCycleMs => Positive("attackCycleMs", 6000);

    /// <summary>Hit frame as a share of the cooldown.</summary>
    public int HitDelayPercent => Range("hitDelayPercent", 50, 0, 100);

    /// <summary>Default production queue length.</summary>
    public int QueueCapacity => Range("queueCapacity", ProducerDefinition.MaxQueueCapacity, 1, ProducerDefinition.MaxQueueCapacity);

    /// <summary>Default mana regeneration of a <c>ManaPool</c> without its own.</summary>
    public int ManaRegenPerMinute => Range("manaRegenPerMinute", 0, 0, 1_000_000);

    public GameplaySettings Build(RuleTables? ruleTables, RulesetCompiler.SectionSet settings)
    {
        GameplaySettings d = GameplaySettings.Default;
        GroupMoveSpeed group = (settings.Scalar("gameplay", "groupMoveSpeed") ?? "slowest") switch
        {
            "slowest" => GroupMoveSpeed.Slowest,
            "own" => GroupMoveSpeed.Own,
            { } other => throw Error("groupMoveSpeed", $"'{other}' is not slowest/own"),
        };

        MovementModel movement = (settings.Scalar("gameplay", "movement") ?? "continuous") switch
        {
            "continuous" => MovementModel.Continuous,
            "cells" => MovementModel.Cells,
            { } other => throw Error("movement", $"'{other}' is not cells/continuous"),
        };

        (ImmutableArray<StartingResources> levels, int defaultLevel) = StartingLevels(ruleTables, settings);
        return d with
        {
            GroupMoveSpeed = group,
            Movement = movement,
            PopulationLimit = Range("populationLimit", d.PopulationLimit, 0, 100_000),
            StartingResources = levels,
            DefaultStartingResources = defaultLevel,
            MinimumDamage = Range("minimumDamage", d.MinimumDamage, 0, 1_000_000),
            InteractionReachUnits = Range("interactionReachPx", d.InteractionReachUnits / 64, 0, 256) * 64,
            StructureReachUnits = Range("structureReachPx", d.StructureReachUnits / 64, 0, 256) * 64,
            InteractionTouchUnits = Range("interactionTouchPx", d.InteractionTouchUnits / 64, 0, 256) * 64,
            MeleeReachUnits = Range("meleeReachPx", d.MeleeReachUnits / 64, 0, 256) * 64,
            AcquireIntervalMs = Range("acquireIntervalMs", d.AcquireIntervalMs, 1, 60_000),
            AutoChaseLeashPercent = Range("autoChaseLeashPercent", d.AutoChaseLeashPercent, 100, 10_000),
            NodeSearchRadiusTiles = Range("nodeSearchRadiusTiles", d.NodeSearchRadiusTiles, 0, 64),
            ConstructionRefundBasisPoints = Range("constructionRefundPercent", d.ConstructionRefundBasisPoints / 100, 0, 100) * 100,
            DismantleRefundBasisPoints = Range("dismantleRefundPercent", d.DismantleRefundBasisPoints / 100, 0, 100) * 100,
            DismantleBaseMs = Range("dismantleBaseMs", d.DismantleBaseMs, 1, 600_000),
            DismantleMaxMs = Range("dismantleMaxMs", d.DismantleMaxMs, 1, 600_000),
            DismantleMsPerHealth = Range("dismantleMsPerHealth", d.DismantleMsPerHealth, 0, 1_000),
            ProductionRefundBasisPoints = Range("productionRefundPercent", d.ProductionRefundBasisPoints / 100, 0, 100) * 100,
            ResearchRefundBasisPoints = Range("researchRefundPercent", d.ResearchRefundBasisPoints / 100, 0, 100) * 100,
            CaptureCycleMs = Range("captureCycleMs", d.CaptureCycleMs, 1, 600_000),
            CaptureStep = Range("captureStep", d.CaptureStep, 1, 1_000_000),
            ResistancePulseMs = Range("resistancePulseMs", d.ResistancePulseMs, 1, 600_000),
            ResistancePulseStep = Range("resistancePulseStep", d.ResistancePulseStep, 0, 1_000_000),
            RepairTimeBasisPoints = Range("repairTimePercent", d.RepairTimeBasisPoints / 100, 1, 10_000) * 100,
            WallContinueRadiusTiles = Range("wallContinueRadiusTiles", d.WallContinueRadiusTiles, 0, 64),
            MaxWallSegments = Range("maxWallSegments", d.MaxWallSegments, 1, 256),
            IdleWorkAfterMs = Range("idleWorkAfterMs", d.IdleWorkAfterMs, 0, 3_600_000),
            IdleCopyAfterMs = Range("idleCopyAfterMs", d.IdleCopyAfterMs, 0, 3_600_000),
            IdleWorkRadiusTiles = Range("idleWorkRadiusTiles", d.IdleWorkRadiusTiles, 0, 64),
            GateWatchTiles = Range("gateWatchTiles", d.GateWatchTiles, 0, 16),
            GateOrderHoldMs = Range("gateOrderHoldMs", d.GateOrderHoldMs, 0, 12_000),
            GateChangeIntervalMs = Range("gateChangeIntervalMs", d.GateChangeIntervalMs, 0, 600_000),
            MaxGateChangesPerTick = Range("maxGateChangesPerTick", d.MaxGateChangesPerTick, 1, 4096),
            RepairCostBasisPoints = Range("repairCostPercent", d.RepairCostBasisPoints / 100, 0, 1000) * 100,
            RepairerFalloffBasisPoints = Range("repairerFalloffPercent", d.RepairerFalloffBasisPoints / 100, 0, 100) * 100,
            DisguiseMasteryMs = Range("disguiseMasteryMs", d.DisguiseMasteryMs, 1, 3_600_000),
            RepairBlowMs = Range("repairBlowMs", d.RepairBlowMs, 1, 60_000),
            UnmaskReachFreshTilePercent = Range("unmaskReachFreshPercent", d.UnmaskReachFreshTilePercent, 0, 6_400),
            UnmaskReachFullTilePercent = Range("unmaskReachFullPercent", d.UnmaskReachFullTilePercent, 0, 6_400),
        };
    }

    private (ImmutableArray<StartingResources> Levels, int Default) StartingLevels(RuleTables? ruleTables, RulesetCompiler.SectionSet settings)
    {
        YamlNode? node = settings.Field("gameplay", "startingResources");
        if (node is null)
        {
            return ([], 0);
        }

        string source = settings.FieldSource("gameplay", "startingResources");
        var levels = ImmutableArray.CreateBuilder<StartingResources>();
        if (node is YamlScalar { Value: "tables" })
        {
            // the resources table [Low]/[Medium]/[High]: the lobby's STARTING RESOURCES.
            YamlMapping map = settings.Field("tables", "startingResources") is { } m
                ? RulesetCompiler.Map(m, settings.FieldSource("tables", "startingResources"), "tables.startingResources")
                : throw new RulesException(source, node.Line, "gameplay.startingResources: tables needs tables.startingResources");
            if (ruleTables is null || !ruleTables.Has("resources"))
            {
                throw new RulesException(source, node.Line, "gameplay.startingResources: the resources table is not in the tables");
            }

            IniTable res = ruleTables.Ini("resources");
            foreach (KeyValuePair<string, YamlNode> level in map.Entries)
            {
                string sectionName = RulesetCompiler.Str(level.Value, source, $"tables.startingResources.{level.Key}");
                IniSection section = res.Section(sectionName) ?? throw new RulesException("tables:resources", 0, $"no section [{sectionName}]");
                int[] amounts = new int[_resources.Count];
                for (int r = 0; r < amounts.Length; r++)
                {
                    string? text = section.Get(_resources[r]);
                    amounts[r] = text is null ? 0 : RulesetCompiler.Int(new YamlScalar(text, false), "tables:resources", $"[{sectionName}] {_resources[r]}");
                }

                levels.Add(new StartingResources(level.Key, [.. amounts]));
            }
        }
        else
        {
            foreach (KeyValuePair<string, YamlNode> level in RulesetCompiler.Map(node, source, "gameplay.startingResources").Entries)
            {
                int[] amounts = new int[_resources.Count];
                foreach (KeyValuePair<string, YamlNode> a in RulesetCompiler.Map(level.Value, source, $"gameplay.startingResources.{level.Key}").Entries)
                {
                    int r = _resources.IndexOf(a.Key);
                    if (r < 0)
                    {
                        throw new RulesException(source, a.Value.Line, $"gameplay.startingResources.{level.Key}: unknown resource '{a.Key}'");
                    }

                    amounts[r] = RulesetCompiler.Int(a.Value, source, $"gameplay.startingResources.{level.Key}.{a.Key}");
                }

                levels.Add(new StartingResources(level.Key, [.. amounts]));
            }
        }

        int index = 0;
        if (settings.Scalar("gameplay", "defaultStartingResources") is { } wanted)
        {
            index = -1;
            for (int i = 0; i < levels.Count; i++)
            {
                if (levels[i].Key == wanted)
                {
                    index = i;
                }
            }

            if (index < 0)
            {
                throw Error("defaultStartingResources", $"no starting-resource level '{wanted}'");
            }
        }

        return (levels.ToImmutable(), index);
    }

    private int Positive(string field, int fallback) => Range(field, fallback, 1, int.MaxValue);

    private int Range(string field, int fallback, int min, int max)
    {
        int value = _settings.Int("gameplay", field) ?? fallback;
        return value < min || value > max ? throw Error(field, $"{value} is outside {min}..{max}") : value;
    }

    private RulesException Error(string field, string message)
        => new(_settings.FieldSource("gameplay", field), _settings.Field("gameplay", field)?.Line ?? 0, $"gameplay.{field}: {message}");
}
