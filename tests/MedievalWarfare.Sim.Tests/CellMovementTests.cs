using System;
using System.Collections.Generic;
using System.Linq;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Components;
using MedievalWarfare.Sim.Systems;
using Xunit;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>Land units step cell by cell, one to a tile.
/// </summary>
public class CellMovementTests
{
    private static (int X, int Y) TileOf(SimDriver d, EntityId e) => (d.PositionOf(e).X / Tile, d.PositionOf(e).Y / Tile);

    [Fact]
    public void A_crowd_sent_to_one_point_stands_one_to_a_tile_every_tick()
    {
        var units = new List<MedievalWarfare.Content.Compiled.MapObject>();
        for (int i = 0; i < 24; i++)
        {
            units.Add(Unit("west.footman", 0, 4 + (i % 6), 4 + (i / 6)));
        }

        using var d = new SimDriver(TestMap(40, 24, [.. units]), ruleset: Base);
        EntityId[] all = [.. OfType(d.World, "west.footman")];
        d.MoveToTile(0, all, 28, 12);
        d.RunUntil(() =>
        {
            // Standing units never occupy the same tile; a unit mid-step owns the tile it enters.
            var standing = all.Where(u => !d.IsMoving(u)).Select(u => TileOf(d, u)).ToList();
            Assert.Equal(standing.Count, standing.Distinct().Count());
            return !d.AnyMoving(all);
        }, 1200);

        Assert.All(all, u => Assert.True(Math.Abs(TileOf(d, u).X - 28) <= 4 && Math.Abs(TileOf(d, u).Y - 12) <= 4, $"{TileOf(d, u)}"));
        Assert.All(all, u => Assert.Equal(Tile / 2, d.PositionOf(u).X % Tile)); // on tile centres
    }

    [Fact]
    public void A_unit_goes_round_standing_friends_and_nobody_is_pushed()
    {
        // A wall of idle footmen with a gap at its end: the walker goes round, the wall stays where it stands.
        var objects = new List<MedievalWarfare.Content.Compiled.MapObject> { Unit("west.knight", 0, 4, 10) };
        for (int y = 6; y <= 14; y++)
        {
            objects.Add(Unit("west.footman", 0, 12, y));
        }

        using var d = new SimDriver(TestMap(32, 24, [.. objects]), ruleset: Base);
        EntityId knight = OfType(d.World, "west.knight").Single();
        EntityId[] wall = [.. OfType(d.World, "west.footman")];
        var before = wall.ToDictionary(u => u, u => d.PositionOf(u));
        d.MoveToTile(0, [knight], 22, 10);
        d.RunUntil(() => !d.IsMoving(knight), 1200);

        Assert.Equal((22, 10), TileOf(d, knight));
        Assert.All(wall, u => Assert.Equal(before[u], d.PositionOf(u)));
    }

    [Fact]
    public void A_friend_with_no_way_round_steps_aside_and_comes_back()
    {
        // A corridor one tile wide; an idle footman stands in it. The knight passes; the footman makes room and goes back.
        string[] rows =
        [
            "~~~~~~~~~~~~~~~~~~~~~~~~",
            "~~~~~~~~~~~~~~~~~~~~~~~~",
            "........................",
            "~~~~~~~~~~~.~~~~~~~~~~~~",
            "~~~~~~~~~~~~~~~~~~~~~~~~",
        ];
        using var d = new SimDriver(AsciiMap(rows, Unit("west.knight", 0, 2, 2), Unit("west.footman", 0, 10, 2)), ruleset: Base);
        EntityId knight = OfType(d.World, "west.knight").Single();
        EntityId footman = OfType(d.World, "west.footman").Single();
        Position home = d.PositionOf(footman);
        d.MoveToTile(0, [knight], 20, 2);
        int furthest = 0;
        d.RunUntil(() =>
        {
            furthest = Math.Max(furthest, Math.Abs(d.PositionOf(footman).X - home.X) + Math.Abs(d.PositionOf(footman).Y - home.Y));
            return TileOf(d, knight) == (20, 2);
        }, 1200);

        Assert.Equal((20, 2), TileOf(d, knight));
        Assert.InRange(furthest, 1, 2 * Tile); // it stepped aside by a tile, not shoved along
        d.RunUntil(() => d.PositionOf(footman).Equals(home), 400);
        Assert.Equal(home, d.PositionOf(footman)); // and went back
    }

    [Fact]
    public void Friends_head_on_in_a_corridor_pass_each_other()
    {
        string[] rows =
        [
            "~~~~~~~~~~~~~~~~~~~~~~~~",
            "........................",
            "~~~~~~~~~~~~~~~~~~~~~~~~",
        ];
        using var d = new SimDriver(AsciiMap(rows, Unit("west.footman", 0, 2, 1), Unit("west.footman", 0, 3, 1), Unit("west.footman", 0, 20, 1), Unit("west.footman", 0, 21, 1)), ruleset: Base);
        EntityId[] west = [.. OfType(d.World, "west.footman").Where(u => d.PositionOf(u).X < 10 * Tile)];
        EntityId[] east = [.. OfType(d.World, "west.footman").Where(u => d.PositionOf(u).X > 10 * Tile)];
        d.MoveToTile(0, west, 21, 1);
        d.MoveToTile(0, east, 2, 1);
        d.RunUntil(() => west.All(u => TileOf(d, u).X >= 19) && east.All(u => TileOf(d, u).X <= 4), 2400);

        Assert.All(west, u => Assert.True(TileOf(d, u).X >= 19, $"west at {TileOf(d, u)}"));
        Assert.All(east, u => Assert.True(TileOf(d, u).X <= 4, $"east at {TileOf(d, u)}"));
    }

    [Fact]
    public void A_unit_waiting_behind_one_on_the_move_looks_again_every_250_ms()
    {
        // As the engine's: a unit waiting behind one entering the tile it wants, or walking on, steps on only when
        // it looks again, every 250 ms, until it has waited 2.5 s.
        var units = new List<MedievalWarfare.Content.Compiled.MapObject>();
        for (int i = 0; i < 24; i++)
        {
            units.Add(Unit("west.footman", 0, 4 + (i % 6), 4 + (i / 6)));
        }

        using var d = new SimDriver(TestMap(40, 24, [.. units]), ruleset: Base);
        EntityId[] all = [.. OfType(d.World, "west.footman")];
        int every = MovementSystem.CellWaitCheckMs / d.World.Config.TickLengthMilliseconds;
        int waitTicks = MovementSystem.CellWaitMs / d.World.Config.TickLengthMilliseconds;
        Assert.Equal(10, waitTicks / every);
        d.MoveToTile(0, all, 28, 12);
        CellStep[] before = new CellStep[all.Length];
        var looks = new List<int>();
        d.RunUntil(() =>
        {
            for (int k = 0; k < all.Length; k++)
            {
                CellStep now = d.World.CellSteps.Has(all[k]) ? d.World.CellSteps.Get(all[k]) : default;
                if (before[k].To < 0 && now.To >= 0 && before[k].Waits is > 0 and var w && w < waitTicks)
                {
                    looks.Add(w); // waited w ticks, then stepped on
                }

                before[k] = d.World.CellSteps.Has(all[k]) ? now : new CellStep { To = -1 };
            }

            return !d.AnyMoving(all);
        }, 1200);

        Assert.NotEmpty(looks);
        Assert.All(looks, w => Assert.Equal(0, w % every));
    }

    [Fact]
    public void Many_attackers_of_one_enemy_surround_it()
    {
        var objects = new List<MedievalWarfare.Content.Compiled.MapObject> { Unit("west.knight", 1, 20, 12) };
        for (int i = 0; i < 10; i++)
        {
            objects.Add(Unit("west.footman", 0, 6 + (i % 2), 8 + i));
        }

        using var d = new SimDriver(TestMap(40, 24, [.. objects]), ruleset: Base);
        EntityId knight = OfType(d.World, "west.knight").Single();
        EntityId[] footmen = [.. OfType(d.World, "west.footman")];
        d.Order(1, CommandKind.SetStance, [knight], arg0: (int)CombatStance.HoldFire);
        d.Order(1, CommandKind.Cheat, [], arg0: (int)CheatCode.God); // it stands while they all come
        d.Order(0, CommandKind.Attack, footmen, target: knight);
        int most = 0;
        d.RunUntil(() =>
        {
            if (!d.World.Entities.IsAlive(knight))
            {
                return true;
            }

            (int kx, int ky) = TileOf(d, knight);
            most = Math.Max(most, footmen.Count(f => d.World.Entities.IsAlive(f) && !d.IsMoving(f) && Math.Max(Math.Abs(TileOf(d, f).X - kx), Math.Abs(TileOf(d, f).Y - ky)) == 1));
            return most >= 8;
        }, 1200);

        Assert.True(most >= 6, $"only {most} footmen stood round the knight");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_unit_goes_the_long_way_round_a_gap_held_by_units_that_keep_it(bool workers)
    {
        // The seventh play-test: a unit walked up to a gap held by units and stood there instead of going round. A
        // row of houses across the map, its gap held by creatures of Nature, or by peasants chopping the trees at its
        // sides.
        var objects = new List<MedievalWarfare.Content.Compiled.MapObject> { Structure("west.castle", 0, 2, 2), Unit("west.knight", 0, 10, 16) };
        for (int y = 2; y < 30; y += 2)
        {
            if (y != 16 && !(workers && y is 14 or 18))
            {
                objects.Add(Structure("west.house", 0, 20, y));
            }
        }

        if (workers)
        {
            foreach (int y in new[] { 14, 15, 18, 19 })
            {
                objects.Add(Tree(20, y));
                objects.Add(Tree(21, y));
            }
        }

        byte holder = workers ? (byte)0 : MedievalWarfare.Content.Compiled.MapObject.Nature;
        string kind = workers ? "west.peon" : "west.footman";
        foreach ((int x, int y) in new[] { (20, 16), (21, 16), (20, 17), (21, 17) })
        {
            objects.Add(Unit(kind, holder, x, y));
        }

        using var d = new SimDriver(TestMap(48, 34, [.. objects]), ruleset: Base);
        if (workers)
        {
            EntityId[] trees = [.. OfType(d.World, "common.tree")];
            foreach (EntityId peon in OfType(d.World, "west.peon"))
            {
                (int X, int Y) at = TileOf(d, peon);
                EntityId tree = trees.OrderBy(t => Math.Abs(TileOf(d, t).X - at.X) + Math.Abs(TileOf(d, t).Y - at.Y)).ThenBy(t => t.Value).First();
                d.Order(0, CommandKind.Harvest, [peon], target: tree);
            }
        }

        EntityId knight = OfType(d.World, "west.knight").Single();
        d.MoveToTile(0, [knight], 36, 16);
        int stood = 0;
        int longest = 0;
        (int X, int Y) last = TileOf(d, knight);
        int ticks = d.RunUntil(() =>
        {
            (int X, int Y) now = TileOf(d, knight);
            stood = now == last ? stood + 1 : 0;
            longest = Math.Max(longest, stood);
            last = now;
            return now == (36, 16) && !d.IsMoving(knight);
        }, 1200);

        // It goes round at once (the long way takes about 350 ticks); it stood about 20 s at the gap before, and as long as
        // the peasants worked there.
        Assert.True(ticks < 450, $"arrived after {ticks} ticks");
        Assert.True(longest < 40, $"stood {longest} ticks on one tile");
    }

    [Fact]
    public void A_unit_that_searched_both_ways_round_is_saved_and_restored()
    {
        // Both searches over the whole map are marked (bits 1 and 2): a snapshot holds them (CI: a rejoin refused the
        // snapshot of a unit marked so).
        using var d = new SimDriver(TestMap(24, 16, Structure("west.castle", 0, 2, 2), Unit("west.knight", 0, 10, 8)), ruleset: Base);
        d.Step();
        EntityId knight = OfType(d.World, "west.knight").Single();
        d.World.CellSteps.Get(knight).Rerouted = 3;
        byte[] snapshot = MedievalWarfare.Sim.Snapshots.WorldSnapshot.Capture(d.World);
        using Simulation restored = Simulation.Restore(snapshot, Base, d.World.Map.Data);
        Assert.Equal(3, restored.World.CellSteps.Get(knight).Rerouted);
    }

    [Fact]
    public void The_back_ranks_go_round_the_front_ones_that_have_stopped()
    {
        // The eighth play-test: the back ranks did not go round the front ones when those stopped. A rank of friends
        // standing idle between a knight and its goal on open ground: the knight goes round it, as the engine plans
        // its way again with every unit's tile a wall, and nobody in the rank has to step aside.
        var objects = new List<MedievalWarfare.Content.Compiled.MapObject> { Structure("west.castle", 0, 2, 2), Unit("west.knight", 0, 10, 16) };
        for (int y = 10; y < 23; y++)
        {
            objects.Add(Unit("west.footman", 0, 16, y));
        }

        using var d = new SimDriver(TestMap(40, 34, [.. objects]), ruleset: Base);
        EntityId[] block = [.. OfType(d.World, "west.footman")];
        var places = block.ToDictionary(e => e, e => TileOf(d, e));
        EntityId knight = OfType(d.World, "west.knight").Single();
        d.MoveToTile(0, [knight], 24, 16);
        int stepped = 0;
        int ticks = d.RunUntil(() =>
        {
            stepped += block.Count(e => TileOf(d, e) != places[e]);
            return TileOf(d, knight) == (24, 16) && !d.IsMoving(knight);
        }, 1200);
        Assert.True(TileOf(d, knight) == (24, 16), $"the knight is at {TileOf(d, knight)} after {ticks} ticks");
        Assert.Equal(0, stepped); // nobody stepped aside on its way: it went round
    }

    [Fact]
    public void A_unit_in_a_pocket_of_standing_friends_walks_out_of_it_and_round()
    {
        // The ninth play-test: units stuck in half-closed pockets and did not know where to go. A knight inside a
        // pocket of friends standing idle, closed toward its goal and open away from it: each step it took round
        // them, toward its point brought it back. It walks out of the pocket and round it, and nobody steps aside.
        var objects = new List<MedievalWarfare.Content.Compiled.MapObject> { Structure("west.castle", 0, 2, 2), Unit("west.knight", 0, 10, 12) };
        for (int y = 8; y <= 16; y++)
        {
            objects.Add(Unit("west.footman", 0, 12, y)); // the side toward the goal
        }

        for (int x = 6; x < 12; x++)
        {
            objects.Add(Unit("west.footman", 0, x, 8));
            objects.Add(Unit("west.footman", 0, x, 16));
        }

        using var d = new SimDriver(TestMap(40, 26, [.. objects]), ruleset: Base);
        EntityId[] pocket = [.. OfType(d.World, "west.footman")];
        var places = pocket.ToDictionary(e => e, e => TileOf(d, e));
        EntityId knight = OfType(d.World, "west.knight").Single();
        d.MoveToTile(0, [knight], 30, 12);
        int stepped = 0;
        int ticks = d.RunUntil(() =>
        {
            stepped += pocket.Count(e => TileOf(d, e) != places[e]);
            return TileOf(d, knight) == (30, 12) && !d.IsMoving(knight);
        }, 1600);
        Assert.True(TileOf(d, knight) == (30, 12), $"the knight is at {TileOf(d, knight)} after {ticks} ticks");
        Assert.True(ticks < 700, $"arrived after {ticks} ticks");
        Assert.Equal(0, stepped);
    }
}
