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

/// <summary>Tournaments and Mastery, the Eastern ways of sharing experience, from the engine's
/// code. The synthetic tables have no Eastern civilization, so Western peasants and priests stand in for the pupils.
/// </summary>
public class TournamentsMasteryTests
{
    private static readonly Ruleset Pupils = BaseWith(
        "combat: { tournamentPupils: { classes: [peon, priest] } }\nspell_raiseexp: { Spell: { targets: { classes: [peon, monk, assassin, priest] } } }");

    [Fact]
    public void Every_75_points_the_kingdom_learns_teach_each_pupil_one_and_the_rest_is_lost()
    {
        using var d = new SimDriver(TestMap(32, 12, Unit("west.footman", 0, 4, 4), Unit("west.peon", 0, 8, 4), Unit("west.priest", 0, 10, 4), Unit("west.peon", 1, 20, 4)), ruleset: Pupils);
        World w = d.World;
        foreach (int player in new[] { 0, 1 })
        {
            Grant(w, player, "tech_learning");
        }

        EntityId footman = OfType(w, "west.footman").Single();
        EntityId peon = OfType(w, "west.peon", 0).Single();
        EntityId priest = OfType(w, "west.priest").Single();
        EntityId foreign = OfType(w, "west.peon", 1).Single();
        int Xp(EntityId e) => w.Experiences.Get(e).Xp;
        void Learn(int points)
        {
            w.Experiences.Get(footman).PendingXp += points;
            d.Step();
        }

        Learn(80); // no Tournaments yet
        Assert.Equal((0, 0), (Xp(peon), Xp(priest)));

        Grant(w, 0, "tech_jousting");
        Learn(74);
        Assert.Equal(74, w.Players[0].KungFuPool);
        Assert.Equal((0, 0), (Xp(peon), Xp(priest)));
        Learn(1);
        Assert.Equal(0, w.Players[0].KungFuPool);
        Assert.Equal((1, 1), (Xp(peon), Xp(priest)));
        Assert.Equal(0, Xp(foreign)); // another kingdom's

        Learn(300); // one lesson; what is over 75 is lost
        Assert.Equal(0, w.Players[0].KungFuPool);
        Assert.Equal((2, 2), (Xp(peon), Xp(priest)));
    }

    [Fact]
    public void A_priest_teaches_only_a_pupil_of_a_lower_level_than_its_own()
    {
        using var d = new SimDriver(TestMap(32, 12, Unit("west.priest", 0, 4, 4), Unit("west.peon", 0, 6, 4), Unit("west.footman", 0, 6, 6)), ruleset: Pupils);
        World w = d.World;
        Grant(w, 0, "tech_weapon_mastery");
        Grant(w, 0, "tech_heroism");
        EntityId priest = OfType(w, "west.priest").Single();
        EntityId peon = OfType(w, "west.peon").Single();
        EntityId footman = OfType(w, "west.footman").Single();
        d.Order(0, CommandKind.SetStance, [priest, peon, footman], arg0: (int)CombatStance.HoldFire);
        ushort spell = Spell(w.Ruleset, "spell_raiseexp");
        void Teach(EntityId pupil) => d.Order(0, CommandKind.CastSpell, [priest], 0, 0, pupil, arg0: spell);

        // A teacher of level 0 teaches nobody.
        Teach(peon);
        d.RunUntil(() => false, 40);
        Assert.Equal(0, d.Count(SimEventKind.SpellCast));

        w.Experiences.Get(priest).Level = 3;
        Teach(peon);
        d.RunUntil(() => d.Count(SimEventKind.SpellCast) == 1, 200);
        Assert.Equal(1, w.Experiences.Get(peon).Xp); // one point

        // Not a pupil of its kind: the footman learns nothing.
        d.RunUntil(() => false, 80);
        Teach(footman);
        d.RunUntil(() => false, 80);
        Assert.Equal(1, d.Count(SimEventKind.SpellCast));
        Assert.Equal(0, w.Experiences.Get(footman).Xp);

        // A pupil as high as its teacher is not taught.
        w.Experiences.Get(peon).Level = 3;
        Teach(peon);
        d.RunUntil(() => false, 80);
        Assert.Equal(1, d.Count(SimEventKind.SpellCast));
    }
}
