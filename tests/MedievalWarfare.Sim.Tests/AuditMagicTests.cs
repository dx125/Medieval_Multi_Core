using System.Linq;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Components;
using Xunit;
using static MedievalWarfare.Sim.Tests.CombatMagicFixtures;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>
/// The 2026-11-07 audit's magic and experience rules: Leadership's reach, mana that does not come back, and the
/// assassin's cloak kept on its own mana.
/// </summary>
public class AuditMagicTests
{
    // A footman made a assassin for the test: the assassin's cloak and a pool of 100 (ninja table max_mana).
    private static readonly Ruleset Ninjas = BaseWith("west.footman: { Spellcaster: { spells: [cloak] }, ManaPool: { max: 100 } }");

    private static int Mana(SimDriver d, EntityId e) => d.World.Manas.Get(e).MilliMana / 1000;

    private static void Cast(SimDriver d, EntityId caster, string spell, EntityId target = default)
        => d.Order(d.World.Identities.Get(caster).Owner, CommandKind.CastSpell, [caster], 0, 0, target, arg0: Spell(d.World.Ruleset, spell));

    [Fact]
    public void A_ninja_hides_for_50_mana_and_stays_hidden_paying_one_every_2_s_while_it_can()
    {
        using var d = new SimDriver(TestMap(24, 12, Unit("west.footman", 0, 4, 4)), ruleset: Ninjas);
        EntityId assassin = OfType(d.World, "west.footman").Single();
        d.World.Manas.Get(assassin).MilliMana = 54_000;
        Cast(d, assassin, "cloak");
        d.RunUntil(() => d.World.IsCloaked(assassin), 40);
        Assert.Equal(4, Mana(d, assassin)); // 50 paid; no mana comes back while it hides
        d.RunUntil(() => false, 4 * 40); // 8 s: four more payments
        Assert.True(d.World.IsCloaked(assassin));
        Assert.InRange(Mana(d, assassin), 0, 1);
        d.RunUntil(() => !d.World.IsCloaked(assassin), 200); // out of mana: seen again
        d.Step();
        Assert.Equal(0, d.World.Statuses.Has(assassin) ? d.World.Statuses.Get(assassin).CloakDrain : 0);
        int seen = Mana(d, assassin);
        d.RunUntil(() => false, 40);
        Assert.True(Mana(d, assassin) > seen); // and it regains mana again
    }

    [Fact]
    public void Frozen_or_stone_casters_and_a_healer_at_work_regain_no_mana()
    {
        using var d = new SimDriver(TestMap(32, 12, Unit("west.mage", 0, 4, 4), Unit("west.priest", 0, 4, 8), Unit("west.footman", 0, 6, 8)), ruleset: Base);
        EntityId mage = OfType(d.World, "west.mage").Single();
        EntityId priest = OfType(d.World, "west.priest").Single();
        EntityId footman = OfType(d.World, "west.footman").Single();
        d.World.Manas.Get(mage).MilliMana = 10_000;
        d.World.Statuses.Set(mage, new StatusEffects { FrozenUntil = 100_000 });
        d.RunUntil(() => false, 100);
        Assert.Equal(10, Mana(d, mage)); // frozen: none back

        Grant(d.World, 0, "tech_healing");
        d.World.Manas.Get(priest).MilliMana = 50_000;
        d.World.Healths.Get(footman).Current = 1;
        d.Order(0, CommandKind.SetStance, [footman], arg0: (int)CombatStance.HoldFire);
        Cast(d, priest, "spell_heal", footman);
        d.RunUntil(() => d.World.Casters.Get(priest).Phase != CastPhase.None, 40);
        int before = d.World.Manas.Get(priest).MilliMana;
        d.Step();
        Assert.True(d.World.Manas.Get(priest).MilliMana <= before); // healing with the mana for it: nothing comes back
    }

    [Fact]
    public void Leadership_reaches_units_below_level_11_closer_than_the_heros_sight()
    {
        Ruleset rules = BaseWith("west.footman: { Armament: { attack: 100 } }\ncombat: { heroLevel: 1 }");
        using var d = new SimDriver(
            TestMap(64, 16, Structure("west.castle", 1, 14, 5), Unit("west.footman", 0, 12, 7), Unit("west.archer", 0, 11, 7), Unit("west.archer", 0, 11, 9), Unit("west.archer", 0, 50, 7)),
            ruleset: rules);
        Grant(d.World, 0, "tech_learning");
        Grant(d.World, 0, "tech_heroism");
        Grant(d.World, 0, "tech_nobility");
        EntityId footman = OfType(d.World, "west.footman").Single();
        EntityId[] archers = [.. OfType(d.World, "west.archer").OrderBy(a => d.PositionOf(a).X).ThenBy(a => d.PositionOf(a).Y)];
        d.Order(0, CommandKind.SetStance, archers, arg0: (int)CombatStance.HoldFire);
        d.World.Experiences.Get(archers[1]).Level = 11; // a veteran learns nothing from it
        ExperienceTests.Kills(d, footman, 1);
        Assert.True(d.World.IsHero(footman));
        int[] before = [.. archers.Select(a => d.World.Experiences.Get(a).Xp)];
        ExperienceTests.Kills(d, footman, 1);
        Assert.Equal(1, d.World.Experiences.Get(archers[0]).Xp - before[0]); // near, below level 11
        Assert.Equal(0, d.World.Experiences.Get(archers[1]).Xp - before[1]); // level 11
        Assert.Equal(0, d.World.Experiences.Get(archers[2]).Xp - before[2]); // beyond the hero's sight
    }
}
