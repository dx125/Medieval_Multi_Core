using System;
using System.Collections.Generic;
using System.Linq;
using MedievalWarfare.AI.Runtime;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Core.Rng;
using MedievalWarfare.Sim;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Map;
using MedievalWarfare.Sim.Scenarios;
using Xunit;

namespace MedievalWarfare.AI.Tests;

/// <summary>
/// The rule semantics of the interpreter, run inside a real simulation with the executors
/// switched off (map settings "Economy AI" and "War AI" off), so only the plan acts.
/// </summary>
public class AiInterpreterTests
{
    private const int Tile = MapState.UnitsPerTile;

    private sealed class Run : IDisposable
    {
        public Run(Action<AiProgramBuilder> plan, MapData? map = null, AiDifficulty difficulty = AiDifficulty.Normal, string civ = "west", AiOptions? options = null, int populationLimit = 200)
        {
            Program = AiFixtures.Plan(plan);
            Simulation = new Simulation(AiFixtures.Base, map ?? DefaultMap(), new SimulationConfig { PlayerCount = 2, MatchSeed = 11, StartingResources = 1, PopulationLimit = populationLimit });
            Ai = AiSystem.Attach(
                Simulation,
                [new AiPlayerSettings { Slot = 0, Program = Program, Civilization = civ, Difficulty = difficulty, EconomyAi = false, WarAi = false }],
                options ?? new AiOptions { ThinkIntervalTicks = 1 });
        }

        public AiProgram Program { get; }

        public Simulation Simulation { get; }

        public AiSystem Ai { get; }

        public AiPlayerState State => Ai.Players[0];

        public List<string> Chat { get; } = [];

        public Run Ticks(int n)
        {
            var none = new CommandList();
            for (int i = 0; i < n; i++)
            {
                Simulation.Tick(none);
                Chat.AddRange(Ai.LastChat.Select(c => c.Text));
            }

            return this;
        }

        public bool Flag(string name)
        {
            int index = Program.Flags.IndexOf(name.ToLowerInvariant());
            Assert.True(index >= 0, $"no flag {name}");
            return State.IsFlagSet(index);
        }

        public void Dispose() => Simulation.Dispose();
    }

    // Player 0: castle, barracks-free, 4 peons and a footman; player 1: a footman.
    private static MapData DefaultMap(bool barracks = false)
    {
        var objects = new List<MapObject>
        {
            MapObject.AtTile("west.castle", 0, 2, 2),
            Unit("west.peon", 0, 10, 2), Unit("west.peon", 0, 10, 3), Unit("west.peon", 0, 10, 4), Unit("west.peon", 0, 10, 5),
            Unit("west.footman", 0, 11, 6),
            Unit("west.footman", 1, 30, 12),
        };
        if (barracks)
        {
            objects.Add(MapObject.AtTile("west.barrack", 0, 14, 2));
        }

        return ScenarioMaps.WithObjects(ScenarioMaps.Build("t", 40, 20, new byte[40 * 20], []), objects);

        static MapObject Unit(string key, int owner, int tx, int ty) => new(key, (byte)owner, (tx * Tile) + (Tile / 2), (ty * Tile) + (Tile / 2));
    }

    [Fact]
    public void Flag_changes_are_seen_by_later_rules_of_the_same_pass()
    {
        // The reset-then-set idiom: a flag is cleared at the top and set again lower down.
        using Run run = new Run(p => p
            .Rule(r => r.ClearFlag("HasWorker").ClearFlag("Chain"))
            .Rule(r => r.WhenOwn("peon", 2).SetFlag("HasWorker"))
            .Rule(r => r.WhenFlag("HasWorker").SetFlag("Chain"))
            .Rule(r => r.WhenFlag("HasWorker", negated: true).SetFlag("Never"))).Ticks(2);
        Assert.True(run.Flag("HasWorker"));
        Assert.True(run.Flag("chain")); // flags are case-insensitive
        Assert.False(run.Flag("Never"));
    }

    private static void Gated(AiProgramBuilder p)
    {
        p.Block(b =>
        {
            b.Rule(r => r.Critical().WhenOwn("barrack", 1));
            b.Rule(r => r.SetFlag("Inside"));
            b.Block(n => n.Rule(r => r.SetFlag("Nested")));
        });
        p.Rule(r => r.SetFlag("After"));
        p.Block(b =>
        {
            b.Rule(r => r.Critical().WhenOwn("castle", 1));
            b.Block(n =>
            {
                n.Rule(r => r.Critical().WhenOwn("castle", 1, negated: true));
                n.Rule(r => r.SetFlag("InnerGated"));
            });
            b.Rule(r => r.SetFlag("OuterOpen"));
        });
    }

    [Fact]
    public void A_failing_critical_rule_skips_the_rest_of_its_block_only()
    {
        using (Run run = new Run(Gated).Ticks(2))
        {
            Assert.False(run.Flag("Inside"));
            Assert.False(run.Flag("Nested"));
            Assert.True(run.Flag("After"));
            Assert.False(run.Flag("InnerGated"));
            Assert.True(run.Flag("OuterOpen"));
        }

        using (Run run = new Run(Gated, DefaultMap(barracks: true)).Ticks(2))
        {
            Assert.True(run.Flag("Inside"));
            Assert.True(run.Flag("Nested"));
        }
    }

    [Fact]
    public void Forget_disables_named_rules_and_this()
    {
        using Run run = new Run(p => p
            .Rule(r => r.Named("ST").WhenOwn("castle").SetFlag("Seen"))
            .Rule(r => r.WhenFlag("Seen").Forget("ST").ClearFlag("Seen"))
            .Rule(r => r.SetFlag("Once").ForgetThis())
            .Rule(r => r.ClearFlag("Once"))).Ticks(4);
        Assert.True(run.State.IsForgotten(0));
        Assert.True(run.State.IsForgotten(2));
        Assert.False(run.State.IsForgotten(3));
        Assert.False(run.Flag("Seen")); // ST no longer sets it once forgotten
        Assert.False(run.Flag("Once"));
    }

    [Fact]
    public void Say_speaks_when_its_rule_becomes_active()
    {
        using Run run = new Run(p => p
            .Rule(r => r.WhenOwn("castle").Say("I have a castle"))
            .Rule(r => r.WhenTimeAtLeast(2000, negated: true).Say("early"))
            .Rule(r => r.WhenTimeAtLeast(2000).Say("late"))).Ticks(80);
        Assert.Equal(["I have a castle", "early", "late"], run.Chat);
    }

    [Fact]
    public void Percentages_are_shares_of_the_population_limit_and_goals_round_up()
    {
        // Player 0 has 5 units (4 peasants, 1 footman) and a population limit of 20.
        using Run run = new Run(p => p
            .Rule(r => r.WhenOwn("peon", 20, percent: true).SetFlag("P20"))
            .Rule(r => r.WhenOwn("peon", 21, percent: true).SetFlag("P21"))
            .Rule(r => r.WhenOwn("units", 5).WhenOwn("units", 6, negated: true).SetFlag("Five"))
            .Rule(r => r.Have("footman", 12, percent: true)), populationLimit: 20).Ticks(2);
        Assert.True(run.Flag("P20"));
        Assert.False(run.Flag("P21"));
        Assert.True(run.Flag("Five"));
        AiGoal goal = Assert.Single(run.State.Goals); // 12 % of 20 rounds up to 3 footmen
        Assert.Equal((AiGoalKind.Object, 12, true), (goal.Kind, goal.Number, goal.Percent));
        Assert.Equal(3, AiInterpreter.ObjectTarget(12, true, 20));
        Assert.Equal(0, AiInterpreter.ObjectTarget(40, true, 0));
        Assert.Equal(1, AiInterpreter.ObjectTarget(-1, false, 9));
    }

    [Fact]
    public void Met_goals_are_not_collected_and_unmet_ones_are_in_plan_order()
    {
        using Run run = new Run(p => p
            .Rule(r => r.Have("castle"))
            .Rule(r => r.Have("peon", 4))
            .Rule(r => r.Have("peon", 6))
            .Rule(r => r.Have("house", 2))
            .Rule(r => r.Have("gold", 1))
            .Rule(r => r.Have("wood", 99999))).Ticks(2);
        Assert.Equal(["peon", "house", "wood"], run.State.Goals.Select(g => run.Program.Symbols[g.Symbol]));
    }

    [Fact]
    public void Needs_locked_saves_the_unmet_resources_for_the_goals_after_it()
    {
        using Run run = new Run(p => p
            .Rule(r => r.Have("house", 2))
            .Rule(r => r.Have("wood", 99999).Have("gold", 1))
            .Rule(r => r.Have("needs_locked"))
            .Rule(r => r.Have("house", 3))).Ticks(2);
        int wood = AiFixtures.Base.ResourceId("wood");
        AiGoal[] goals = [.. run.State.Goals];
        Assert.Equal(0, goals[0].LockedResources);
        Assert.Equal(1 << wood, goals[^1].LockedResources); // gold is stocked, so only wood is saved
    }

    private static void Conditions(AiProgramBuilder p) => p
        .Rule(r => r.WhenDifficulty("hard").SetFlag("H"))
        .Rule(r => r.WhenDifficulty("easy").SetFlag("E"))
        .Rule(r => r.WhenCivilization("west").SetFlag("Eu"))
        .Rule(r => r.WhenCivilization("east").SetFlag("As"))
        .Rule(r => r.WhenTimeAtLeast(1000).SetFlag("T"))
        .Rule(r => r.WhenEnemyHas("footman", 1).WhenEnemyHas("footman", 2, negated: true).SetFlag("OneEnemy"))
        .Rule(r => r.WhenEnemyHas("peon").SetFlag("EnemyPeon"));

    [Fact]
    public void Difficulty_civilization_time_and_enemy_conditions()
    {
        using (Run run = new Run(Conditions, difficulty: AiDifficulty.Hard).Ticks(10))
        {
            Assert.True(run.Flag("H"));
            Assert.False(run.Flag("E"));
            Assert.True(run.Flag("Eu"));
            Assert.False(run.Flag("As"));
            Assert.False(run.Flag("T"));
            Assert.True(run.Flag("OneEnemy"));
            Assert.False(run.Flag("EnemyPeon"));
            run.Ticks(15);
            Assert.True(run.Flag("T"));
        }

        using (Run eastern = new Run(Conditions, civ: "east").Ticks(2))
        {
            Assert.True(eastern.Flag("As"));
            Assert.False(eastern.Flag("Eu"));
        }
    }

    [Fact]
    public void Random_draws_from_the_players_ai_stream_only()
    {
        static void Plan(AiProgramBuilder p) => p
            .Rule(r => r.WhenChance(50).SetFlag("A"))
            .Rule(r => r.WhenFlag("A", negated: true).WhenChance(50).SetFlag("B"))
            .Rule(r => r.WhenChance(0).SetFlag("Never"))
            .Rule(r => r.WhenChance(100).SetFlag("Always"));
        ulong[] flags = new ulong[2];
        for (int i = 0; i < 2; i++)
        {
            using Run run = new Run(Plan).Ticks(1);
            flags[i] = (run.Flag("A") ? 1UL : 0) | (run.Flag("B") ? 2UL : 0);
            Assert.False(run.Flag("Never"));
            Assert.True(run.Flag("Always"));
            World world = run.Simulation.World;
            Assert.NotEqual(RngStreams.Derive(11, RngStreamKind.Ai, 0).State, world.Rng.Ai(0).State);
            Assert.Equal(RngStreams.Derive(11, RngStreamKind.Ai, 1).State, world.Rng.Ai(1).State);
            Assert.Equal(RngStreams.Derive(11, RngStreamKind.Combat, 0).State, world.Rng.Combat.State);
        }

        Assert.Equal(flags[0], flags[1]);
    }

    [Fact]
    public void A_pass_spans_ticks_when_the_budget_runs_out_and_publishes_goals_at_its_end()
    {
        using Run run = new Run(
            p =>
            {
                for (int i = 0; i < 60; i++)
                {
                    int n = i + 10;
                    p.Rule(r => r.WhenOwn("castle").Have("peon", n));
                }
            },
            options: new AiOptions { InstructionBudgetPerTick = 30, ThinkIntervalTicks = 1000 });
        run.Ticks(3);
        Assert.True(run.State.InPass);
        Assert.Equal(0, run.State.PassCount);
        Assert.Empty(run.State.Goals);
        run.Ticks(10);
        Assert.False(run.State.InPass);
        Assert.Equal(1, run.State.PassCount);
        Assert.Equal(60, run.State.Goals.Count);
    }

    [Fact]
    public void Unknown_names_count_zero_and_their_goals_are_ignored()
    {
        using Run run = new Run(p => p
            .Rule(r => r.WhenOwn("dragonz").SetFlag("D"))
            .Rule(r => r.WhenOwn("dragonz", negated: true).SetFlag("NoD"))
            .Rule(r => r.Have("dragonz", 5))
            .Rule(r => r.WhenOwn("needs_locked").SetFlag("Misused"))).Ticks(2);
        Assert.False(run.Flag("D"));
        Assert.True(run.Flag("NoD"));
        Assert.Empty(run.State.Goals);
        Assert.False(run.Flag("Misused"));
        Assert.Contains(run.Ai.Diagnostics, d => d.Code == AiDiagnosticCode.UnknownName && d.Message.Contains("dragonz", StringComparison.Ordinal));
        Assert.Contains(run.Ai.Diagnostics, d => d.Code == AiDiagnosticCode.MisusedName);
    }

    private sealed class FixedTechnologies(AiTechnologyState state) : IAiTechnologies
    {
        public AiTechnologyState StateOf(World world, byte player, string key, int technologyId) => state;
    }

    private static void Ploughing(AiProgramBuilder p)
    {
        p.Rule(r => r.WhenOwn("tech_ploughing").SetFlag("T"));
        p.Block(b =>
        {
            b.Rule(r => r.Critical().Have("tech_ploughing"));
            b.Rule(r => r.SetFlag("After"));
        });
    }

    [Fact]
    public void Technologies_the_sim_does_not_model_count_as_researched()
    {
        using (Run run = new Run(Ploughing).Ticks(2))
        {
            Assert.True(run.Flag("T"));
            Assert.True(run.Flag("After"));
            Assert.Empty(run.State.Goals);
        }

        using (Run run = new Run(Ploughing, options: new AiOptions { ThinkIntervalTicks = 1, Technologies = new FixedTechnologies(AiTechnologyState.NotResearched) }).Ticks(2))
        {
            Assert.False(run.Flag("T"));
            Assert.False(run.Flag("After"));
            Assert.Equal(AiGoalKind.Technology, Assert.Single(run.State.Goals).Kind);
        }
    }

    [Fact]
    public void A_resign_the_plan_asks_for_is_carried_out()
    {
        using Run run = new Run(p => p.Rule(r => r.WhenOwn("barrack", negated: true).Have("resign").SetFlag("Resigned"))).Ticks(3);
        Assert.True(run.State.ResignRequested);
        Assert.True(run.Flag("Resigned"));
        PlayerFlags flags = run.Simulation.World.Players[0].Flags;
        Assert.True((flags & PlayerFlags.Resigned) != 0, "the kingdom resigned");
        Assert.True((flags & PlayerFlags.Defeated) != 0);
    }

    [Fact]
    public void Executors_off_means_no_commands()
    {
        using Run run = new Run(p => p.Rule(r => r.Have("peon", 9).Have("house", 3))).Ticks(60);
        Assert.Equal(0, run.Ai.Issued(0));
    }
}
