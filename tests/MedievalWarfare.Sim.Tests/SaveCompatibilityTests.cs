using System.Collections.Generic;
using System.IO;
using System.Linq;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.Rules;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Snapshots;
using Xunit;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>A save outlives rule changes that only add behaviour to what it holds.</summary>
public class SaveCompatibilityTests
{
    private static MapData FixtureMap()
        => TestMap(40, 24, Structure("west.castle", 0, 2, 2), Structure("west.house", 0, 12, 4), Structure("west.castle", 1, 30, 16),
            Unit("west.peon", 0, 10, 10), Unit("west.peon", 0, 11, 10), Unit("west.footman", 0, 14, 12), Unit("west.footman", 1, 26, 14));

    [Fact]
    public void A_building_whose_type_has_become_a_producer_since_the_save_gets_its_queue()
    {
        // A church built before churches trained priests had no queue, so its priest button did
        // nothing in the save continued under the rules that give it priests.
        using var before = new SimDriver(FixtureMap(), ruleset: Base);
        before.RunUntil(() => false, 4);
        byte[] save = WorldSnapshot.Capture(before.World);
        Ruleset trains = SyntheticContent.CompileRuleset("base", new RulesetCompileOptions
        {
            OverrideTexts = [new("trains.yaml", "west.house:\n  Producer: { queue: 5 }\nwest.priest:\n  Producible: { by: [west.castle, west.house] }\n")],
        });
        Assert.Equal(Base.TablesHash, trains.TablesHash);
        using Simulation sim = Simulation.Restore(save, trains, FixtureMap(), tolerance: SnapshotTolerance.SaveGame);
        Core.Ids.EntityId house = OfType(sim.World, "west.house").Single();
        Assert.True(sim.World.Productions.Has(house));
        var train = new CommandList();
        train.Add(CommandKind.Train, [house], arg0: trains.EntityTypeId("west.priest"), arg1: 1, player: 0);
        sim.Tick(train);
        Assert.Equal(0, sim.World.Events.Events.ToArray().Count(e => e.Kind == Events.SimEventKind.CommandRejected));
    }
}
