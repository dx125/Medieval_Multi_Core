using System;
using System.Collections.Generic;
using System.Linq;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Systems;
using Xunit;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>The owner's check of 2026-10-21: every bonus a technology gives reaches the units and buildings it is
/// for, only for the kingdom that researched it, and the mechanics read it. The base ruleset's own effects are
/// checked, not test copies of them.
/// </summary>
public class TechnologyEffectTests
{
    private const int Tile = Map.MapState.UnitsPerTile;

    // Effects whose targets the data does not have: iron rocks. The synthetic tables have no monks either; the local
    // test on the engine's data (OriginTechnologyTests) checks those.
    private static readonly HashSet<(string Technology, ModifierStat Stat)> KnownEmpty =
        [
            ("tech_ironplus", ModifierStat.CarryCapacity), ("tech_meditation", ModifierStat.Cost), ("tech_philosophy", ModifierStat.StartingLevel),
            ("tech_horsemanship", ModifierStat.Cost), ("tech_ridinghorses", ModifierStat.Attack), ("tech_ridinghorses", ModifierStat.Defence), // no horse archers or heavy cavalry in the synthetic tables
        ];

    public static TheoryData<string> EffectTechnologies()
    {
        var data = new TheoryData<string>();
        foreach (TechnologyDefinition t in Base.Technologies.Where(t => !t.Effects.IsEmpty))
        {
            data.Add(t.Key);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EffectTechnologies))]
    public void Every_effect_of_a_technology_changes_its_targets_for_the_kingdom_that_researched_it(string key)
    {
        TechnologyDefinition tech = Base.Technologies[Base.TechnologyId(key)];
        using var d = new SimDriver(TestMap(32, 12, Structure("west.castle", 0, 2, 2), Structure("west.castle", 1, 20, 2)), ruleset: Base);
        var probes = new List<(ModifierDefinition Effect, ushort Type, int Before)>();
        foreach (ModifierDefinition effect in tech.Effects)
        {
            if (effect.Types.IsEmpty)
            {
                Assert.Contains((key, effect.Stat), KnownEmpty);
                continue;
            }

            foreach (ushort type in effect.Types)
            {
                probes.Add((effect, type, d.World.Stats.Apply(0, effect.Stat, type, 1000)));
            }
        }

        ResearchTests.Grant(d, 0, Base, key);
        d.Step();
        foreach ((ModifierDefinition effect, ushort type, int before) in probes)
        {
            int after = d.World.Stats.Apply(0, effect.Stat, type, 1000);
            int sign = Math.Sign(effect.Add != 0 ? effect.Add : effect.BasisPoints);
            Assert.True(Math.Sign(after - before) == sign, $"{key} {effect.Stat} on {Base.EntityTypes[type].Key}: {before} -> {after}");
            Assert.Equal(before, d.World.Stats.Apply(1, effect.Stat, type, 1000)); // the other kingdom did not research it
        }
    }

    [Theory]
    [InlineData("tech_temperiron", ModifierStat.Attack, "west.footman", "west.archer")]
    [InlineData("tech_crossbow", ModifierStat.Attack, "west.archer", "west.footman")]
    [InlineData("tech_scalearmor", ModifierStat.Defence, "west.footman", "west.knight")]
    [InlineData("tech_engineering", ModifierStat.Attack, "common.catapult", "west.footman")]
    [InlineData("tech_feudalism", ModifierStat.Cost, "west.peon", "west.footman")]
    [InlineData("tech_woodplus", ModifierStat.CarryCapacity, "common.tree", "common.res_gold")]
    [InlineData("tech_goldplus", ModifierStat.CarryCapacity, "common.res_gold", "common.tree")]
    [InlineData("tech_architecture", ModifierStat.BuildRate, "west.house", "west.footman")]
    [InlineData("tech_fanaticism", ModifierStat.Resistance, "west.castle", "west.footman")]
    [InlineData("tech_gunpowder", ModifierStat.Attack, "common.tower_stone2", "common.tower_stone")]
    [InlineData("tech_tradetaxes", ModifierStat.Income, "west.market", "west.castle")]
    [InlineData("tech_banking", ModifierStat.Income, "west.market", "west.castle")]
    [InlineData("tech_medicine", ModifierStat.AbilityRange, "west.priest", "west.mage")]
    [InlineData("tech_landingtactics", ModifierStat.HolderCapacity, "common.galleon", "west.castle")]
    public void Technologies_reach_the_units_and_buildings_they_are_for(string technology, ModifierStat stat, string hit, string missed)
    {
        TechnologyDefinition tech = Base.Technologies[Base.TechnologyId(technology)];
        ModifierDefinition effect = tech.Effects.First(e => e.Stat == stat);
        Assert.True(effect.AppliesTo(Id(hit)), $"{technology} should reach {hit}");
        Assert.False(effect.AppliesTo(Id(missed)), $"{technology} should not reach {missed}");
    }

    [Fact]
    public void Medicine_lets_priests_heal_from_farther()
    {
        using var d = new SimDriver(TestMap(32, 12, Structure("west.castle", 0, 2, 2), Unit("west.priest", 0, 10, 6)), ruleset: Base);
        EntityId priest = OfType(d.World, "west.priest").Single();
        SpellDefinition heal = Base.Spells[Base.SpellId("spell_heal")];
        int before = MagicSystem.RangeOf(d.World, priest, heal);
        ResearchTests.Grant(d, 0, Base, "tech_medicine");
        d.Step();
        Assert.True(MagicSystem.RangeOf(d.World, priest, heal) > before);
    }

    [Fact]
    public void Trade_taxes_and_banking_raise_the_profit_of_a_delivery_at_a_market()
    {
        using var d = new SimDriver(TestMap(48, 12, Structure("west.castle", 0, 2, 2), Structure("west.market", 0, 40, 2)), ruleset: Base);
        EntityId market = OfType(d.World, "west.market").Single();
        int Profit() => TradeSystem.ProfitOf(d.World, 0, 100, 2 * Tile, 2 * Tile, market);
        int plain = Profit();
        Assert.True(plain > 0);
        ResearchTests.Grant(d, 0, Base, "tech_tradetaxes");
        d.Step();
        int taxed = Profit();
        ResearchTests.Grant(d, 0, Base, "tech_banking");
        d.Step();
        Assert.True(taxed > plain, $"{plain} -> {taxed}");
        Assert.True(Profit() > taxed, $"{taxed} -> {Profit()}");
    }

    [Fact]
    public void Concentration_brings_mana_back_faster()
    {
        int ManaAfter(bool concentration)
        {
            using var d = new SimDriver(TestMap(32, 12, Structure("west.castle", 0, 2, 2), Unit("west.mage", 0, 10, 6)), ruleset: Base);
            if (concentration)
            {
                ResearchTests.Grant(d, 0, Base, "tech_concentration");
            }

            EntityId mage = OfType(d.World, "west.mage").Single();
            d.World.IsLocked = false;
            d.World.Manas.Get(mage).MilliMana = 0;
            d.World.IsLocked = true;
            d.RunUntil(() => false, 400);
            return d.World.Manas.Get(mage).MilliMana;
        }

        Assert.True(ManaAfter(true) > ManaAfter(false));
    }

    [Fact]
    public void Fanaticism_makes_the_kingdoms_buildings_harder_to_capture()
    {
        // Resistance mainly makes capture harder. Against blows it changes little: RESISTANCE 40 with the
        // scale of 1000 lowers a footman's 9 by under 1 %.
        int CaptureTicks(bool fanaticism)
        {
            using var d = new SimDriver(
                TestMap(48, 16, Structure("west.castle", 1, 40, 2), Structure("west.house", 1, 14, 4), Unit("west.peon", 0, 12, 4), Unit("west.peon", 0, 12, 5)),
                ruleset: Base);
            if (fanaticism)
            {
                ResearchTests.Grant(d, 1, Base, "tech_fanaticism");
            }

            EntityId house = OfType(d.World, "west.house").Single();
            d.Order(0, CommandKind.Capture, [.. OfType(d.World, "west.peon")], target: house);
            return d.RunUntil(() => d.Count(Events.SimEventKind.Captured) == 1, 3000);
        }

        int plain = CaptureTicks(false);
        int fanatic = CaptureTicks(true);
        Assert.True(fanatic > plain, $"captured in {plain} ticks without Fanaticism, {fanatic} with it");
    }
}
