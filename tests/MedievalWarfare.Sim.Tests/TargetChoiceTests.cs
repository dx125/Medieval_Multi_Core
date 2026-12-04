using System.Linq;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Components;
using MedievalWarfare.Sim.Events;
using MedievalWarfare.Sim.Map;
using Xunit;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>The engine's choice of targets and its calls for help.
/// </summary>
public class TargetChoiceTests
{
    [Fact]
    public void An_idle_fighter_takes_on_an_enemy_fighter_before_a_nearer_peasant()
    {
        using var d = new SimDriver(
            TestMap(32, 20, Unit("west.footman", 0, 10, 10), Unit("west.peon", 1, 12, 10), Unit("west.archer", 1, 14, 10)),
            ruleset: Base);
        EntityId footman = OfType(d.World, "west.footman").Single();
        EntityId archer = OfType(d.World, "west.archer").Single();
        d.Order(1, CommandKind.SetStance, [archer], arg0: (int)CombatStance.HoldFire);
        d.RunUntil(() => d.World.Combats.Get(footman).Target != 0, 40);

        Assert.Equal(archer.Value, d.World.Combats.Get(footman).Target); // a fighter (4000) before a peasant (3000)
    }

    [Fact]
    public void Walls_are_never_taken_on_by_a_units_own_choice_but_other_buildings_are()
    {
        using var d = new SimDriver(
            TestMap(40, 20, Unit("west.footman", 0, 6, 10), Structure("common.wall_wood", 1, 8, 10), Unit("west.footman", 0, 26, 10), Structure("west.house", 1, 28, 10)),
            ruleset: Base);
        EntityId nearWall = OfType(d.World, "west.footman").Single(f => d.PositionOf(f).X < 16 * Tile);
        EntityId nearHouse = OfType(d.World, "west.footman").Single(f => d.PositionOf(f).X > 16 * Tile);
        d.RunUntil(() => false, 200);

        Assert.Equal(0u, d.World.Combats.Get(nearWall).Target);
        Assert.Equal(OfType(d.World, "west.house").Single().Value, d.World.Combats.Get(nearHouse).Target);
    }

    [Fact]
    public void A_unit_whose_target_falls_takes_on_the_next_one_at_once()
    {
        // Footmen on hold fire as the targets: peasants would run from it.
        using var d = new SimDriver(
            TestMap(32, 20, Unit("west.footman", 0, 10, 10), Unit("west.footman", 1, 11, 10), Unit("west.footman", 1, 11, 12)),
            ruleset: Base);
        EntityId footman = OfType(d.World, "west.footman", 0).Single();
        EntityId first = OfType(d.World, "west.footman", 1).Single(p => d.PositionOf(p).Y < 11 * Tile);
        EntityId second = OfType(d.World, "west.footman", 1).Single(p => d.PositionOf(p).Y > 11 * Tile);
        d.Order(1, CommandKind.SetStance, [first, second], arg0: (int)CombatStance.HoldFire);
        d.World.Healths.Get(first).Current = 10;
        d.Order(0, CommandKind.Attack, [footman], target: first);
        d.RunUntil(() => !d.World.Entities.IsAlive(first), 400);
        Assert.False(d.World.Entities.IsAlive(first));

        d.Step(); // the tick after the blow: no wait for the next scan
        Assert.Equal(second.Value, d.World.Combats.Get(footman).Target);
    }

    [Fact]
    public void A_unit_hit_from_beyond_its_neighbours_sight_calls_them_to_help()
    {
        // The archer shoots the near footman from 7 tiles; the far footman stands 3 tiles behind it, 10 tiles from the
        // archer and beyond its own sight of 6: only the call for help brings it.
        using var d = new SimDriver(
            TestMap(40, 20, Unit("west.footman", 0, 10, 10), Unit("west.footman", 0, 7, 10), Unit("west.archer", 1, 17, 10)),
            ruleset: Base);
        EntityId near = OfType(d.World, "west.footman").Single(f => d.PositionOf(f).X > 9 * Tile);
        EntityId far = OfType(d.World, "west.footman").Single(f => d.PositionOf(f).X < 9 * Tile);
        EntityId archer = OfType(d.World, "west.archer").Single();
        d.Order(1, CommandKind.Attack, [archer], target: near);
        d.RunUntil(() => d.Events.Any(e => e.Event.Kind == SimEventKind.Damaged && e.Event.Entity == near), 400);
        d.Step();

        Assert.Equal(archer.Value, d.World.Combats.Get(near).Target);
        Assert.Equal(archer.Value, d.World.Combats.Get(far).Target);
    }

    [Fact]
    public void Guards_stand_within_three_tiles_of_what_they_guard_not_against_it()
    {
        using var d = new SimDriver(
            TestMap(40, 20, Structure("west.house", 0, 20, 10), Unit("west.footman", 0, 6, 10), Unit("west.footman", 0, 23, 10)),
            ruleset: Base);
        EntityId house = OfType(d.World, "west.house").Single();
        EntityId walker = OfType(d.World, "west.footman").Single(f => d.PositionOf(f).X < 16 * Tile);
        EntityId close = OfType(d.World, "west.footman").Single(f => d.PositionOf(f).X > 16 * Tile);
        Position before = d.PositionOf(close);
        d.Order(0, CommandKind.Follow, [walker, close], target: house);
        d.RunUntil(() => false, 400);

        int away = Systems.Interaction.TilesFrom(d.World, d.PositionOf(walker), house);
        Assert.InRange(away, 3, 4); // it stopped once within three tiles of the house's rect grown by one, four of its walls
        Assert.Equal(before, d.PositionOf(close)); // already within three tiles: it guards from where it stands
        Assert.Equal(MotionOrder.Follow, d.MotionOf(walker).Order);
    }

    [Fact]
    public void A_site_nobody_has_begun_can_be_guarded()
    {
        // The sixth play-test: guarding a site of 1 HP turned into a move.
        using var d = new SimDriver(TestMap(40, 20, Unit("west.peon", 0, 4, 4), Unit("west.footman", 0, 6, 10)), ruleset: Base);
        EntityId peon = OfType(d.World, "west.peon").Single();
        EntityId footman = OfType(d.World, "west.footman").Single();
        d.Order(0, CommandKind.Build, [peon], 30 * Tile, 10 * Tile, arg0: (ushort)d.World.Ruleset.EntityTypeId("west.house"));
        d.Order(0, CommandKind.Stop, [peon]);
        d.Step();
        EntityId site = OfType(d.World, "west.house").Single();
        Assert.Equal(0, d.World.Constructions.Get(site).ProgressMs);
        d.Order(0, CommandKind.Follow, [footman], target: site);
        d.Step();

        Assert.Equal(MotionOrder.Follow, d.MotionOf(footman).Order);
        Assert.Equal(site.Value, d.MotionOf(footman).FollowTarget);
    }
    [Fact]
    public void Knights_with_no_place_left_at_a_house_take_the_house_beside_it()
    {
        // The eighth play-test: in a fight among buildings some knights stood behind the others round a barracks,
        // unable to reach it, while other enemies were near. Twenty-four knights attack a house with sixteen places
        // round it; a second house stands beside it. Those with no place, and those held off by the others, take the
        // second house.
        var objects = new System.Collections.Generic.List<MedievalWarfare.Content.Compiled.MapObject> { Structure("west.castle", 0, 2, 2), Structure("west.castle", 1, 40, 24), Structure("west.house", 1, 20, 14), Structure("west.house", 1, 25, 14) };
        for (int k = 0; k < 24; k++)
        {
            objects.Add(Unit("west.knight", 0, 10 + (k % 6), 12 + (k / 6)));
        }

        using var d = new SimDriver(TestMap(48, 32, [.. objects]), ruleset: Base);
        EntityId[] knights = [.. OfType(d.World, "west.knight")];
        EntityId[] houses = [.. OfType(d.World, "west.house", 1).OrderBy(h => d.PositionOf(h).X)];
        d.Order(0, CommandKind.Attack, knights, target: houses[0]);
        // Within six seconds (it took ten, until their walks gave up).
        d.RunUntil(() => knights.Count(k => d.World.Combats.Get(k).Target == houses[1].Value) >= 3, 120);
        Assert.True(knights.Count(k => d.World.Combats.Get(k).Target == houses[1].Value) >= 3,
            $"{knights.Count(k => d.World.Combats.Get(k).Target == houses[1].Value)} knights took the second house");
    }
}
