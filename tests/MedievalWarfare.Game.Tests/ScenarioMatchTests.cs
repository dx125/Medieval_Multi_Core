using System.Linq;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.Compiled.Scenario;
using MedievalWarfare.Content.Rules;
using MedievalWarfare.Game.Campaigns;
using MedievalWarfare.Game.Session;
using MedievalWarfare.Tests.Scenario;
using Xunit;

namespace MedievalWarfare.Game.Tests;

/// <summary>Match setup of real (converted) maps: the passive kingdom and the command-units flag.</summary>
public sealed class ScenarioMatchTests
{
    private static readonly Ruleset Rules = SyntheticContent.CompileRuleset();

    [Fact]
    public void Rescue_objects_go_to_a_passive_rescue_kingdom_and_natures_working_ones_to_another_at_war_with_all()
    {
        //: the engine's owner 9 is a rescue kingdom nobody attacks and which fights the kingdoms; Nature's working
        // buildings and units (which the sim does not give to Nature) are at war with everyone.
        var b = new ScenarioBuilder();
        b.Unit("west.footman", 0, 4, 4);
        b.Unit("west.footman", 1, 30, 4);
        int keep = b.Structure("west.castle", MapObject.Nature, 12, 12); // a drop-off without an owner
        int lost = b.Unit("west.peon", MapObject.Nature, 20, 20, new ObjectInfo("lost", "", ObjectFlags.Rescue));
        MissionContent mission = new(b.Map(), b.Scenario());
        MatchSetup setup = ScenarioMatch.Setup(mission, Rules, computerAi: true);
        Assert.Equal(4, setup.Players.Count);
        Assert.Equal(ControllerKind.Passive, setup.Players[2].Controller);
        Assert.Equal(ControllerKind.Passive, setup.Players[3].Controller);
        using var session = new GameSession(setup, Rules);
        Sim.World world = session.Simulation.World;
        Core.Ids.EntityId castle = Core.Ids.EntityId.FromValue(session.Scenario!.Triggers.State.MapEntities[keep]);
        Core.Ids.EntityId peon = Core.Ids.EntityId.FromValue(session.Scenario.Triggers.State.MapEntities[lost]);
        Assert.Equal(2, world.Identities.Get(peon).Owner);
        Assert.Equal(3, world.Identities.Get(castle).Owner);
        Assert.True(world.IsRescue(2));
        Assert.False(world.IsRescue(3));
        Assert.Equal(Sim.Kingdoms.Stance.Enemy, world.Diplomacy.StanceOf(2, 1)); // it fights the kingdoms...
        Assert.False(world.MayAttack(0, peon)); // ...and nobody attacks it
        Assert.Equal(Sim.Kingdoms.Stance.Enemy, world.Diplomacy.StanceOf(0, 3)); // Nature's working ones are at war with all
        Assert.Equal(Sim.Kingdoms.Stance.Enemy, world.Diplomacy.StanceOf(3, 1));
        Assert.NotNull(session.Ai); // the computer kingdom runs the AI…
        Assert.DoesNotContain(session.Ai!.Players, p => p.Settings.Slot is 2 or 3); // …the passive ones do not
    }

    [Fact]
    public void A_custom_map_keeps_its_own_settings_unless_the_setup_changes_them()
    {
        var b = new ScenarioBuilder();
        b.Structure("west.castle", 0, 4, 4);
        b.Structure("west.castle", 1, 30, 20);
        ScenarioData plain = b.Scenario();
        KingdomDef Kingdom(int number, PlayerType type) => new(number, $"k{number}", string.Empty, "west", type, true, 1234, 567, 89, 10, string.Empty, true, true, false, 0, 0,
            EquatableArray<string>.Empty, EquatableArray<string>.Empty, EquatableArray<string>.Empty, EquatableArray<string>.Empty, EquatableArray<string>.Empty);
        var scenario = new ScenarioData(
            plain.Properties with { PopulationLimit = 120 },
            plain.ObjectCount,
            plain.Objects,
            new[] { Kingdom(1, PlayerType.HumanOrAi), Kingdom(2, PlayerType.AiOnly) },
            plain.Diplomacy,
            plain.Variables,
            plain.Events,
            plain.Actions,
            plain.Rules,
            plain.Conversations,
            plain.Sounds,
            plain.Music);
        var mission = new MissionContent(b.Map(), scenario);
        int food = Rules.ResourceId("food");

        MatchSetup asIs = ScenarioMatch.Setup(mission, Rules, computerAi: false);
        Assert.Equal(("west", Difficulty.Normal, 120, -1), (asIs.Players[0].Civilization, asIs.Players[1].Difficulty, asIs.PopulationLimit, asIs.StartingResources));
        using (var session = new GameSession(asIs, Rules))
        {
            Assert.Equal(1234, session.Simulation.World.Players[0].Resources[food]);
        }

        // A civilization the ruleset has a castle for (the synthetic tables may have only the Western one).
        string civ = new[] { "south", "east" }.FirstOrDefault(c => Rules.EntityTypeId(c + ".castle") >= 0) ?? "west";
        var custom = new CustomMapSettings { Difficulty = Difficulty.Hard, Civilization = civ, StartingResources = 2, PopulationLimit = 300, NoFog = true };
        MatchSetup changed = ScenarioMatch.Setup(mission, Rules, computerAi: false, custom: custom);
        Assert.Equal((civ, "west", Difficulty.Hard, 300, 2, true), (changed.Players[0].Civilization, changed.Players[1].Civilization, changed.Players[1].Difficulty, changed.PopulationLimit, changed.StartingResources, changed.NoFog));
        Assert.Equal(ControllerKind.Human, changed.Players[0].Controller);
        using (var session = new GameSession(changed, Rules))
        {
            Assert.NotEqual(1234, session.Simulation.World.Players[0].Resources[food]); // the chosen level, not the map's stockpile
        }
    }

    [Fact]
    public void The_solver_issues_only_orders_and_skill_replacing_assistance()
    {
        Assert.True(CampaignAutoplay.IsAllowedAssist(Sim.Commands.CommandKind.Move, 0));
        Assert.True(CampaignAutoplay.IsAllowedAssist(Sim.Commands.CommandKind.DebugKill, 0));
        Assert.True(CampaignAutoplay.IsAllowedAssist(Sim.Commands.CommandKind.Cheat, (int)Sim.Systems.CheatCode.God));
        Assert.True(CampaignAutoplay.IsAllowedAssist(Sim.Commands.CommandKind.Cheat, (int)Sim.Systems.CheatCode.LargeResources));
        Assert.False(CampaignAutoplay.IsAllowedAssist(Sim.Commands.CommandKind.Cheat, (int)Sim.Systems.CheatCode.Next)); // would skip the mission
        Assert.False(CampaignAutoplay.IsAllowedAssist(Sim.Commands.CommandKind.Cheat, (int)Sim.Systems.CheatCode.Reveal));
        Assert.False(CampaignAutoplay.IsAllowedAssist(Sim.Commands.CommandKind.Resign, 0));
        Assert.True(CampaignAutoplay.IsAllowedAssist(Sim.Commands.CommandKind.PickItem, 0)); // player orders
        Assert.True(CampaignAutoplay.IsAllowedAssist(Sim.Commands.CommandKind.SetDiplomacy, 0));
        Assert.True(CampaignAutoplay.IsAllowedAssist(Sim.Commands.CommandKind.Tribute, 0)); // player order
        Assert.False(CampaignAutoplay.IsAllowedAssist(Sim.Commands.CommandKind.Delete, 0));
    }

    [Fact]
    public void A_one_sided_command_units_flag_lets_the_ally_command()
    {
        var b = new ScenarioBuilder();
        b.Unit("west.footman", 0, 4, 4);
        b.Unit("west.footman", 1, 30, 4);
        ScenarioData plain = b.Scenario();
        var scenario = new ScenarioData(
            plain.Properties,
            plain.ObjectCount,
            plain.Objects,
            plain.Kingdoms,
            new[] { new DiplomacyDef(2, 1, Stance.Ally, false, false, true), new DiplomacyDef(1, 2, Stance.Ally, false, false, false) },
            plain.Variables,
            plain.Events,
            plain.Actions,
            plain.Rules,
            plain.Conversations,
            plain.Sounds,
            plain.Music);
        using var session = new GameSession(ScenarioMatch.Setup(new MissionContent(b.Map(), scenario), Rules, computerAi: false), Rules);
        Assert.True(session.Simulation.World.Diplomacy.MayCommand(0, 1));
    }
}
