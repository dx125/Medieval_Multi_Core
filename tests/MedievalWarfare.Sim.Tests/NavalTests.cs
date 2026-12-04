using System;
using System.Linq;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Components;
using MedievalWarfare.Sim.Events;
using Xunit;
using static MedievalWarfare.Sim.Tests.CombatMagicFixtures;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>
/// Ships: docking to board, unload and be repaired, fishing, harbor
/// production, naval combat and exploring.
/// </summary>
public class NavalTests
{
    // Land (columns 0-11), a sea (12-27), land again (28-39).
    internal static readonly string[] Bay = [.. Enumerable.Repeat("............~~~~~~~~~~~~~~~~............", 16)];

    private static bool OnLand(SimDriver d, EntityId e) => d.World.Map.IsPassableAt(Locomotor.Foot, d.PositionOf(e).X, d.PositionOf(e).Y);

    [Fact]
    public void A_ship_at_sea_sails_to_the_shore_to_take_boarders()
    {
        using var d = new SimDriver(AsciiMap(Bay, [Unit("common.galleon", 0, 20, 12), .. Enumerable.Range(0, 3).Select(i => Unit("west.footman", 0, 4, 2 + i))]), ruleset: Base);
        EntityId ship = OfType(d.World, "common.galleon").Single();
        EntityId[] footmen = [.. OfType(d.World, "west.footman")];
        d.Order(0, CommandKind.Board, footmen, target: ship);
        d.Step();
        Assert.Equal(DockPurpose.Board, d.World.Dockings.Get(ship).Purpose);
        d.RunUntil(() => d.World.Holders.Get(ship).Count == 3, 1500);
        Assert.Equal(3, d.World.Holders.Get(ship).Count);
        Assert.InRange(d.PositionOf(ship).X / Tile, 12, 15); // it came to the west shore, next to them
        Assert.False(d.World.Dockings.Has(ship));
    }

    [Fact]
    public void Unloading_at_a_point_across_the_sea_sails_there_first()
    {
        using var d = new SimDriver(AsciiMap(Bay, [Unit("common.galleon", 0, 13, 4), .. Enumerable.Range(0, 3).Select(i => Unit("west.footman", 0, 10, 3 + i))]), ruleset: Base);
        EntityId ship = OfType(d.World, "common.galleon").Single();
        EntityId[] footmen = [.. OfType(d.World, "west.footman")];
        d.Order(0, CommandKind.Board, footmen, target: ship);
        d.RunUntil(() => d.World.Holders.Get(ship).Count == 3, 800);
        d.Order(0, CommandKind.Unload, [ship], 34 * Tile, 10 * Tile);
        d.Step();
        Assert.Equal(3, d.World.Holders.Get(ship).Count); // not here: there is no land of that side next to it
        Assert.Equal(DockPurpose.UnloadTo, d.World.Dockings.Get(ship).Purpose);
        d.RunUntil(() => d.World.Holders.Get(ship).Count == 0, 2000);
        Assert.InRange(d.PositionOf(ship).X / Tile, 24, 27); // the east shore
        d.RunUntil(() => !d.AnyMoving(footmen), 800);
        Assert.All(footmen, f => Assert.True(OnLand(d, f) && d.PositionOf(f).X / Tile >= 28, $"footman at {d.PositionOf(f).X / Tile}"));
        Assert.All(footmen, f => Assert.InRange(d.PositionOf(f).X / Tile, 31, 37));
    }

    [Fact]
    public void Unloading_at_sea_without_a_point_goes_to_the_nearest_shore()
    {
        using var d = new SimDriver(AsciiMap(Bay, [Unit("common.galleon", 0, 13, 4), Unit("west.footman", 0, 10, 4)]), ruleset: Base);
        EntityId ship = OfType(d.World, "common.galleon").Single();
        EntityId footman = OfType(d.World, "west.footman").Single();
        d.Order(0, CommandKind.Board, [footman], target: ship);
        d.RunUntil(() => d.World.IsHeld(footman), 800);
        d.Order(0, CommandKind.Move, [ship], 25 * Tile, 8 * Tile);
        d.RunUntil(() => !d.IsMoving(ship), 1200);
        d.Order(0, CommandKind.Unload, [ship]);
        d.RunUntil(() => !d.World.IsHeld(footman), 1200);
        Assert.False(d.World.IsHeld(footman));
        Assert.True(OnLand(d, footman));
        Assert.True(d.PositionOf(footman).X / Tile >= 28); // the east shore is the nearer one
    }

    [Fact]
    public void A_ship_comes_to_its_repairers()
    {
        // Patch notes 1.05-1.10: ship repair behaviour.
        using var d = new SimDriver(AsciiMap(Bay, Unit("common.galleon", 0, 20, 8), Unit("west.peon", 0, 6, 8)), ruleset: Base);
        EntityId ship = OfType(d.World, "common.galleon").Single();
        EntityId peon = OfType(d.World, "west.peon").Single();
        d.World.Players[0].Resources[Resource("wood")] = 5000;
        d.World.Players[0].Resources[Resource("food")] = 5000;
        ref Health h = ref d.World.Healths.Get(ship);
        h.Current = h.Max / 2;
        d.Order(0, CommandKind.Repair, [peon], target: ship);
        d.Step();
        Assert.Equal(DockPurpose.Repair, d.World.Dockings.Get(ship).Purpose);
        d.RunUntil(() => d.World.Healths.Get(ship).Current == d.World.Healths.Get(ship).Max, 6000);
        Assert.Equal(d.World.Healths.Get(ship).Max, d.World.Healths.Get(ship).Current);
        Assert.InRange(d.PositionOf(ship).X / Tile, 12, 15);
    }

    [Fact]
    public void Boats_fish_from_patch_to_patch_and_peasants_never_fish()
    {
        using var d = new SimDriver(
            AsciiMap(Bay, Structure("west.castle", 0, 0, 0), Structure("west.harbor", 0, 9, 6), Unit("common.fishing_boat", 0, 14, 7), Unit("west.peon", 0, 6, 12),
                new MapObject("common.fishpatch", MapObject.Nature, TileCenterOf(17), TileCenterOf(7)), new MapObject("common.fishpatch", MapObject.Nature, TileCenterOf(19), TileCenterOf(10)),
                Unit("common.cow", 0, 8, 12)),
            ruleset: Base);
        EntityId boat = OfType(d.World, "common.fishing_boat").Single();
        EntityId peon = OfType(d.World, "west.peon").Single();
        EntityId[] fish = [.. OfType(d.World, "common.fishpatch")];
        d.Order(0, CommandKind.Harvest, [peon], target: fish[0]);
        d.Step();
        Assert.Contains(CommandRejection.NoValidEntities, d.Rejections()); // a peasant cannot reach the sea

        d.World.ResourceStocks.Get(fish[0]).Amount = 25; // the first patch runs out after the first load
        d.Order(0, CommandKind.Harvest, [boat], target: fish[0]);
        d.RunUntil(() => d.Count(SimEventKind.ResourceDelivered) >= 3, 6000);
        Assert.Equal(3, d.Count(SimEventKind.ResourceDelivered));
        Assert.False(d.World.Entities.IsAlive(fish[0]) && d.World.ResourceStocks.Get(fish[0]).Amount > 0);
        Assert.True(d.World.ResourceStocks.Get(fish[1]).Amount < 333); // it went on to the next patch, not to the cow (fished, it did not grow)
        Assert.Equal(fish[1].Value, d.World.Workers.Get(boat).Target);
    }

    [Fact]
    public void A_harbor_trains_ships_onto_the_water()
    {
        using var d = new SimDriver(AsciiMap(Bay, Structure("west.castle", 0, 0, 0), Structure("west.harbor", 0, 9, 6)), ruleset: Base);
        Grant(d.World, 0, "tech_mapmaking");
        Grant(d.World, 0, "tech_usury");
        foreach (string r in new[] { "food", "wood", "gold", "stone" })
        {
            d.World.Players[0].Resources[Resource(r)] = 20_000;
        }

        EntityId harbor = OfType(d.World, "west.harbor").Single();
        foreach (string ship in new[] { "common.fishing_boat", "common.galleon", "common.xebec", "common.hulk" })
        {
            d.Order(0, CommandKind.Train, [harbor], arg0: Id(ship), arg1: 1);
        }

        d.Step();
        Assert.Empty(d.Rejections());
        d.RunUntil(() => OfType(d.World, "common.hulk").Any(), 12_000);
        foreach (string ship in new[] { "common.fishing_boat", "common.galleon", "common.xebec", "common.hulk" })
        {
            EntityId e = OfType(d.World, ship).Single();
            Assert.True(d.World.Map.IsPassableAt(Locomotor.Ship, d.PositionOf(e).X, d.PositionOf(e).Y), ship);
        }
    }

    [Fact]
    public void Soldiers_on_land_and_ships_do_not_chase_each_other_across_the_shore()
    {
        using var d = new SimDriver(AsciiMap(Bay, Unit("common.galleon", 1, 14, 8), Unit("west.footman", 0, 10, 8), Unit("west.archer", 0, 9, 3)), ruleset: Base);
        EntityId ship = OfType(d.World, "common.galleon").Single();
        EntityId footman = OfType(d.World, "west.footman").Single();
        EntityId archer = OfType(d.World, "west.archer").Single();
        d.Order(1, CommandKind.SetStance, [ship], arg0: (int)CombatStance.HoldFire);
        d.RunUntil(() => false, 200);
        Assert.Equal(0u, d.World.Combats.Get(footman).Target); // a swordsman cannot reach a ship
        Assert.False(d.IsMoving(footman));
        Assert.True(d.World.Healths.Get(ship).Current < d.World.Healths.Get(ship).Max); // the archer in range shoots it

        d.Order(1, CommandKind.SetStance, [ship], arg0: (int)CombatStance.Aggressive);
        d.Order(0, CommandKind.Move, [archer], 2 * Tile, 12 * Tile);
        d.RunUntil(() => false, 300);
        Assert.True(d.World.Map.IsPassableAt(Locomotor.Ship, d.PositionOf(ship).X, d.PositionOf(ship).Y));
        Assert.InRange(d.PositionOf(ship).X / Tile, 12, 16); // it fires at what it reaches but sails after nothing inland
    }

    [Theory]
    [InlineData(CombatStance.StandGround, false)]
    [InlineData(CombatStance.Aggressive, true)]
    public void A_ship_on_stand_ground_does_not_sail_after_enemies(CombatStance stance, bool chases)
    {
        // Patch notes: stand-ground/explore for ships. The enemy is in sight but out of range.
        EntityTypeDefinition galleon = Base.EntityTypes[Id("common.galleon")];
        int gap = (galleon.Traits.Armament!.RangeUnits / Tile) + 3;
        Assert.True(gap * Tile < galleon.Traits.SightUnits);
        string[] sea = [.. Enumerable.Repeat("........" + new string('~', 48) + "........", 12)];
        using var d = new SimDriver(AsciiMap(sea, Unit("common.galleon", 0, 12, 6), Unit("common.xebec", 1, 12 + gap, 6)), ruleset: Base);
        EntityId ship = OfType(d.World, "common.galleon").Single();
        EntityId enemy = OfType(d.World, "common.xebec").Single();
        d.Order(1, CommandKind.SetStance, [enemy], arg0: (int)CombatStance.HoldFire);
        d.Order(0, CommandKind.SetStance, [ship], arg0: (int)stance);
        d.Step();
        Position start = d.PositionOf(ship);
        d.RunUntil(() => false, 300);
        Assert.Equal(chases, d.PositionOf(ship).X != start.X);
        Assert.Equal(chases, d.World.Healths.Get(enemy).Current < d.World.Healths.Get(enemy).Max);
    }

    [Fact]
    public void Ships_explore_the_water_and_soldiers_the_land()
    {
        // Patch notes: stand-ground/explore for ships. A long sea between two shores.
        string[] sea = [.. Enumerable.Repeat("........" + new string('~', 104) + "........", 16)];
        using var d = new SimDriver(AsciiMap(sea, Unit("common.xebec", 0, 10, 2), Unit("west.footman", 0, 2, 2)), ruleset: Base);
        EntityId ship = OfType(d.World, "common.xebec").Single();
        EntityId footman = OfType(d.World, "west.footman").Single();
        d.Order(0, CommandKind.Explore, [ship, footman]);
        d.Step();
        Assert.Equal(2, d.World.Explorers.Count);
        bool shipOnWater = true;
        bool footmanOnLand = true;
        d.RunUntil(
            () =>
            {
                shipOnWater &= d.World.Map.IsPassableAt(Locomotor.Ship, d.PositionOf(ship).X, d.PositionOf(ship).Y);
                footmanOnLand &= OnLand(d, footman);
                return d.World.Explorers.Count == 0;
            },
            20_000);
        Assert.True(shipOnWater && footmanOnLand);
        Assert.Equal(0, d.World.Explorers.Count); // done: nothing left either can reach
        for (int x = 9; x < 111; x++)
        {
            Assert.True(d.World.Visibility.IsExplored(0, x, 8), $"sea tile {x} unexplored");
        }

        Assert.True(d.PositionOf(ship).X / Tile > 40); // it sailed out to see
    }

    [Fact]
    public void Explore_sends_the_unit_to_the_clicked_area_and_it_explores_there()
    {
        // Manual: Explore, then a click on the area to explore. A wide field: the area is the far east.
        string[] field = [.. Enumerable.Repeat(new string('.', 120), 40)];
        using var d = new SimDriver(AsciiMap(field, Unit("west.footman", 0, 4, 20)), ruleset: Base);
        EntityId footman = OfType(d.World, "west.footman").Single();
        d.Order(0, CommandKind.Explore, [footman], (100 * Tile) + (Tile / 2), (20 * Tile) + (Tile / 2), arg0: 1);
        d.RunUntil(() => d.World.Explorers.Count == 0, 20_000);
        Assert.Equal(0, d.World.Explorers.Count); // the area is explored: the order is done
        for (int x = 90; x < 110; x++)
        {
            Assert.True(d.World.Visibility.IsExplored(0, x, 20), $"tile {x} of the area unexplored");
        }

        Assert.False(d.World.Visibility.IsExplored(0, 60, 2), "it went to the area, not around itself");
        Assert.True(d.PositionOf(footman).X / Tile > 80);
    }

    [Fact]
    public void Landing_Tactics_adds_ship_room_once()
    {
        // Patch notes: ship storage double upgrade. Two harbors, a ship built before and one after.
        using var d = new SimDriver(AsciiMap(Bay, Structure("west.harbor", 0, 9, 2), Structure("west.harbor", 0, 9, 10), Unit("common.galleon", 0, 15, 4)), ruleset: Base);
        EntityId before = OfType(d.World, "common.galleon").Single();
        int room = d.World.HolderCapacity(before);
        Grant(d.World, 0, "tech_landingtactics");
        EntityId after = d.Spawn(Id("common.galleon"), 0, 15, 12);
        Assert.Equal(room * 3 / 2, d.World.HolderCapacity(before)); // 50 % more (help HT_USE_SHIPS), once (1.05)
        Assert.Equal(room * 3 / 2, d.World.HolderCapacity(after));
        byte[] snapshot = d.Sim.CaptureSnapshot();
        using Simulation restored = Simulation.Restore(snapshot, Base, d.Sim.World.Map.Data);
        Assert.Equal(room * 3 / 2, restored.World.HolderCapacity(after));
    }

    [Fact]
    public void Crusaders_who_die_inside_a_ship_end_the_crusade()
    {
        // Patch notes: crusade anchor updates when crusaders die inside ships/buildings.
        using var d = new SimDriver(AsciiMap(Bay, Structure("west.cathedral", 0, 2, 2), Unit("common.galleon", 0, 13, 8)), ruleset: Base);
        d.World.Players[0].Resources[Resource("gold")] = 5000;
        d.World.Players[0].Resources[Resource("food")] = 5000;
        EntityId cathedral = OfType(d.World, "west.cathedral").Single();
        EntityId ship = OfType(d.World, "common.galleon").Single();
        d.World.Players[0].Crusaders = 5; // as many as the ship holds
        d.Order(0, CommandKind.PreachCrusade, [cathedral], 9 * Tile, 8 * Tile);
        d.RunUntil(() => OfType(d.World, "west.crusader").Count() == 5, 100);
        EntityId[] crusaders = [.. OfType(d.World, "west.crusader")];
        d.Order(0, CommandKind.Board, crusaders, target: ship);
        d.RunUntil(() => d.World.Holders.Get(ship).Count == 5, 1500);
        Assert.Equal(5, d.World.Holders.Get(ship).Count);
        d.Order(0, CommandKind.Move, [ship], 20 * Tile, 8 * Tile);
        d.RunUntil(() => !d.IsMoving(ship), 1200);
        Assert.Equal(1, d.World.Crusades.Count); // the anchor stays while its crusaders live, aboard too
        d.Order(0, CommandKind.DebugKill, [ship]);
        d.Step();
        Assert.All(crusaders, c => Assert.False(d.World.Entities.IsAlive(c)));
        Assert.Equal(0, d.World.CrusaderLinks.Count);
        d.RunUntil(() => d.World.Crusades.Count == 0, 2000);
        Assert.Equal(0, d.World.Crusades.Count); // the anchor saw them die and went
        Assert.Equal(4, d.World.Players[0].Crusaders); // the kingdom gathers again from 4
    }

    private static int TileCenterOf(int tile) => SimDriver.TileCenter(tile);
}
