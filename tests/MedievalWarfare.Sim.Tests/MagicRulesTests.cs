using System.Linq;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Events;
using Xunit;
using static MedievalWarfare.Sim.Tests.CombatMagicFixtures;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>Rules of the magic chapter that were implemented without a test naming them.</summary>
public class MagicRulesTests
{
    [Fact]
    public void Raise_dead_raises_the_dead_men_but_never_a_destroyed_building()
    {
        using var d = new SimDriver(
            TestMap(32, 16, Unit("west.mage", 0, 4, 4), Unit("west.peon", 1, 8, 4), Structure("west.house", 1, 8, 7)),
            ruleset: Base);
        EntityId mage = OfType(d.World, "west.mage").Single();
        d.Order(1, CommandKind.DebugKill, [OfType(d.World, "west.peon").Single(), OfType(d.World, "west.house").Single()]);
        d.Step();
        Assert.Empty(OfType(d.World, "west.house"));
        Grant(d.World, 0, "tech_necromancy");
        d.Order(0, CommandKind.CastSpell, [mage], arg0: Spell(d.World.Ruleset, "raisedead"));
        d.RunUntil(() => d.Count(SimEventKind.SpellCast) == 1, 200);
        Assert.Single(OfType(d.World, "common.skeleton", 0)); // the peasant's body; the house's ruin raises nothing
    }
}
