using System.Linq;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Events;
using MedievalWarfare.Sim.Systems;
using Xunit;
using static MedievalWarfare.Sim.Tests.CombatMagicFixtures;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>Healing, freezing, the curse and raise dead skip machines and the bodiless.</summary>
public class SpellsSkipMachinesTests
{
    private const int Tile = Map.MapState.UnitsPerTile;

    [Fact]
    public void Healing_and_freezing_do_not_take_on_a_machine()
    {
        using var d = new SimDriver(TestMap(32, 12, Unit("west.priest", 0, 4, 4), Unit("common.catapult", 0, 6, 4), Unit("west.footman", 0, 6, 6)), ruleset: Base);
        EntityId priest = OfType(d.World, "west.priest").Single();
        EntityId catapult = OfType(d.World, "common.catapult").Single();
        EntityId footman = OfType(d.World, "west.footman").Single();
        foreach (EntityId e in new[] { catapult, footman })
        {
            d.World.Healths.Get(e).Current = d.World.Healths.Get(e).Max / 2;
        }

        int catapultHp = Hp(d, catapult);
        int footmanHp = Hp(d, footman);
        MagicSystem.ApplyEffect(d.World, Spell(d.World.Ruleset, "spell_heal"), priest, 0, catapult, 0, 0, []);
        MagicSystem.ApplyEffect(d.World, Spell(d.World.Ruleset, "spell_heal"), priest, 0, footman, 0, 0, []);
        Assert.Equal(catapultHp, Hp(d, catapult));
        Assert.True(Hp(d, footman) > footmanHp);

        MagicSystem.ApplyEffect(d.World, Spell(d.World.Ruleset, "spell_freeze"), priest, 1, catapult, 0, 0, []);
        Assert.False(d.World.Statuses.Has(catapult));
    }

    [Fact]
    public void Raise_dead_leaves_the_bodies_of_machines_and_of_the_bodiless()
    {
        using var d = new SimDriver(
            TestMap(32, 12, Unit("west.mage", 0, 4, 4), Unit("west.peon", 1, 10, 3), Unit("common.brute", 1, 10, 4), Unit("common.catapult", 1, 10, 6)),
            ruleset: Base);
        EntityId mage = OfType(d.World, "west.mage").Single();
        d.Order(1, CommandKind.DebugKill, [.. OfType(d.World, "west.peon"), .. OfType(d.World, "common.brute"), .. OfType(d.World, "common.catapult")]);
        d.Step();
        int corpses = d.World.Decals.Count;
        Grant(d.World, 0, "tech_necromancy");
        d.Order(0, CommandKind.CastSpell, [mage], 10 * Tile, 4 * Tile, arg0: Spell(d.World.Ruleset, "raisedead"));
        d.RunUntil(() => d.Count(SimEventKind.SpellCast) == 1, 200);
        Assert.Single(OfType(d.World, "common.skeleton", 0)); // the peasant's body only
        Assert.Equal(corpses - 1, d.World.Decals.Count);
    }
}
