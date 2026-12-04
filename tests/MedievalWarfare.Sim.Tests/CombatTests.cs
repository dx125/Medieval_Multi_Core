using System;
using System.Collections.Generic;
using System.Linq;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Core.Hashing;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Components;
using MedievalWarfare.Sim.Events;
using MedievalWarfare.Sim.Map;
using Xunit;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>Combat: damage, swing cycle, acquisition, deaths and corpses, determinism.</summary>
public class CombatTests
{
    private static MapData Battlefield() => TestMap(
        40,
        20,
        [
            .. Enumerable.Range(0, 6).Select(i => Unit("west.footman", 0, 6 + (i % 2), 7 + (i / 2) * 2)),
            .. Enumerable.Range(0, 3).Select(i => Unit("west.archer", 0, 4, 8 + (i * 2))),
            .. Enumerable.Range(0, 7).Select(i => Unit("west.footman", 1, 30 + (i % 2), 6 + (i / 2) * 2)),
            .. Enumerable.Range(0, 2).Select(i => Unit("west.maceman", 1, 33, 8 + (i * 2))),
        ]);

    [Fact]
    public void Damage_is_the_attack_grown_by_its_bonus_squared_over_attack_plus_defence_with_a_minimum()
    {
        // A² / (A + D). archer (7) vs footman (defence 2), the bonuses table arrow_unit vs footman -25%: A = 5,
        // 25 / 7 = 3. footman (9) vs knight (defence 5), footman vs mounted +55%: A = 13, 169 / 18 = 9. peon (3) vs knight:
        // 9 / 8 = 1.
        using var d = new SimDriver(
            TestMap(24, 12, Unit("west.archer", 0, 4, 4), Unit("west.footman", 1, 8, 4), Unit("west.footman", 0, 4, 8), Unit("west.knight", 1, 5, 8), Unit("west.peon", 0, 6, 9)),
            ruleset: Base);
        EntityId archer = OfType(d.World, "west.archer").Single();
        EntityId enemyFootman = OfType(d.World, "west.footman", 1).Single();
        EntityId footman = OfType(d.World, "west.footman", 0).Single();
        EntityId knight = OfType(d.World, "west.knight").Single();
        EntityId peon = OfType(d.World, "west.peon").Single();
        d.Order(0, CommandKind.Attack, [archer], target: enemyFootman);
        d.Order(0, CommandKind.Attack, [footman, peon], target: knight);
        d.RunUntil(() => false, 200);

        var byAttacker = d.Events.Where(e => e.Event.Kind == SimEventKind.Damaged).GroupBy(e => e.Event.X).ToDictionary(g => g.Key, g => g.Select(x => x.Event.Arg).Distinct().ToArray());
        Assert.Equal([3], byAttacker[archer.Index]);
        Assert.Equal([9], byAttacker[footman.Index]);
        Assert.Equal([1], byAttacker[peon.Index]);
    }

    [Fact]
    public void Hits_follow_the_swing_cycle()
    {
        // A footman next to an enemy footman on hold fire: one hit per 1,000 ms (RATE 6), the
        // first after the 500 ms hit delay, each as hard as the first, until it falls.
        using var d = new SimDriver(TestMap(16, 8, Unit("west.footman", 0, 4, 4), Unit("west.footman", 1, 5, 4)), ruleset: Base);
        EntityId footman = OfType(d.World, "west.footman", 0).Single();
        EntityId target = OfType(d.World, "west.footman", 1).Single();
        d.Order(1, CommandKind.SetStance, [target], arg0: (int)CombatStance.HoldFire);
        int hp = d.World.Healths.Get(target).Current;
        d.Order(0, CommandKind.Attack, [footman], target: target);
        d.RunUntil(() => !d.World.Entities.IsAlive(target), 800);
        var hits = d.Events.Where(e => e.Event.Kind == SimEventKind.Damaged && e.Event.X == footman.Index).ToArray();
        int[] hitTicks = [.. hits.Select(e => e.Tick)];
        Assert.True(hitTicks.Length >= 5);
        for (int i = 1; i < hitTicks.Length; i++)
        {
            Assert.Equal(20, hitTicks[i] - hitTicks[i - 1]);
        }

        // Every blow deals the same A² / (A + D); a corpse decal that never blocks.
        int blow = hits[0].Event.Arg;
        Assert.All(hits, h => Assert.Equal(blow, h.Event.Arg));
        Assert.Equal((hp + blow - 1) / blow, hitTicks.Length);
        Assert.Equal(1, d.Count(SimEventKind.Killed));
        Assert.Equal(1, d.World.Decals.Count);
        Assert.Equal(0, d.World.Map.ObstacleVersion);
    }

    [Fact]
    public void Idle_soldiers_acquire_enemies_in_sight_and_peasants_do_not()
    {
        using var d = new SimDriver(
            TestMap(32, 12, Unit("west.footman", 0, 4, 4), Unit("west.peon", 0, 4, 8), Unit("west.footman", 1, 8, 4), Unit("west.peon", 1, 8, 8)),
            ruleset: Base);
        d.RunUntil(() => false, 20);
        EntityId footman = OfType(d.World, "west.footman", 0).Single();
        EntityId peon = OfType(d.World, "west.peon", 0).Single();
        Assert.Equal(OfType(d.World, "west.footman", 1).Single().Value, d.World.Combats.Get(footman).Target);
        Assert.Equal(CombatMode.Auto, d.World.Combats.Get(footman).Mode);
        Assert.Equal(0u, d.World.Combats.Get(peon).Target);
    }

    [Fact]
    public void An_auto_acquired_target_is_dropped_beyond_the_rulesets_leash()
    {
        // Code review 2026-10 (item 16, rules as data): the leash (twice the sight) was a constant in CombatSystem; it is
        // gameplay.autoChaseLeashPercent now. A knight outruns the footman that acquired it: base gives up, a mod with
        // a 100-sight leash keeps chasing.
        Assert.Equal(200, Base.Gameplay.AutoChaseLeashPercent);
        foreach ((Ruleset rules, bool chases) in new[] { (Base, false), (BaseWith("gameplay: { autoChaseLeashPercent: 10000 }"), true) })
        {
            using var d = new SimDriver(TestMap(80, 12, Unit("west.footman", 0, 4, 5), Unit("west.knight", 1, 9, 5)), ruleset: rules);
            EntityId footman = OfType(d.World, "west.footman").Single();
            EntityId knight = OfType(d.World, "west.knight").Single();
            d.RunUntil(() => d.World.Combats.Get(footman).Target == knight.Value, 40);
            Assert.Equal(knight.Value, d.World.Combats.Get(footman).Target);
            d.Order(1, CommandKind.Move, [knight], (78 * Tile) + (Tile / 2), (5 * Tile) + (Tile / 2));
            d.RunUntil(() => false, 900);
            Assert.Equal(chases, d.World.Combats.Get(footman).Target == knight.Value);
        }
    }

    [Fact]
    public void A_move_advance_fights_on_the_way_and_then_reaches_its_destination()
    {
        using var d = new SimDriver(TestMap(40, 12, Unit("west.footman", 0, 3, 5), Unit("west.peon", 1, 14, 5)), ruleset: Base);
        EntityId footman = OfType(d.World, "west.footman").Single();
        EntityId peon = OfType(d.World, "west.peon").Single();
        d.Order(0, CommandKind.Move, [footman], (34 * Tile) + (Tile / 2), (5 * Tile) + (Tile / 2), flags: CommandFlags.Ctrl);
        d.RunUntil(() => !d.World.Entities.IsAlive(peon), 1500);
        Assert.False(d.World.Entities.IsAlive(peon));
        d.RunUntil(() => d.World.Combats.Get(footman).Mode == CombatMode.None, 1500);
        Position at = d.PositionOf(footman);
        Assert.InRange(at.X / Tile, 32, 36);
        Assert.Equal(CombatMode.None, d.World.Combats.Get(footman).Mode);

        // A plain move ignores enemies it passes (the peasant two tiles beside the way is in sight).
        using var e = new SimDriver(TestMap(40, 12, Unit("west.footman", 0, 3, 5), Unit("west.peon", 1, 14, 7)), ruleset: Base);
        EntityId walker = OfType(e.World, "west.footman").Single();
        e.MoveToTile(0, [walker], 34, 5);
        e.RunUntil(() => !e.IsMoving(walker) || e.World.Combats.Get(walker).Target != 0, 1500);
        Assert.Equal(0u, e.World.Combats.Get(walker).Target);
        Assert.InRange(e.PositionOf(walker).X / Tile, 32, 36);
    }

    [Fact]
    public void A_plain_move_goes_around_an_enemy_in_its_way()
    {
        // Owner decision: a plain move blocked by an enemy tries to get around it first.
        using var d = new SimDriver(TestMap(40, 12, Unit("west.footman", 0, 3, 5), Unit("west.peon", 1, 14, 5)), ruleset: Base);
        EntityId footman = OfType(d.World, "west.footman").Single();
        EntityId peon = OfType(d.World, "west.peon").Single();
        d.MoveToTile(0, [footman], 34, 5);
        d.RunUntil(() => !d.IsMoving(footman), 1500);
        Assert.InRange(d.PositionOf(footman).X / Tile, 32, 36);
        Assert.True(d.World.Entities.IsAlive(peon));
        Assert.Equal(0, d.Count(SimEventKind.Blocked));
    }

    [Fact]
    public void A_move_sneak_passes_enemies_and_leaves_them_alone_after_it_arrives_but_fights_back_when_hit()
    {
        // An enemy peasant stands where a plain move would end: the footman would pick it once it stands still.
        foreach (bool sneak in new[] { true, false })
        {
            using var d = new SimDriver(TestMap(40, 12, Unit("west.footman", 0, 3, 5), Unit("west.peon", 1, 20, 7)), ruleset: Base);
            EntityId footman = OfType(d.World, "west.footman").Single();
            EntityId peon = OfType(d.World, "west.peon").Single();
            d.Order(1, CommandKind.SetStance, [peon], arg0: (int)CombatStance.HoldFire);
            d.Order(0, CommandKind.Move, [footman], (18 * Tile) + (Tile / 2), (5 * Tile) + (Tile / 2), flags: sneak ? CommandFlags.Alt : CommandFlags.None);
            d.RunUntil(() => !d.IsMoving(footman), 1500);
            d.RunUntil(() => false, 100);
            Assert.Equal(sneak ? 0u : peon.Value, d.World.Combats.Get(footman).Target);
            if (!sneak)
            {
                continue;
            }

            // Hit by the peasant, it fights back.
            Assert.Equal(CombatMode.Sneak, d.World.Combats.Get(footman).Mode);
            d.Order(1, CommandKind.Attack, [peon], target: footman);
            d.RunUntil(() => d.World.Combats.Get(footman).Target == peon.Value, 400);
            Assert.Equal(peon.Value, d.World.Combats.Get(footman).Target);
        }
    }

    [Fact]
    public void A_catapult_stone_hurts_the_shooters_own_units_where_it_lands()
    {
        // The help (WI_SIEGE_WEAPON): siege weapons inflict damage on all units, not only on enemy ones.
        using var d = new SimDriver(TestMap(40, 12, Unit("common.catapult", 0, 4, 5), Unit("west.footman", 1, 14, 5), Unit("west.footman", 0, 14, 6)), ruleset: Base);
        EntityId catapult = OfType(d.World, "common.catapult").Single();
        EntityId enemy = OfType(d.World, "west.footman", 1).Single();
        EntityId own = OfType(d.World, "west.footman", 0).Single();
        d.Order(1, CommandKind.SetStance, [enemy], arg0: (int)CombatStance.HoldFire);
        d.Order(0, CommandKind.SetStance, [own], arg0: (int)CombatStance.HoldFire);
        d.Order(0, CommandKind.Attack, [catapult], target: enemy);
        d.RunUntil(() => d.World.Healths.Get(own).Current < d.World.Healths.Get(own).Max, 1500);
        Assert.True(d.World.Healths.Get(own).Current < d.World.Healths.Get(own).Max);
    }

    [Fact]
    public void A_cannon_ball_on_a_building_hurts_the_peasants_round_its_corner_and_its_own_side()
    {
        // The owner: in the engine, peasants repairing a tower under a catapult's or a cannon ship's fire were
        // hurt. the ball lands on the building's first tile, hurts what holds it, and half its
        // attack to everything else meeting the 5 x 5 tiles round that tile, of any kingdom.
        EntityTypeDefinition house = Base.EntityTypes[Base.EntityTypeId("west.house")];
        int hx = 12, hy = 4, w = house.FootprintWidth, h = house.FootprintHeight;
        using var d = new SimDriver(
            TestMap(32, 16,
            [
                Structure("common.tower_stone2", 1, 4, 4), Structure("west.house", 0, hx, hy),
                Unit("west.peon", 0, hx - 1, hy), // beside the corner it lands on
                Unit("west.peon", 0, hx + Math.Max(w, 3), hy + Math.Max(h, 3)), // by the far corner, out of the square
                Unit("west.footman", 1, hx - 2, hy + 2), // the tower's own, in the square
            ]),
            ruleset: Base);
        EntityId tower = OfType(d.World, "common.tower_stone2").Single();
        EntityId target = OfType(d.World, "west.house").Single();
        EntityId[] peasants = [.. OfType(d.World, "west.peon")];
        EntityId own = OfType(d.World, "west.footman").Single();
        d.Order(0, CommandKind.SetStance, peasants, arg0: (int)CombatStance.HoldFire);
        d.Order(1, CommandKind.SetStance, [own], arg0: (int)CombatStance.HoldFire);
        d.Order(1, CommandKind.Attack, [tower], target: target);
        d.RunUntil(() => Hp(target) < d.World.Healths.Get(target).Max, 3000);
        d.Step();
        Assert.True(Hp(target) < d.World.Healths.Get(target).Max);
        Assert.True(Hp(peasants[0]) < d.World.Healths.Get(peasants[0]).Max);
        Assert.Equal(d.World.Healths.Get(peasants[1]).Max, Hp(peasants[1]));
        Assert.True(Hp(own) < d.World.Healths.Get(own).Max);

        int Hp(EntityId e) => d.World.Healths.Get(e).Current;
    }

    [Fact]
    public void A_stone_on_an_empty_tile_hurts_nobody_and_a_bolt_only_what_stands_on_its_tile()
    {
        // a shell whose tile is empty when it lands hurts nobody, not even beside it; a ballista's bolt hurts
        // what stands on its tile only. The synthetic tables have no ballista: an archer shoots bolts.
        Ruleset rules = BaseWith("west.archer: { Armament: { projectile: bolt } }");
        using var d = new SimDriver(TestMap(40, 12, Unit("common.catapult", 0, 4, 5), Unit("west.archer", 0, 8, 8), Unit("west.footman", 1, 14, 6), Unit("west.footman", 1, 14, 8), Unit("west.footman", 1, 15, 8)), ruleset: rules);
        EntityId catapult = OfType(d.World, "common.catapult").Single();
        EntityId ballista = OfType(d.World, "west.archer").Single();
        EntityId[] enemies = [.. OfType(d.World, "west.footman")];
        d.Order(1, CommandKind.SetStance, enemies, arg0: (int)CombatStance.HoldFire);
        d.Order(0, CommandKind.SetStance, [catapult, ballista], arg0: (int)CombatStance.HoldFire);
        d.Order(0, CommandKind.AttackGround, [catapult], (14 * Tile) + (Tile / 2), (5 * Tile) + (Tile / 2));
        d.RunUntil(() => d.Count(SimEventKind.ProjectileLaunched) >= 1, 1500);
        d.RunUntil(() => false, 200);
        Assert.Equal(d.World.Healths.Get(enemies[0]).Max, d.World.Healths.Get(enemies[0]).Current); // a tile from where it fell

        d.Order(0, CommandKind.Stop, [catapult]);
        d.Order(0, CommandKind.Attack, [ballista], target: enemies[1]);
        d.RunUntil(() => d.World.Healths.Get(enemies[1]).Current < d.World.Healths.Get(enemies[1]).Max, 1500);
        Assert.True(d.World.Healths.Get(enemies[1]).Current < d.World.Healths.Get(enemies[1]).Max);
        Assert.Equal(d.World.Healths.Get(enemies[2]).Max, d.World.Healths.Get(enemies[2]).Current); // the tile beside
    }

    [Fact]
    public void Shift_adds_waypoints_walked_in_order_with_their_own_mode_and_a_plain_order_drops_them()
    {
        using var d = new SimDriver(TestMap(40, 16, Unit("west.footman", 0, 3, 3)), ruleset: Base);
        EntityId u = OfType(d.World, "west.footman").Single();
        static int C(int tile) => (tile * Tile) + (Tile / 2);
        d.Order(0, CommandKind.Move, [u], C(12), C(3));
        d.Order(0, CommandKind.Move, [u], C(12), C(12), flags: CommandFlags.Queue);
        d.Order(0, CommandKind.Move, [u], C(3), C(12), flags: CommandFlags.Queue | CommandFlags.Alt); // the last leg sneaks
        d.Step();
        Assert.Equal(2, d.World.WaypointQueues.Get(u).Count);

        var stops = new List<(int X, int Y, CombatMode Mode)>();
        int arrived = 0;
        d.RunUntil(() =>
        {
            if (d.Count(SimEventKind.Arrived) > arrived)
            {
                arrived = d.Count(SimEventKind.Arrived);
                Position p = d.PositionOf(u);
                stops.Add((p.X / Tile, p.Y / Tile, d.World.Combats.Get(u).Mode));
            }

            return arrived >= 3;
        }, 4000);
        Assert.Equal(3, stops.Count);
        Assert.InRange(stops[0].X, 11, 13);
        Assert.InRange(stops[0].Y, 2, 4);
        Assert.InRange(stops[1].X, 11, 13);
        Assert.InRange(stops[1].Y, 11, 13);
        Assert.Equal(CombatMode.Sneak, stops[1].Mode); // set when it leaves for the last point
        Assert.InRange(stops[2].X, 2, 4);
        Assert.InRange(stops[2].Y, 11, 13);
        Assert.False(d.World.WaypointQueues.Has(u));

        // A plain order drops what is queued.
        d.Order(0, CommandKind.Move, [u], C(20), C(12));
        d.Order(0, CommandKind.Move, [u], C(20), C(3), flags: CommandFlags.Queue);
        d.Step();
        Assert.True(d.World.WaypointQueues.Has(u));
        d.Order(0, CommandKind.Stop, [u]);
        d.Step();
        Assert.False(d.World.WaypointQueues.Has(u));
    }

    [Fact]
    public void Towers_and_warships_fire_on_their_own_period_not_their_table_rate()
    {
        // 0x4dba30, 0x4e8f00: an arrow tower every 1000 ms, a cannon tower and a galleon every 3000 ms (20 and
        // 60 ticks).
        using var d = new SimDriver(
            AsciiMap(
                ["......................~~~~~~", "......................~~~~~~", "......................~~~~~~", "......................~~~~~~", "......................~~~~~~", "......................~~~~~~", "......................~~~~~~", "......................~~~~~~"],
                Structure("common.tower_stone", 1, 2, 1), Structure("common.tower_stone2", 1, 2, 5), Unit("common.galleon", 1, 24, 3),
                Structure("west.castle", 0, 12, 2)),
            ruleset: BaseWith("west.castle: { Health: { max: 100000 } }"));
        EntityId keep = OfType(d.World, "common.tower_stone").Single();
        EntityId cannon = OfType(d.World, "common.tower_stone2").Single();
        EntityId galleon = OfType(d.World, "common.galleon").Single();
        EntityId castle = OfType(d.World, "west.castle").Single();
        d.Order(1, CommandKind.Attack, [keep, cannon, galleon], target: castle);
        d.RunUntil(() => false, 400);
        foreach ((EntityId shooter, int period) in new[] { (keep, 20), (cannon, 60), (galleon, 60) })
        {
            int[] hits = [.. d.Events.Where(e => e.Event.Kind == SimEventKind.Damaged && e.Event.Entity == castle && e.Event.X == shooter.Index).Select(e => e.Tick)];
            Assert.True(hits.Length >= 3, $"{d.World.TypeOf(shooter).Key} hit {hits.Length} times");
            Assert.All(hits.Zip(hits.Skip(1)), p => Assert.Equal(period, p.Second - p.First));
        }
    }

    [Fact]
    public void A_move_advance_answers_a_tower_that_outranges_its_sight_and_a_plain_move_does_not()
    {
        // A stone tower shoots knights (sight 5) passing 10 tiles away.
        foreach (bool advance in new[] { true, false })
        {
            using var d = new SimDriver(TestMap(40, 16, Structure("common.tower_stone", 1, 20, 1), Unit("west.knight", 0, 3, 12)), ruleset: Base);
            EntityId footman = OfType(d.World, "west.knight").Single();
            EntityId tower = OfType(d.World, "common.tower_stone").Single();
            d.Order(0, CommandKind.Move, [footman], (37 * Tile) + (Tile / 2), (12 * Tile) + (Tile / 2), flags: advance ? CommandFlags.Ctrl : CommandFlags.None);
            d.RunUntil(() => !d.World.Entities.IsAlive(footman) || (!d.IsMoving(footman) && d.World.Combats.Get(footman).Target == 0), 3000);
            Assert.True(d.Count(SimEventKind.Damaged) > 0, "the tower never fired");
            Assert.Equal(advance, d.Events.Any(e => e.Event.Kind == SimEventKind.Damaged && e.Event.Entity == tower));
        }
    }

    [Fact]
    public void A_guard_fights_on_the_way_and_keeps_guarding_after_the_fight()
    {
        // Owner play-test 2026-10-20: "guard" did nothing. A footman guards a peasant that walks towards an enemy.
        using var d = new SimDriver(TestMap(48, 12, Unit("west.footman", 0, 3, 5), Unit("west.peon", 0, 5, 5), Unit("west.peon", 1, 28, 5)), ruleset: Base);
        World w = d.World;
        EntityId guard = OfType(w, "west.footman").Single(); // the enemy within the guard's sight (6 tiles) of where it stops
        EntityId ward = OfType(w, "west.peon", 0).Single();
        EntityId enemy = OfType(w, "west.peon", 1).Single();
        d.Order(0, CommandKind.Follow, [guard], 0, 0, target: ward);
        d.MoveToTile(0, [ward], 26, 5);
        d.RunUntil(() => !w.Entities.IsAlive(enemy), 3000);
        Assert.False(w.Entities.IsAlive(enemy), "the guard never fought");
        Motion m = w.Motions.Get(guard);
        Assert.Equal((MotionOrder.Follow, ward.Value), (m.Order, m.FollowTarget));
    }

    [Fact]
    public void Units_strike_and_deliver_at_a_buildings_wall_not_a_tile_away()
    {
        // Owner play-test 2026-10-20: soldiers hit buildings and peasants unloaded a tile away from what they
        // touched.
        using var d = new SimDriver(
            TestMap(40, 24, [Structure("west.castle", 1, 20, 8), Structure("west.castle", 0, 2, 2), Structure("common.tree", 0, 18, 18), Unit("west.footman", 0, 4, 10), Unit("west.peon", 0, 12, 18)]),
            ruleset: Base);
        World w = d.World;
        EntityId enemy = OfType(w, "west.castle", 1).Single();
        EntityId own = OfType(w, "west.castle", 0).Single();
        EntityId footman = OfType(w, "west.footman").Single();
        EntityId peon = OfType(w, "west.peon").Single();
        d.Order(0, CommandKind.Attack, [footman], 0, 0, target: enemy);
        d.Order(0, CommandKind.Harvest, [peon], 0, 0, target: OfType(w, "common.tree").Single());
        double struck = -1, delivered = -1;
        for (int t = 0; t < 4000 && (struck < 0 || delivered < 0); t++)
        {
            d.Step();
            foreach (var e in d.Events.Where(e => e.Tick == w.Tick.Value - 1))
            {
                if (struck < 0 && e.Event.Kind == SimEventKind.Damaged && e.Event.Entity == enemy)
                {
                    Position p = w.Positions.Get(footman);
                    struck = Math.Sqrt(Systems.Interaction.DistanceSquaredTo(w, p.X, p.Y, enemy)) / Tile;
                }

                if (delivered < 0 && e.Event.Kind == SimEventKind.ResourceDelivered && e.Event.Entity == peon)
                {
                    Position p = w.Positions.Get(peon);
                    delivered = Math.Sqrt(Systems.Interaction.DistanceSquaredTo(w, p.X, p.Y, own)) / Tile;
                }
            }
        }

        // Next to the wall: in a tile beside the footprint (a side tile's centre is 0.5 tiles out, a corner tile's 0.71);
        // before, the reach let them stop 1.2 tiles out.
        Assert.InRange(struck, 0, 0.9);
        Assert.InRange(delivered, 0, 0.9);
    }

    [Fact]
    public void A_unit_with_no_way_past_an_enemy_stops_and_fights_it()
    {
        // A one-tile corridor through a cliff wall, held by an enemy: no alternative, so the soldier stops (Blocked)
        // and, idle, acquires the blocker; a move-advance engages it at once.
        string wall = "####################.###################";
        string open = "........................................";
        string[] rows = [open, open, open, open, wall, wall, wall, open, open, open, open, open];
        foreach (bool advance in new[] { false, true })
        {
            using var d = new SimDriver(AsciiMap(rows, Unit("west.footman", 0, 20, 1), Unit("west.peon", 1, 20, 5)), ruleset: Base);
            EntityId footman = OfType(d.World, "west.footman").Single();
            EntityId peon = OfType(d.World, "west.peon").Single();
            d.Order(0, CommandKind.Move, [footman], (20 * Tile) + (Tile / 2), (10 * Tile) + (Tile / 2), flags: advance ? CommandFlags.Ctrl : CommandFlags.None);
            d.RunUntil(() => !d.World.Entities.IsAlive(peon), 2000);
            Assert.False(d.World.Entities.IsAlive(peon));
            Assert.Equal(advance ? 0 : 1, d.Count(SimEventKind.Blocked));
            Assert.Equal(1, d.Events.Count(x => x.Event.Kind == SimEventKind.Killed && x.Event.X == footman.Index));
        }
    }

    [Fact]
    public void Soldiers_destroy_a_building_which_frees_its_tiles_and_leaves_a_ruin_not_a_corpse()
    {
        using var d = new SimDriver(
            TestMap(24, 12, [Structure("west.house", 1, 12, 4), .. Enumerable.Range(0, 4).Select(i => Unit("west.footman", 0, 4, 3 + i))]),
            ruleset: Base);
        EntityId house = OfType(d.World, "west.house").Single();
        EntityId[] squad = [.. OfType(d.World, "west.footman")];
        d.Order(0, CommandKind.Attack, squad, target: house);
        d.RunUntil(() => !d.World.Entities.IsAlive(house), 2000);
        Assert.False(d.World.Entities.IsAlive(house));
        // A building has no defence, and its RESISTANCE is against capture: the footman's 9 per hit.
        Assert.Equal([9], d.Events.Where(e => e.Event.Kind == SimEventKind.Damaged).Select(e => e.Event.Arg).Distinct());
        Assert.True(d.World.Map.IsPassable(Locomotor.Foot, 12, 4));
        Assert.Equal(1, d.World.Decals.Count); //: a ruin decal that never blocks, no corpse
        Assert.Equal(DecalKind.Ruin, d.World.Decals[0].Kind);
        d.Step();
        Assert.All(squad, s => Assert.Equal(0u, d.World.Combats.Get(s).Target));
    }

    [Fact]
    public void Ten_footmen_destroy_an_enemy_barracks_in_bounded_time()
    {
        // Barracks (synthetic): 1,250 HP and no defence: 9 per hit, a hit per second per footman, then fire helps.
        using var d = new SimDriver(
            TestMap(32, 16, [Structure("west.barrack", 1, 18, 6), .. Enumerable.Range(0, 10).Select(i => Unit("west.footman", 0, 6 + (i % 2), 3 + i))]),
            ruleset: Base);
        EntityId barracks = OfType(d.World, "west.barrack").Single();
        d.Order(0, CommandKind.Attack, [.. OfType(d.World, "west.footman")], target: barracks);
        int ticks = d.RunUntil(() => !d.World.Entities.IsAlive(barracks), 2400);
        Assert.False(d.World.Entities.IsAlive(barracks));
        Assert.Equal([9], d.Events.Where(e => e.Event.Kind == SimEventKind.Damaged).Select(e => e.Event.Arg).Distinct());
        Assert.InRange(ticks, 200, 600); // ~14 s of hitting plus the walk; under 30 s
    }

    [Fact]
    public void Two_squads_fight_to_a_deterministic_outcome_on_any_worker_count()
    {
        (ulong stream1, string outcome1) = Fight(workers: 1);
        (ulong stream4, string outcome4) = Fight(workers: 4);
        Assert.Equal(stream1, stream4);
        Assert.Equal(outcome1, outcome4);
        Assert.Contains("winner", outcome1, StringComparison.Ordinal);
    }

    [Fact]
    public void A_fight_restored_from_a_snapshot_continues_identically()
    {
        using var reference = NewFight(1);
        var hashes = new List<ulong>();
        int firstKill = -1;
        for (int t = 0; t < 1500; t++)
        {
            hashes.Add(reference.Step().StateHash);
            if (firstKill < 0 && reference.Count(SimEventKind.Killed) > 0)
            {
                firstKill = t;
            }
        }

        Assert.True(firstKill > 0, "nobody died");

        // Snapshot in the middle of the fight (swings and chases in progress), restore with another worker count.
        using var first = NewFight(1);
        int split = firstKill + 5;
        for (int t = 0; t <= split; t++)
        {
            first.Step();
        }

        byte[] snapshot = first.Sim.CaptureSnapshot();
        using Simulation restored = Simulation.Restore(snapshot, Base, first.World.Map.Data, workerCount: 3);
        Assert.Equal(first.Sim.ComputeFullHash(), restored.ComputeFullHash());
        Assert.Contains(restored.World.Combats.Components.ToArray(), c => c.HitInMs >= 0 || c.Target != 0);
        var empty = new CommandList();
        for (int t = split + 1; t < 1500; t++)
        {
            Assert.Equal(hashes[t], restored.Tick(empty).StateHash);
        }
    }

    private static SimDriver NewFight(int workers)
    {
        var d = new SimDriver(Battlefield(), workers: workers, ruleset: Base);
        // Both sides move-advance to the middle.
        d.Order(0, CommandKind.Move, [.. OfType(d.World, "west.footman", 0), .. OfType(d.World, "west.archer", 0)], 20 * Tile, 10 * Tile, flags: CommandFlags.Ctrl);
        d.Order(1, CommandKind.Move, [.. OfType(d.World, "west.footman", 1), .. OfType(d.World, "west.maceman", 1)], 20 * Tile, 10 * Tile, flags: CommandFlags.Ctrl);
        return d;
    }

    private static (ulong Stream, string Outcome) Fight(int workers)
    {
        using SimDriver d = NewFight(workers);
        var stream = new StateHasher();
        int alive0 = 0;
        int alive1 = 0;
        for (int t = 0; t < 3000; t++)
        {
            TickResult r = d.Step();
            stream.Add(r.StateHash).Add(r.FullHash ?? 0UL);
            alive0 = d.World.Combats.Entities.ToArray().Count(e => d.World.Identities.Get(e).Owner == 0);
            alive1 = d.World.Combats.Entities.ToArray().Count(e => d.World.Identities.Get(e).Owner == 1);
            if (alive0 == 0 || alive1 == 0)
            {
                break;
            }
        }

        Assert.True(alive0 == 0 || alive1 == 0, $"the fight did not end: {alive0} vs {alive1}");
        Assert.Equal(d.Count(SimEventKind.Killed), d.World.Decals.Count); // one corpse per fallen unit
        string outcome = $"winner {(alive0 > 0 ? 0 : 1)} with {Math.Max(alive0, alive1)} left after tick {d.World.Tick.Value}, hash {d.Sim.ComputeFullHash():X16}";
        return (stream.GetCurrentHash(), outcome);
    }
}
