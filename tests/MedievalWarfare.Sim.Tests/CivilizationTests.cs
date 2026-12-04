using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Sim.Map;
using Xunit;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>a kingdom's civilization is an index into the ruleset's ordered list of civilizations.</summary>
public class CivilizationTests
{
    private const int Tile = MapState.UnitsPerTile;

    [Fact]
    public void A_kingdom_takes_the_civilization_of_its_objects_else_the_rulesets_first()
    {
        // Kingdom 0 has an Southern peasant; kingdom 1 has nothing, so it takes the first playable civilization of the
        // ruleset's list: west. The common key is never chosen.
        var map = TestMap(16, 16, new MapObject("south.peon", 0, (2 * Tile) + (Tile / 2), (2 * Tile) + (Tile / 2)));
        using var sim = new Simulation(Base, map, new SimulationConfig { PlayerCount = 2, MatchSeed = 3 });
        Assert.Equal("south", sim.World.PlayerCivilization(0));
        Assert.Equal("west", sim.World.PlayerCivilization(1));
        Assert.Equal(1, sim.World.Players[0].Civilization);
        Assert.Equal(0, sim.World.Players[1].Civilization);

        // A mod that lists its own civilization first gives it to kingdoms without objects, and indexes shift with it.
        using var modded = new Simulation(BaseWith("ruleset: { civilizations: [elves, west, south, east] }"), map, new SimulationConfig { PlayerCount = 2, MatchSeed = 3 });
        Assert.Equal("south", modded.World.PlayerCivilization(0));
        Assert.Equal("elves", modded.World.PlayerCivilization(1));
    }
}
