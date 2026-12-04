using System.Linq;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.Rules;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Game.Session;
using MedievalWarfare.Sim;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Components;
using MedievalWarfare.Sim.Map;
using Xunit;

namespace MedievalWarfare.Game.Tests;

/// <summary>A whirlpool on the water is in the frame of a kingdom that sees it, so the client can draw it.</summary>
public class SpellAreaFrameTests
{
    [Fact]
    public void A_whirlpool_is_in_the_frame_of_a_kingdom_that_sees_it_and_not_of_one_that_does_not()
    {
        Ruleset rules = SyntheticContent.CompileRuleset("base");
        const int Tile = MapState.UnitsPerTile;
        static int At(int tile) => (tile * Tile) + (Tile / 2);
        byte[] water = new byte[32 * 12];
        for (int i = 0; i < water.Length; i++)
        {
            water[i] = (byte)(i % 32 >= 4 ? 1 : 0); // a shore of four tiles, then the sea
        }

        MapData map = MedievalWarfare.Sim.Scenarios.ScenarioMaps.WithObjects(MedievalWarfare.Sim.Scenarios.ScenarioMaps.Build("whirlpool", 32, 12, water, []),
            [new MapObject("west.mage", 0, At(2), At(5)), new MapObject("common.galleon", 1, At(28), At(5))]);
        using var sim = new Simulation(rules, map, new SimulationConfig { PlayerCount = 2, MatchSeed = 5 });
        World world = sim.World;
        ushort whirlpool = (ushort)rules.SpellId("spell_whirlpool");
        EntityId mage = world.Identities.Entities.ToArray().First(e => world.TypeOf(e).Key == "west.mage");
        var cast = new CommandList();
        cast.Add(CommandKind.CastSpell, [mage], At(8), At(5), EntityId.None, arg0: whirlpool);
        sim.Tick(cast);
        for (int i = 0; i < 400 && world.AreaEffects.Count == 0; i++)
        {
            sim.Tick(new CommandList());
        }

        Assert.Equal(1, world.AreaEffects.Count);

        var frame = new GameFrame();
        FrameBuilder.Fill(frame, world, 0, MatchOutcome.None);
        FrameArea seen = Assert.Single(frame.Areas.ToArray());
        Assert.Equal(whirlpool, seen.Spell);
        Assert.Equal(8, seen.X / Tile);

        FrameBuilder.Fill(frame, world, 1, MatchOutcome.None);
        Assert.Empty(frame.Areas.ToArray()); // far from kingdom 1's ship, in its fog
    }
}
