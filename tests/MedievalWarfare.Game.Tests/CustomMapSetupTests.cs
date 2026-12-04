using System;
using System.Collections.Immutable;
using System.Linq;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.Compiled.Scenario;
using MedievalWarfare.Content.Rules;
using MedievalWarfare.Game.Campaigns;
using MedievalWarfare.Game.Session;
using MedievalWarfare.Tests.Scenario;
using Xunit;

namespace MedievalWarfare.Game.Tests;

/// <summary>The setup of a custom map (<c>S_SINGLESETUP</c>): its kingdoms and USE MAP SETTINGS.</summary>
public sealed class CustomMapSetupTests
{
    private static readonly Ruleset Rules = SyntheticContent.CompileRuleset();
    private static readonly string[] Civs = ["west", "south", "east"];

    private static MissionContent Map(int kingdoms = 3, Content.Compiled.Scenario.VictoryCondition victory = Content.Compiled.Scenario.VictoryCondition.Standard, int difficulty = 2)
    {
        var b = new ScenarioBuilder { Width = 64, Height = 48 };
        for (int k = 0; k < kingdoms; k++)
        {
            b.Structure("west.castle", k, 6 + (k * 18), 6);
            b.Unit("west.peon", k, 10 + (k * 18), 14);
        }

        ScenarioData plain = b.Scenario();
        var scenario = new ScenarioData(
            plain.Properties with { Victory = victory, Difficulty = difficulty, NoFog = true },
            plain.ObjectCount, plain.Objects, plain.Kingdoms, plain.Diplomacy, plain.Variables, plain.Events, plain.Actions, plain.Rules, plain.Conversations, plain.Sounds, plain.Music);
        return new MissionContent(b.Map(), scenario);
    }


    [Fact]
    public void Fewer_kingdoms_leave_out_the_last_ones_and_their_objects()
    {
        MissionContent map = Map();
        MatchSetup setup = ScenarioMatch.Setup(map, Rules, custom: new CustomMapSettings { Players = 2 });
        Assert.Equal(ControllerKind.Passive, setup.Players[2].Controller);
        using (var session = new GameSession(setup, Rules))
        {
            session.Step(3); // the match runs without the kingdom left out
            Assert.Single(session.Ai!.Players); // its computer player is not created either
            Sim.World world = session.Simulation.World;
            Assert.Equal(0, Owned(world, 2));
            Assert.Equal(2, Owned(world, 1));
        }

        MatchSetup all = ScenarioMatch.Setup(map, Rules);
        using var full = new GameSession(all, Rules);
        Assert.Equal(2, Owned(full.Simulation.World, 2));
    }

    private static int Owned(Sim.World world, int player)
    {
        int n = 0;
        foreach (Core.Ids.EntityId e in world.MapObjectEntities)
        {
            n += world.Entities.IsAlive(e) && world.Identities.Get(e).Owner == player ? 1 : 0;
        }

        return n;
    }


    [Fact]
    public void A_custom_maps_choices_survive_a_save()
    {
        var chosen = new CustomMapSettings
        {
            Players = 2,
            Victory = Sim.VictoryCondition.TimeLimit,
            TimeLimitMinutes = 90,
            GameType = Sim.GameType.Deathmatch,
            Kingdoms = [new CustomKingdom(0, "east", 4, 1), new CustomKingdom(1, null, 255, 0)],
        };
        var save = new SaveGame(string.Empty, "m", "label", 3, null, [1, 2, 3]) { Kind = SaveKind.CustomMap, Custom = chosen };
        SaveGame back = SaveGame.FromBytes(save.ToBytes());
        Assert.Equal(chosen, back.Custom);

        var plain = new SaveGame(string.Empty, "m", "label", 3, null, [1, 2, 3]) { Kind = SaveKind.CustomMap, Custom = new CustomMapSettings { Difficulty = Difficulty.Hard } };
        Assert.Equal(2, plain.ToBytes()[4]); // a setup without the new choices keeps the version 2 bytes
        Assert.Equal(Difficulty.Hard, SaveGame.FromBytes(plain.ToBytes()).Custom!.Difficulty);
    }
}
