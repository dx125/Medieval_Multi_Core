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

/// <summary> detection with stream E's cloaking and holders: a detector sees cloaked units near it, not from inside a holder.</summary>
public class DetectionTests
{
    // Test rules: player 1's peasants detect cloaked units within 6 tiles (the base detectors are spies and ninjas).
    private static readonly Ruleset Rules = BaseWith("west.peon: { Detector: { radius: 6 } }");

    [Fact]
    public void A_detector_reveals_a_cloaked_unit_but_not_from_inside_a_holder()
    {
        using var d = new SimDriver(
            TestMap(40, 12, Unit("west.mage", 0, 2, 4), Unit("west.footman", 0, 8, 4), Unit("west.peon", 1, 10, 4), Structure("west.castle", 1, 11, 2)),
            ruleset: Rules);
        World w = d.World;
        EntityId mage = OfType(w, "west.mage").Single();
        EntityId footman = OfType(w, "west.footman", 0).Single();
        EntityId detector = OfType(w, "west.peon", 1).Single();
        d.Order(0, CommandKind.SetStance, [mage, footman], arg0: (int)CombatStance.HoldFire);
        d.Order(0, CommandKind.CastSpell, [mage], target: footman, arg0: Spell(Rules, "spell_cloak"));
        d.RunUntil(() => w.IsCloaked(footman), 200);
        d.Step();
        Assert.True(w.IsConcealed(footman));
        Assert.True(w.Visibility.CanSee(w, 1, footman)); // the peasant two tiles away detects it

        d.Order(1, CommandKind.Board, [detector], target: OfType(w, "west.castle", 1).Single());
        d.RunUntil(() => w.IsHeld(detector), 1200);
        d.Step();
        Assert.True(w.IsCloaked(footman));
        Assert.False(w.Visibility.CanSee(w, 1, footman)); // garrisoned (the castle centre is within 6 tiles), the detector sees nothing
    }

    [Fact]
    public void Uncloak_makes_a_cloaked_unit_visible_again_at_once()
    {
        using var d = new SimDriver(TestMap(40, 12, Unit("west.mage", 0, 2, 4), Unit("west.footman", 0, 8, 4)), ruleset: Rules);
        World w = d.World;
        EntityId mage = OfType(w, "west.mage").Single();
        EntityId footman = OfType(w, "west.footman", 0).Single();
        d.Order(0, CommandKind.SetStance, [mage, footman], arg0: (int)CombatStance.HoldFire);
        d.Order(0, CommandKind.CastSpell, [mage], target: footman, arg0: Spell(Rules, "spell_cloak"));
        d.RunUntil(() => w.IsCloaked(footman), 200);

        d.Order(1, CommandKind.Uncloak, [footman]); // not the owner's
        d.Step();
        Assert.True(w.IsCloaked(footman));
        d.Order(0, CommandKind.Uncloak, [footman]);
        d.Step();
        Assert.False(w.IsCloaked(footman));
        d.Order(0, CommandKind.Uncloak, [footman]); // nothing to drop
        d.Step();
        Assert.Equal([CommandRejection.NoValidEntities, CommandRejection.NoValidEntities], d.Rejections());
    }
}
