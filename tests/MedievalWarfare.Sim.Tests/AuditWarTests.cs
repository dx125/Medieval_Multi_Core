using System.Linq;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Components;
using MedievalWarfare.Sim.Events;
using MedievalWarfare.Sim.Systems;
using Xunit;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>The 2026-11-07 audit's war and score rules: the pikeman's counter-blow, the peasant that fights back or
/// runs, and the engine's score.
/// </summary>
public class AuditWarTests
{
    private static int Hp(SimDriver d, EntityId e) => d.World.Healths.Get(e).Current;

    [Fact]
    public void A_pikeman_left_standing_by_a_hand_to_hand_blow_strikes_back_at_once_but_not_at_a_pikeman_or_an_arrow()
    {
        using var d = new SimDriver(
            TestMap(32, 12, Unit("west.footman", 0, 4, 2), Unit("west.pikeman", 1, 5, 2), Unit("west.pikeman", 0, 4, 6), Unit("west.pikeman", 1, 5, 6), Unit("west.archer", 0, 4, 10), Unit("west.pikeman", 1, 8, 10)),
            ruleset: Base);
        EntityId footman = OfType(d.World, "west.footman").Single();
        EntityId archer = OfType(d.World, "west.archer").Single();
        EntityId[] enemies = [.. OfType(d.World, "west.pikeman", 1).OrderBy(p => d.PositionOf(p).Y)];
        EntityId ownPikeman = OfType(d.World, "west.pikeman", 0).Single();
        d.Order(1, CommandKind.SetStance, enemies, arg0: (int)CombatStance.HoldFire);
        d.Order(0, CommandKind.Attack, [footman], target: enemies[0]);
        d.Order(0, CommandKind.Attack, [ownPikeman], target: enemies[1]);
        d.Order(0, CommandKind.Attack, [archer], target: enemies[2]);
        int footmanHp = Hp(d, footman), pikemanHp = Hp(d, ownPikeman), archerHp = Hp(d, archer);
        d.RunUntil(() => Hp(d, enemies[0]) < d.World.Healths.Get(enemies[0]).Max && Hp(d, enemies[2]) < d.World.Healths.Get(enemies[2]).Max, 200);
        Assert.True(Hp(d, footman) < footmanHp); // struck back the moment the blow landed, though on hold fire
        d.RunUntil(() => Hp(d, enemies[1]) < d.World.Healths.Get(enemies[1]).Max, 200);
        Assert.Equal(pikemanHp, Hp(d, ownPikeman)); // a pikeman's blow is not answered
        Assert.Equal(archerHp, Hp(d, archer)); // nor an arrow
    }

    [Fact]
    public void A_peasant_hit_at_work_runs_from_a_stronger_attacker_rests_and_goes_back_to_its_tree()
    {
        using var d = new SimDriver(
            TestMap(40, 16, Structure("west.castle", 0, 2, 2), Unit("west.peon", 0, 20, 8), Tree(21, 8), Unit("west.footman", 1, 24, 8)),
            ruleset: Base);
        EntityId peon = OfType(d.World, "west.peon").Single();
        EntityId footman = OfType(d.World, "west.footman").Single();
        d.Order(1, CommandKind.SetStance, [footman], arg0: (int)CombatStance.HoldFire);
        d.Order(0, CommandKind.Harvest, [peon], target: OfType(d.World, "common.tree").Single());
        d.RunUntil(() => d.World.Workers.Get(peon).Phase == WorkerPhase.Gathering, 200);
        d.Order(1, CommandKind.Attack, [footman], target: peon);
        d.RunUntil(() => Hp(d, peon) < d.World.Healths.Get(peon).Max, 200);
        d.Order(1, CommandKind.Stop, [footman]);
        d.Step();
        Assert.Equal(CombatMode.Flee, d.World.Combats.Get(peon).Mode);
        Assert.Equal(WorkerTask.Harvest, d.World.Workers.Get(peon).Task); // the work waits
        Assert.Equal(WorkerPhase.ToNode, d.World.Workers.Get(peon).Phase); // the load half cut is lost
        d.RunUntil(() => d.World.Combats.Get(peon).Mode == CombatMode.Flee && d.World.Combats.Get(peon).ChaseTick >= 0, 200);
        Position rest = d.PositionOf(peon);
        Assert.Equal(15, rest.X / Tile); // five tiles straight away from the footman
        int rested = d.World.Tick.Value;
        d.RunUntil(() => d.World.Combats.Get(peon).Mode == CombatMode.None, 200);
        Assert.InRange(d.World.Tick.Value - rested, 59, 61); // 3 s of rest
        d.RunUntil(() => d.World.Workers.Get(peon).Phase == WorkerPhase.Gathering, 400); // back at its tree
    }

    [Fact]
    public void A_peasant_fights_back_an_attacker_no_stronger_than_itself()
    {
        using var d = new SimDriver(TestMap(32, 12, Unit("west.peon", 0, 10, 6), Unit("west.peon", 1, 11, 6)), ruleset: Base);
        EntityId mine = OfType(d.World, "west.peon", 0).Single();
        EntityId theirs = OfType(d.World, "west.peon", 1).Single();
        Assert.Equal(CombatSystem.Strength(d.World, mine), CombatSystem.Strength(d.World, theirs));
        d.Order(1, CommandKind.Attack, [theirs], target: mine);
        d.RunUntil(() => Hp(d, mine) < d.World.Healths.Get(mine).Max, 200);
        d.Step();
        Assert.Equal(theirs.Value, d.World.Combats.Get(mine).Target);
        Assert.Equal(CombatMode.Auto, d.World.Combats.Get(mine).Mode);
        d.RunUntil(() => Hp(d, theirs) < d.World.Healths.Get(theirs).Max, 200);
    }

    [Fact]
    public void A_kingdom_scores_for_what_it_kills_and_for_the_gold_it_takes_from_a_mine()
    {
        using var d = new SimDriver(
            TestMap(40, 20, Structure("west.castle", 0, 2, 2), Unit("west.peon", 0, 14, 6), Structure("common.res_gold", MapObject.Nature, 18, 6), Unit("west.footman", 0, 29, 14), Unit("west.footman", 1, 30, 14), Structure("west.house", 1, 30, 16)),
            ruleset: Base);
        EntityId peon = OfType(d.World, "west.peon").Single();
        EntityId soldier = OfType(d.World, "west.footman", 0).Single();
        EntityId enemy = OfType(d.World, "west.footman", 1).Single();
        EntityId house = OfType(d.World, "west.house", 1).Single();
        d.Order(0, CommandKind.SetStance, [soldier], arg0: (int)CombatStance.HoldFire);
        d.Order(1, CommandKind.SetStance, [enemy], arg0: (int)CombatStance.HoldFire);
        d.Order(0, CommandKind.Harvest, [peon], target: OfType(d.World, "common.res_gold").Single());
        d.RunUntil(() => d.World.Workers.Get(peon).CarryAmount > 0, 600);
        int load = d.World.Workers.Get(peon).CarryAmount;
        Assert.Equal(load, d.World.Kingdoms[0].Score); // as the load is taken, before it is delivered
        d.World.Healths.Get(enemy).Current = 1;
        d.World.Healths.Get(house).Current = 1;
        d.Order(0, CommandKind.Attack, [soldier], target: enemy);
        d.Order(0, CommandKind.Attack, [soldier], target: house, flags: CommandFlags.Queue);
        d.RunUntil(() => d.Count(SimEventKind.Killed) == 2, 600);
        Assert.Equal(load + 100 + 300, d.World.Kingdoms[0].Score); // 100 for the footman, 300 for the house
        Assert.Equal((load + 400 + 50) / 100, VictorySystem.Score(d.World.Kingdoms[0]));
    }
}
