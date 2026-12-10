using System;
using System.IO;
using System.Linq;
using MedievalWarfare.AI.Runtime;
using MedievalWarfare.AI.Scenarios;
using MedievalWarfare.Core.Serialization;
using MedievalWarfare.Sim;
using MedievalWarfare.Sim.Commands;
using Xunit;

namespace MedievalWarfare.AI.Tests;

/// <summary>Regressions of the PR #20 review: state and attach are strict.</summary>
public class AiReviewRegressionTests
{
    private static AiSkirmishScenario Scenario(AiProgram p, AiOptions? ai = null, int players = 2)
        => new(AiFixtures.Base, p, new AiSkirmishOptions { Players = players, MapSize = 96, TreesPerPlayer = 40, Ai = ai ?? AiOptions.Default });

    [Fact]
    public void A_rejected_attach_leaves_the_simulation_untouched()
    {
        using AiSkirmishScenario s = Scenario(AiFixtures.Skirmish);
        for (int t = 0; t < 50; t++)
        {
            s.RunTick();
        }

        byte[] snapshot = s.Simulation.CaptureSnapshot();
        using Simulation restored = Simulation.Restore(snapshot, AiFixtures.Base, s.Map);
        var players = AiSkirmishScenario.PlayerSettings(AiFixtures.Skirmish, s.Options).Select(x => x.Slot == 1 ? x with { Difficulty = AiDifficulty.Easy } : x).ToList();
        Assert.Throws<InvalidDataException>(() => AiSystem.Attach(restored, players, s.Options.Ai));
        Assert.True(restored.World.Extensions.HasPending(AiSystem.ExtensionKey));
        restored.Systems.Seal();
        Assert.DoesNotContain(restored.Systems.Ordered, x => x is AiSystem);
    }

    [Fact]
    public void A_restore_with_other_ai_options_is_rejected()
    {
        using AiSkirmishScenario s = Scenario(AiFixtures.Skirmish);
        for (int t = 0; t < 30; t++)
        {
            s.RunTick();
        }

        byte[] snapshot = s.Simulation.CaptureSnapshot();
        foreach (AiOptions other in new[]
        {
            new AiOptions { ThinkIntervalTicks = 7 },
            new AiOptions { MaxCommandsPerRun = 3 },
            new AiOptions { Military = new Executors.MilitaryOptions { FirstWaveSize = 11 } },
            new AiOptions { Economy = new Executors.EconomyOptions { SurplusStock = 900 } },
        })
        {
            using Simulation restored = Simulation.Restore(snapshot, AiFixtures.Base, s.Map);
            Assert.Throws<InvalidDataException>(() => AiSystem.Attach(restored, AiSkirmishScenario.PlayerSettings(AiFixtures.Skirmish, s.Options), other));
        }
    }

    [Fact]
    public void Bits_beyond_the_flag_count_are_rejected()
    {
        using AiSkirmishScenario s = Scenario(AiFixtures.Plan(p => p.Rule(r => r.SetFlag("A"))));
        var writer = new BinaryBufferWriter();
        s.Ai.WriteTo(writer);
        byte[] state = writer.ToArray();

        // Header: version (1), options fingerprint (8), player count (1); player: version, slot, program hash (8),
        // difficulty, civilization string (length + 4), flags byte, then the flag bit set (length 1, one word).
        int flagsWord = 1 + 8 + 1 + 1 + 1 + 8 + 1 + 5 + 1 + 1;
        Assert.Equal(1, state[flagsWord - 1]);
        state[flagsWord + 7] = 0x80; // bit 63, beyond the single flag
        Assert.Throws<InvalidDataException>(() => s.Ai.ReadFrom(state));
    }

    [Fact]
    public void A_goal_repeated_by_many_rules_is_worked_on_like_one()
    {
        // Duplicates are skipped per class and run, so 1,000 copies of a goal that can never be placed cost what one
        // costs: the commands are identical. (Passes complete in one tick here, so both runs see the same goals.)
        var options = new AiOptions { InstructionBudgetPerTick = 1_000_000 };
        static void Goals(AiProgramBuilder p)
        {
            p.Rule(r => r.Have("house", 99));
            p.Rule(r => r.Have("peon", 30));
            p.Rule(r => r.Have("wood", 500));
        }

        AiProgram one = AiFixtures.Plan(Goals);
        AiProgram many = AiFixtures.Plan(p =>
        {
            for (int i = 0; i < 1000; i++)
            {
                Goals(p);
            }
        });
        ulong Commands(AiProgram p)
        {
            using var s = new AiSkirmishScenario(AiFixtures.Base, p, new AiSkirmishOptions { Players = 1, MapSize = 40, TreesPerPlayer = 400, Ai = options });
            var hash = new MedievalWarfare.Core.Hashing.StateHasher();
            var wire = new BinaryBufferWriter();
            for (int t = 0; t < 1500; t++)
            {
                s.RunTick();
                wire.Clear();
                CommandCodec.WriteBatch(wire, s.Ai.LastCommands);
                hash.Add(wire.WrittenSpan);
            }

            Assert.True(s.Ai.Issued(0) > 10);
            return hash.GetCurrentHash();
        }

        Assert.Equal(Commands(one), Commands(many));
    }
}
