using System.Linq;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Components;
using MedievalWarfare.Sim.Events;
using MedievalWarfare.Sim.Systems;
using Xunit;
using static MedievalWarfare.Sim.Tests.CombatMagicFixtures;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>The spells' magnitudes from the engine.
/// </summary>
public class SpellMagnitudeTests
{
    private const int Tile = SimDriver.Tile;

    private static void Apply(SimDriver d, string spell, EntityId caster, EntityId target)
    {
        Position at = d.PositionOf(target);
        MagicSystem.ApplyEffect(d.World, Spell(d.World.Ruleset, spell), caster, d.World.Identities.Get(caster).Owner, target, at.X, at.Y, []);
    }

    [Fact]
    public void Freeze_holds_every_unit_within_three_tiles_for_twenty_seconds_without_defence_and_hurts_but_never_kills()
    {
        using var d = new SimDriver(
            TestMap(32, 12, Unit("west.mage", 0, 2, 2), Unit("west.footman", 1, 10, 4), Unit("west.footman", 0, 12, 4), Unit("west.footman", 1, 14, 4), Unit("west.footman", 1, 20, 4)),
            ruleset: Base);
        EntityId mage = OfType(d.World, "west.mage").Single();
        EntityId[] f = [.. OfType(d.World, "west.footman").OrderBy(e => d.PositionOf(e).X)];
        d.World.Healths.Get(f[2]).Current = 10;
        Apply(d, "spell_freeze", mage, f[1]);
        Assert.All(f[..3], e => Assert.False(d.World.CanAct(e))); // own units too
        Assert.True(d.World.CanAct(f[3])); // 8 tiles away
        Assert.Equal(0, CombatStats.Defence(d.World, f[0], d.World.TypeOf(f[0])));
        Assert.Equal(70 - 40, Hp(d, f[0]));
        Assert.Equal(1, Hp(d, f[2])); // never killed
        d.RunUntil(() => d.World.CanAct(f[0]), 1000);
        Assert.InRange(d.World.Tick.Value, (20_000 / 50) - 2, (20_000 / 50) + 2);
    }

    [Fact]
    public void Bless_adds_five_attack_to_the_friendly_units_within_four_tiles()
    {
        using var d = new SimDriver(
            TestMap(32, 12, Unit("west.priest", 0, 2, 2), Unit("west.footman", 0, 10, 4), Unit("west.footman", 0, 13, 4), Unit("west.footman", 1, 11, 5), Unit("west.footman", 0, 20, 4)),
            ruleset: Base);
        EntityId priest = OfType(d.World, "west.priest").Single();
        EntityId[] own = [.. OfType(d.World, "west.footman", 0).OrderBy(e => d.PositionOf(e).X)];
        EntityId enemy = OfType(d.World, "west.footman", 1).Single();
        int Attack(EntityId e) => CombatStats.Attack(d.World, e, d.World.TypeOf(e), d.World.TypeOf(e).Traits.Armament!);
        int before = Attack(own[0]);
        Apply(d, "spell_bless", priest, own[0]);
        Assert.Equal(before + 5, Attack(own[0]));
        Assert.Equal(before + 5, Attack(own[1]));
        Assert.Equal(before, Attack(enemy));
        Assert.Equal(before, Attack(own[2])); // 10 tiles away
    }

    [Fact]
    public void Confusion_takes_every_unit_within_two_tiles_and_stone_lasts_two_to_five_minutes()
    {
        using var d = new SimDriver(
            TestMap(32, 12, Unit("west.mage", 0, 2, 2), Unit("west.footman", 1, 10, 4), Unit("west.footman", 1, 11, 5), Unit("west.footman", 1, 16, 4)),
            ruleset: Base);
        EntityId mage = OfType(d.World, "west.mage").Single();
        EntityId[] f = [.. OfType(d.World, "west.footman").OrderBy(e => d.PositionOf(e).X)];
        Apply(d, "spell_berserk", mage, f[0]);
        Assert.True(d.World.IsConfused(f[0]));
        Assert.True(d.World.IsConfused(f[1]));
        Assert.False(d.World.IsConfused(f[2]));

        Apply(d, "spell_turntostone", mage, f[2]);
        int ticks = d.World.Statuses.Get(f[2]).StoneUntil - d.World.Tick.Value;
        Assert.InRange(ticks, 120_000 / 50, 300_000 / 50);
    }

    [Fact]
    public void Raise_dead_raises_every_body_within_eight_tiles_of_the_caster()
    {
        using var d = new SimDriver(
            TestMap(40, 12, [Unit("west.mage", 0, 4, 4), .. Enumerable.Range(0, 7).Select(i => Unit("west.peon", 1, 6 + i, 3)), Unit("west.peon", 1, 30, 3)]),
            ruleset: Base);
        EntityId mage = OfType(d.World, "west.mage").Single();
        d.Order(1, CommandKind.DebugKill, [.. OfType(d.World, "west.peon")]);
        d.Step();
        Grant(d.World, 0, "tech_necromancy");
        d.Order(0, CommandKind.CastSpell, [mage], arg0: Spell(d.World.Ruleset, "raisedead"));
        d.RunUntil(() => d.Count(SimEventKind.SpellCast) == 1, 200);
        Assert.Equal(7, OfType(d.World, "common.skeleton", 0).Count()); // not the far one
    }
}
