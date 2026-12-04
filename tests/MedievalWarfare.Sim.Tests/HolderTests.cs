using System.Linq;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Components;
using MedievalWarfare.Sim.Events;
using MedievalWarfare.Sim.Snapshots;
using Xunit;
using static MedievalWarfare.Sim.Tests.CombatMagicFixtures;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>castles, outposts, ships and carpets holding units.</summary>
public class HolderTests
{
    private static readonly string[] Strait =
    [
        "........~~~~~~~~........",
        "........~~~~~~~~........",
        "........~~~~~~~~........",
        "........~~~~~~~~........",
        "........~~~~~~~~........",
        "........~~~~~~~~........",
    ];

    [Fact]
    public void Units_enter_a_castle_leave_the_map_and_come_out_next_to_it()
    {
        using var d = new SimDriver(TestMap(32, 16, [Structure("west.castle", 0, 12, 5), .. Enumerable.Range(0, 3).Select(i => Unit("west.footman", 0, 6, 5 + i))]), ruleset: Base);
        var render = new RenderSnapshotExchange();
        d.Sim.RenderOutput = render;
        EntityId castle = OfType(d.World, "west.castle").Single();
        EntityId[] footmen = [.. OfType(d.World, "west.footman")];
        d.Order(0, CommandKind.Board, footmen, target: castle);
        d.RunUntil(() => d.World.Holders.Get(castle).Count == 3, 400);
        Assert.Equal(3, d.World.Holders.Get(castle).Count);
        Assert.Equal(3, d.Count(SimEventKind.Boarded));
        Assert.All(footmen, f => Assert.True(d.World.IsHeld(f)));
        Assert.All(footmen, f => Assert.False(d.World.Motions.Has(f)));
        Assert.DoesNotContain(render.AcquireLatest()!.Entities.ToArray(), e => footmen.Contains(e.Id));

        // Units inside take no orders.
        d.MoveToTile(0, footmen, 2, 2);
        d.Step();
        Assert.Contains(CommandRejection.NoValidEntities, d.Rejections());

        d.Order(0, CommandKind.Unload, [castle], 6 * Tile, 6 * Tile);
        d.Step();
        Assert.Equal(0, d.World.Holders.Get(castle).Count);
        Assert.All(footmen, f => Assert.False(d.World.IsHeld(f)));
        Assert.All(footmen, f => Assert.True(d.World.Map.IsPassableAt(Locomotor.Foot, d.PositionOf(f).X, d.PositionOf(f).Y)));
        d.RunUntil(() => !d.AnyMoving(footmen), 400);
        Assert.All(footmen, f => Assert.InRange(d.PositionOf(f).X / Tile, 4, 8));
    }

    [Fact]
    public void Emerge_lets_only_the_picked_unit_out_and_sends_it_to_the_place()
    {
        using var d = new SimDriver(TestMap(32, 16, [Structure("west.castle", 0, 12, 5), .. Enumerable.Range(0, 3).Select(i => Unit("west.footman", 0, 6, 5 + i))]), ruleset: Base);
        EntityId castle = OfType(d.World, "west.castle").Single();
        EntityId[] footmen = [.. OfType(d.World, "west.footman")];
        d.Order(0, CommandKind.Board, footmen, target: castle);
        d.RunUntil(() => d.World.Holders.Get(castle).Count == 3, 400);

        d.Order(0, CommandKind.Unload, [castle], 22 * Tile, 6 * Tile, target: footmen[1]);
        d.Step();
        Assert.Equal(2, d.World.Holders.Get(castle).Count);
        Assert.False(d.World.IsHeld(footmen[1]));
        Assert.True(d.World.IsHeld(footmen[0]) && d.World.IsHeld(footmen[2]));
        d.RunUntil(() => !d.AnyMoving([footmen[1]]), 400);
        Assert.InRange(d.PositionOf(footmen[1]).X / Tile, 20, 24);

        // A unit that is not inside that holder: nothing comes out.
        d.Order(0, CommandKind.Unload, [castle], 6 * Tile, 6 * Tile, target: footmen[1]);
        d.Step();
        Assert.Contains(CommandRejection.NoValidEntities, d.Rejections());
        Assert.Equal(2, d.World.Holders.Get(castle).Count);
    }

    [Fact]
    public void A_full_holder_takes_no_more_and_Landing_Tactics_adds_room()
    {
        Ruleset rules = BaseWith("common.galleon: { Holder: { capacity: 2 } }");
        using var d = new SimDriver(AsciiMap(Strait, [Unit("common.galleon", 0, 9, 2), .. Enumerable.Range(0, 4).Select(i => Unit("west.footman", 0, 6, 1 + i))]), ruleset: rules);
        EntityId ship = OfType(d.World, "common.galleon").Single();
        EntityId[] footmen = [.. OfType(d.World, "west.footman")];
        d.Order(0, CommandKind.Board, footmen, target: ship);
        d.RunUntil(() => !d.World.Errands.Entities.ToArray().Intersect(footmen).Any(), 600);
        Assert.Equal(2, d.World.Holders.Get(ship).Count); // the others found it full when they arrived: no overflow
        d.Order(0, CommandKind.Board, [footmen.First(f => !d.World.IsHeld(f))], target: ship);
        d.Step();
        Assert.Contains(CommandRejection.HolderFull, d.Rejections());

        Grant(d.World, 0, "tech_landingtactics"); // 50 % more (help HT_USE_SHIPS)
        Assert.Equal(3, d.World.HolderCapacity(ship));
        d.Order(0, CommandKind.Board, [.. footmen.Where(f => !d.World.IsHeld(f))], target: ship);
        d.RunUntil(() => !d.World.Errands.Entities.ToArray().Intersect(footmen).Any(), 600);
        Assert.Equal(3, d.World.Holders.Get(ship).Count);
    }

    [Fact]
    public void A_holder_takes_only_the_units_it_accepts()
    {
        using var d = new SimDriver(TestMap(24, 12, Unit("common.skybarge", 0, 8, 4), Unit("common.catapult", 0, 5, 4), Unit("common.galleon", 0, 0, 0) with { TypeKey = "west.footman", X = 5 * Tile, Y = 8 * Tile }), ruleset: Base);
        EntityId skybarge = OfType(d.World, "common.skybarge").Single();
        d.Order(0, CommandKind.Board, [.. OfType(d.World, "common.catapult")], target: skybarge);
        d.Step();
        Assert.Contains(CommandRejection.NotAccepted, d.Rejections()); // [accept] infantryunits, mountedunits
        d.Order(0, CommandKind.Board, [.. OfType(d.World, "west.footman")], target: skybarge);
        d.RunUntil(() => d.World.Holders.Get(skybarge).Count == 1, 400);
        Assert.Equal(1, d.World.Holders.Get(skybarge).Count);
    }

    [Fact]
    public void Units_heal_inside_a_castle()
    {
        // castle: 120 hit points per minute: 15 s heal 30.
        using var d = new SimDriver(TestMap(32, 16, Structure("west.castle", 0, 12, 5), Unit("west.footman", 0, 10, 7)), ruleset: Base);
        EntityId castle = OfType(d.World, "west.castle").Single();
        EntityId footman = OfType(d.World, "west.footman").Single();
        d.World.Healths.Get(footman).Current = 30;
        d.Order(0, CommandKind.Board, [footman], target: castle);
        d.RunUntil(() => d.World.IsHeld(footman), 400);
        int start = Hp(d, footman);
        d.RunUntil(() => false, 300);
        Assert.Equal(start + 30, Hp(d, footman));
        d.RunUntil(() => false, 400);
        Assert.Equal(70, Hp(d, footman));
    }

    [Fact]
    public void Units_leave_a_destroyed_building_but_go_down_with_a_ship_at_sea()
    {
        using var d = new SimDriver(
            AsciiMap(["................~~~~~~~~~~~~~~~~", "................~~~~~~~~~~~~~~~~", "................~~~~~~~~~~~~~~~~", "................~~~~~~~~~~~~~~~~", "................~~~~~~~~~~~~~~~~", "................~~~~~~~~~~~~~~~~", "................~~~~~~~~~~~~~~~~", "................~~~~~~~~~~~~~~~~"],
                [Structure("west.castle", 0, 2, 1), Unit("west.footman", 0, 8, 2), Unit("west.footman", 0, 8, 4), Unit("common.galleon", 0, 17, 3), Unit("west.peon", 0, 14, 3), Unit("west.peon", 0, 14, 5)]),
            ruleset: Base);
        EntityId castle = OfType(d.World, "west.castle").Single();
        EntityId ship = OfType(d.World, "common.galleon").Single();
        EntityId[] footmen = [.. OfType(d.World, "west.footman")];
        EntityId[] peons = [.. OfType(d.World, "west.peon")];
        d.Order(0, CommandKind.Board, footmen, target: castle);
        d.Order(0, CommandKind.Board, peons, target: ship);
        d.RunUntil(() => d.World.Holders.Get(castle).Count == 2 && d.World.Holders.Get(ship).Count == 2, 600);
        d.Order(0, CommandKind.Move, [ship], 29 * Tile, 4 * Tile);
        d.RunUntil(() => !d.IsMoving(ship), 1200);
        Assert.Equal(d.PositionOf(ship), d.PositionOf(peons[0])); // they sail with it
        d.Order(0, CommandKind.DebugKill, [castle, ship]);
        d.Step();
        Assert.All(footmen, f => Assert.True(d.World.Entities.IsAlive(f) && !d.World.IsHeld(f)));
        Assert.All(peons, p => Assert.False(d.World.Entities.IsAlive(p)));
        Assert.Equal(2, Of(d, SimEventKind.Killed).Count(e => peons.Contains(e.Entity)));
    }

    [Fact]
    public void A_galleon_carries_soldiers_across_the_water()
    {
        using var d = new SimDriver(AsciiMap(Strait, [Unit("common.galleon", 0, 9, 2), .. Enumerable.Range(0, 3).Select(i => Unit("west.footman", 0, 5, 1 + i))]), ruleset: Base);
        EntityId ship = OfType(d.World, "common.galleon").Single();
        EntityId[] footmen = [.. OfType(d.World, "west.footman")];
        d.Order(0, CommandKind.Board, footmen, target: ship);
        d.RunUntil(() => d.World.Holders.Get(ship).Count == 3, 600);
        d.Order(0, CommandKind.Move, [ship], (14 * Tile) + 1024, (2 * Tile) + 1024);
        d.RunUntil(() => !d.IsMoving(ship), 1200);
        d.Order(0, CommandKind.Unload, [ship], 20 * Tile, 3 * Tile);
        d.Step();
        Assert.Equal(0, d.World.Holders.Get(ship).Count);
        d.RunUntil(() => !d.AnyMoving(footmen), 600);
        Assert.All(footmen, f => Assert.True(d.PositionOf(f).X / Tile >= 16, $"footman at tile {d.PositionOf(f).X / Tile}"));
    }

    [Fact]
    public void A_garrisoned_soldier_keeps_its_items_across_a_snapshot()
    {
        using var d = new SimDriver(TestMap(32, 16, Structure("west.castle", 0, 12, 5), Unit("west.footman", 0, 8, 7), Unit("common.item", MapObject.Nature, 9, 7)), ruleset: Base);
        EntityId castle = OfType(d.World, "west.castle").Single();
        EntityId footman = OfType(d.World, "west.footman").Single();
        EntityId sword = OfType(d.World, "common.item").Single();
        d.Order(0, CommandKind.PickItem, [footman], target: sword);
        d.RunUntil(() => d.World.IsHeld(sword), 300);
        d.Order(0, CommandKind.Board, [footman], target: castle);
        d.RunUntil(() => d.World.IsHeld(footman), 300);
        byte[] snapshot = d.Sim.CaptureSnapshot();
        using Simulation restored = Simulation.Restore(snapshot, Base, d.World.Map.Data);
        Assert.Equal(d.Sim.ComputeFullHash(), restored.ComputeFullHash());
        Assert.Equal(footman.Value, restored.World.Helds.Get(sword).Holder);
    }

    [Fact]
    public void Units_inside_cannot_be_attacked()
    {
        using var d = new SimDriver(TestMap(32, 16, Structure("west.castle", 0, 12, 5), Unit("west.footman", 0, 10, 7), Unit("west.footman", 1, 6, 7)), ruleset: Base);
        EntityId castle = OfType(d.World, "west.castle").Single();
        EntityId inside = OfType(d.World, "west.footman", 0).Single();
        EntityId enemy = OfType(d.World, "west.footman", 1).Single();
        d.Order(1, CommandKind.SetStance, [enemy], arg0: (int)CombatStance.HoldFire);
        d.Order(0, CommandKind.Board, [inside], target: castle);
        d.RunUntil(() => d.World.IsHeld(inside), 400);
        d.Order(1, CommandKind.Attack, [enemy], target: inside);
        d.Step();
        Assert.Contains(CommandRejection.InvalidArgument, d.Rejections());
    }

    [Fact]
    public void Emerge_lets_everyone_out_round_the_building_and_they_join_the_selection()
    {
        // The sixth play-test: units came out in a heap at one side of a castle and were not selected. As the
        // reference: each onto a free tile of the nearest ring round the footprint, at random.
        using var d = new SimDriver(TestMap(40, 24, [Structure("west.castle", 0, 16, 8), .. Enumerable.Range(0, 12).Select(i => Unit("west.footman", 0, 4 + (i % 4), 4 + (i / 4)))]), ruleset: Base);
        EntityId castle = OfType(d.World, "west.castle").Single();
        EntityId[] footmen = [.. OfType(d.World, "west.footman")];
        d.Order(0, CommandKind.Board, footmen, target: castle);
        d.RunUntil(() => d.World.Holders.Get(castle).Count == footmen.Length, 800);

        d.Order(0, CommandKind.Unload, [castle], 0, 0);
        d.Step();
        Assert.All(footmen, f => Assert.False(d.World.IsHeld(f)));
        (int fx, int fy, int fw, int fh) = d.World.FootprintRect(castle);
        var tiles = footmen.Select(f => (X: d.PositionOf(f).X / Tile, Y: d.PositionOf(f).Y / Tile)).ToList();
        Assert.Equal(footmen.Length, tiles.Distinct().Count()); // one to a tile
        Assert.All(tiles, t => Assert.Equal(1, System.Math.Max(System.Math.Max(fx - t.X, t.X - (fx + fw - 1)), System.Math.Max(fy - t.Y, t.Y - (fy + fh - 1)))));
        Assert.True(tiles.Select(t => (t.X < fx, t.X >= fx + fw, t.Y < fy, t.Y >= fy + fh)).Distinct().Count() >= 3, "round the building, not at one side");

        // Each joins the selection of its kingdom (the event's Y = 1).
        SimEvent[] out_ = [.. Of(d, SimEventKind.Unloaded)];
        Assert.Equal(footmen.Length, out_.Length);
        Assert.All(out_, e => Assert.Equal(1, e.Y));
    }

    [Fact]
    public void A_unit_let_out_from_the_holders_list_steps_out_beside_it_and_with_ctrl_is_selected()
    {
        // 0x4a1830, 0x490ad0: a unit clicked in the holder's list leaves it as from Emerge, at no place; with
        // Ctrl it becomes the selection alone.
        using var d = new SimDriver(TestMap(40, 24, [Structure("west.castle", 0, 16, 8), .. Enumerable.Range(0, 3).Select(i => Unit("west.footman", 0, 6, 5 + i))]), ruleset: Base);
        EntityId castle = OfType(d.World, "west.castle").Single();
        EntityId[] footmen = [.. OfType(d.World, "west.footman")];
        d.Order(0, CommandKind.Board, footmen, target: castle);
        d.RunUntil(() => d.World.Holders.Get(castle).Count == 3, 600);

        d.Order(0, CommandKind.Unload, [castle], 0, 0, target: footmen[2], flags: CommandFlags.Ctrl);
        d.Step();
        d.Order(0, CommandKind.Unload, [castle], 0, 0, target: footmen[0]);
        d.Step();
        Assert.True(d.World.IsHeld(footmen[1]));
        (int fx, int fy, int fw, int fh) = d.World.FootprintRect(castle);
        foreach (EntityId f in new[] { footmen[0], footmen[2] })
        {
            (int x, int y) = (d.PositionOf(f).X / Tile, d.PositionOf(f).Y / Tile);
            Assert.False(d.World.IsHeld(f));
            Assert.Equal(1, System.Math.Max(System.Math.Max(fx - x, x - (fx + fw - 1)), System.Math.Max(fy - y, y - (fy + fh - 1))));
        }

        Assert.Equal(2, Of(d, SimEventKind.Unloaded).Single(e => e.Entity == footmen[2]).Y);
        Assert.Equal(0, Of(d, SimEventKind.Unloaded).Single(e => e.Entity == footmen[0]).Y);
    }

    [Fact]
    public void A_unit_let_out_from_a_ships_list_steps_onto_the_shore_near_by()
    {
        using var d = new SimDriver(AsciiMap(Strait, [Unit("common.galleon", 0, 9, 2), .. Enumerable.Range(0, 2).Select(i => Unit("west.footman", 0, 5, 1 + i))]), ruleset: Base);
        EntityId ship = OfType(d.World, "common.galleon").Single();
        EntityId[] footmen = [.. OfType(d.World, "west.footman")];
        d.Order(0, CommandKind.Board, footmen, target: ship);
        d.RunUntil(() => d.World.Holders.Get(ship).Count == 2, 600);
        d.Order(0, CommandKind.Unload, [ship], 0, 0, target: footmen[0]);
        d.Step();
        Assert.False(d.World.IsHeld(footmen[0]));
        Assert.True(d.World.IsHeld(footmen[1]));
        Assert.True(d.World.Map.IsPassableAt(Locomotor.Foot, d.PositionOf(footmen[0]).X, d.PositionOf(footmen[0]).Y));
    }
}
