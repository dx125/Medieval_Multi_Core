using System;
using System.IO;
using System.Linq;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Components;
using MedievalWarfare.Sim.Snapshots;
using Xunit;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>Snapshots of gameplay state are untrusted input: every gameplay component is validated on restore.</summary>
public class GameplaySnapshotTests
{
    private static MapData BaseMap() => TestMap(
        32,
        16,
        Structure("west.castle", 0, 2, 2),
        Structure("west.house", 0, 10, 2),
        Tree(14, 6),
        Unit("west.peon", 0, 9, 8),
        Unit("west.footman", 1, 20, 8));

    [Fact]
    public void A_snapshot_with_workers_queues_and_sites_round_trips()
    {
        using var d = new SimDriver(BaseMap(), ruleset: Base);
        EntityId peon = OfType(d.World, "west.peon").Single();
        d.Order(0, CommandKind.Build, [peon], 16 * Tile, 10 * Tile, arg0: Id("west.house"));
        d.Order(0, CommandKind.Train, [OfType(d.World, "west.castle").Single()], arg0: Id("west.peon"), arg1: 2);
        d.RunUntil(() => false, 60);
        byte[] snapshot = d.Sim.CaptureSnapshot();
        using Simulation restored = Simulation.Restore(snapshot, Base, d.World.Map.Data);
        Assert.Equal(d.Sim.ComputeFullHash(), restored.ComputeFullHash());
        Assert.Equal(snapshot, restored.CaptureSnapshot());
        Assert.Equal(d.World.Players[0].Resources[Resource("wood")], restored.World.Players[0].Resources[Resource("wood")]);
    }

    [Fact]
    public void Every_player_flag_survives_a_snapshot()
    {
        // The rescue flags and the AI halves once made a campaign snapshot fail to restore.
        PlayerFlags all = Enum.GetValues<PlayerFlags>().Aggregate(PlayerFlags.None, (a, f) => a | f);
        Assert.Equal(World.KnownPlayerFlags, all);
        var world = new World(Base, BaseMap(), new SimulationConfig { PlayerCount = 2 });
        world.LoadMap();
        world.Players[0].Flags |= PlayerFlags.AiHalves | PlayerFlags.AssistEconomy | PlayerFlags.NoRescue;
        world.Players[1].Flags |= PlayerFlags.Rescue | PlayerFlags.AiHalves;
        byte[] snapshot = WorldSnapshot.Capture(world);
        using Simulation restored = Simulation.Restore(snapshot, Base, world.Map.Data);
        Assert.Equal(world.Players[0].Flags, restored.World.Players[0].Flags);
        Assert.Equal(world.Players[1].Flags, restored.World.Players[1].Flags);
    }

    public static TheoryData<string> Corruptions() => ["worker task", "combat mode", "queue overflow", "queue item", "site progress", "stock on a unit", "combat without armament", "negative stockpile"];

    [Theory]
    [MemberData(nameof(Corruptions))]
    public void Invalid_gameplay_state_is_rejected(string corruption)
    {
        var world = new World(Base, BaseMap(), new SimulationConfig { PlayerCount = 2 });
        world.LoadMap();
        EntityId peon = OfType(world, "west.peon").Single();
        EntityId footman = OfType(world, "west.footman").Single();
        EntityId castle = OfType(world, "west.castle").Single();
        EntityId house = OfType(world, "west.house").Single();
        switch (corruption)
        {
            case "worker task": world.Workers.Get(peon).Task = (WorkerTask)9; break;
            case "combat mode": world.Combats.Get(footman).Mode = (CombatMode)8; break;
            case "queue overflow": world.Productions.Get(castle).Count = ProducerDefinition.MaxQueueCapacity + 1; break;
            case "queue item":
                world.Productions.Get(castle).Count = 1;
                world.Productions.Get(castle).Queue[0] = new QueueRun { Item = Id("west.footman"), Count = 1 }; // the castle does not train footmen
                break;
            case "site progress":
                world.Set(house, new Construction { ProgressMs = 99_999, TotalMs = 15_000 });
                world.Remove<Production>(house);
                break;
            case "stock on a unit": world.Set(footman, new ResourceStock { Amount = 5 }); break;
            case "combat without armament": world.Set(house, new Combat { HitInMs = -1, ChaseTick = -1 }); break;
            case "negative stockpile": world.Players[1].Resources[0] = -5; break;
        }

        byte[] snapshot = WorldSnapshot.Capture(world);
        Assert.Throws<InvalidDataException>(() => Simulation.Restore(snapshot, Base, world.Map.Data));
    }
}
