using System;
using System.Collections.Generic;
using System.Linq;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.Rules;
using Xunit;

namespace MedievalWarfare.Content.Tests;

/// <summary>
/// Technologies, upgrades, per-civ trees, research sites, modifiers and the traits compiled from the synthetic
/// tables.
/// </summary>
public class ResearchCompilerTests
{
    private static readonly Ruleset Base = SyntheticContent.CompileRuleset();

    private static EntityTypeDefinition Type(string key)
        => Base.EntityTypes[Base.EntityTypeId(key) is >= 0 and var id ? id : throw new InvalidOperationException($"no {key}")];

    private static ushort Tech(string key) => (ushort)(Base.TechnologyId(key) is >= 0 and var id ? id : throw new InvalidOperationException($"no {key}"));

    [Fact]
    public void Every_technology_and_upgrade_of_the_tables_compiles_in_key_order()
    {
        Assert.Equal(87, Base.Technologies.Count);
        Assert.Equal(12, Base.Upgrades.Count);
        Assert.Equal(Base.Technologies.Select(t => t.Key).OrderBy(k => k, StringComparer.Ordinal), Base.Technologies.Select(t => t.Key));
        Assert.All(Base.Technologies.Select((t, i) => (t, i)), x => Assert.Equal(x.i, x.t.Id));
        TechnologyDefinition fields = Base.Technologies[Tech("tech_fields")];
        Assert.Equal(10_003, fields.TimeMs); // invented: 10,003 ms + 1,000 per position in the synthetic list
        Assert.Equal(104, fields.Cost[Base.ResourceId("gold")]);
        Assert.Equal("Synthetic 0", fields.Name);
        Assert.Equal(["west", "south", "east", "common"], Base.Civilizations); // ruleset.civilizations, then the common key
        Assert.Equal((1 << 4) - 1, Base.HudResourceMask); // food, wood, stone, gold; iron hidden
    }

    [Fact]
    public void Prerequisites_come_from_the_tables_and_the_civilization_trees()
    {
        // TSV DEPENDS ON: pikemen need Halberd (any civ); the synthetic west tree: Halberd needs Scale Armor, knights a stable.
        EntityTraits pikeman = Type("west.pikeman").Traits;
        Assert.Contains(pikeman.Requirements, r => r.Civilization == string.Empty && r.Technologies.SequenceEqual([Tech("tech_halberd")]));
        TechnologyDefinition halberd = Base.Technologies[Tech("tech_halberd")];
        RequirementSet west = Assert.Single(halberd.Requirements);
        Assert.Equal("west", west.Civilization);
        Assert.Equal(new[] { Tech("tech_scalearmor") }, west.Technologies.ToArray());
        Assert.Contains(Type("west.knight").Traits.Requirements, r => r.Civilization == "west" && r.Types.Contains(Type("west.stable").Id));

        // The table names an unknown technology for cows; the tree's tech_livestock replaces it.
        EntityTraits cow = Type("common.cow").Traits;
        RequirementSet cowSet = Assert.Single(cow.Requirements);
        Assert.Equal(("west", false), (cowSet.Civilization, cowSet.Unsatisfiable));
        Assert.Equal(new[] { Tech("tech_livestock") }, cowSet.Technologies.ToArray());

        // Order gates (TECHTREE [orders]).
        Assert.Contains(Base.OrderGates, g => g.Order == "spell_heal" && g.Civilization == "west" && g.Technology == Tech("tech_healing"));
    }

    [Fact]
    public void Order_gates_are_found_without_allocating_and_near_misses_are_not()
    {
        Assert.NotEmpty(Base.OrderGates);
        foreach (OrderGate g in Base.OrderGates)
        {
            Assert.Equal(g.Technology, Base.OrderTechnology(g.Order, g.Civilization));
            Assert.Equal(-1, Base.OrderTechnology(g.Order + "x", g.Civilization));
            Assert.Equal(-1, Base.OrderTechnology(g.Order, g.Civilization + "x"));
            Assert.Equal(-1, Base.OrderTechnology(g.Order[..^1], g.Civilization));
            Assert.Equal(-1, Base.OrderTechnology(g.Order + "\n" + g.Civilization, string.Empty));
        }

        Assert.Equal(-1, Base.OrderTechnology(string.Empty, string.Empty));
        OrderGate first = Base.OrderGates[0];
        Base.OrderTechnology(first.Order, first.Civilization);
        Base.OrderTechnology("spell_nothing", "west"); // both paths warmed up (a cold miss failed once on a CI runner)
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            Base.OrderTechnology(first.Order, first.Civilization);
            Base.OrderTechnology("spell_nothing", "west");
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void Research_sites_come_from_the_command_cards()
    {
        ProducerDefinition blacksmith = Type("west.blacksmith").Traits.Producer!;
        Assert.True(blacksmith.Produces.IsEmpty);
        Assert.True(blacksmith.CanResearch(Tech("tech_halberd")));
        Assert.True(blacksmith.CanResearch(Tech("tech_temperiron")));
        Assert.False(blacksmith.CanResearch(Tech("tech_fields")));
        Assert.True(Type("west.castle").Traits.Producer!.CanResearch(Tech("tech_feudalism")));
        Assert.True(Type("west.castle").Traits.Producer!.CanProduce(Type("west.peon").Id));

        // Upgrades: towers, walls and gates convert in place; galleons buy cannon levels in order.
        UpgradeDefinition guard = Base.Upgrades[Base.UpgradeId("up_wtower2")];
        Assert.True(guard.IsConversion);
        Assert.Equal(Type("common.tower_wood2").Id, guard.ConvertedType(Type("common.tower_wood").Id));
        Assert.True(Type("common.tower_wood").Traits.Producer!.CanUpgrade(guard.Id));
        UpgradeDefinition cannon = Base.Upgrades[Base.UpgradeId("up_stower2_1")];
        Assert.Contains(cannon.Requirements, r => r.Civilization == "west" && r.Technologies.Contains(Tech("tech_cannontower")));
        UpgradeDefinition level3 = Base.Upgrades[Base.UpgradeId("up_ship_level3")];
        Assert.False(level3.IsConversion);
        Assert.Equal(new[] { (ushort)Base.UpgradeId("up_ship_level2") }, level3.After.ToArray());
        Assert.True(Type("common.galleon").Traits.Producer!.CanUpgrade(level3.Id));
        Assert.True(Type("common.galleon").Traits.Producer!.Produces.IsEmpty);
        ModifierDefinition shot = Assert.Single(level3.Effects);
        Assert.Equal((ModifierStat.FireRate, 33), (shot.Stat, shot.Add));
    }

    [Fact]
    public void Effects_resolve_their_filters_to_types()
    {
        ModifierDefinition fields = Assert.Single(Base.Technologies[Tech("tech_fields")].Effects);
        Assert.Equal((ModifierStat.CarryCapacity, 2), (fields.Stat, fields.Add)); // a field's peasant carries 2 more
        Assert.Equal(new[] { Type("common.field").Id }, fields.Types.ToArray());

        ModifierDefinition temper = Assert.Single(Base.Technologies[Tech("tech_temperiron")].Effects);
        Assert.True(temper.AppliesTo(Type("west.footman").Id));
        Assert.False(temper.AppliesTo(Type("west.archer").Id)); // arrows are not swords
        Assert.False(temper.AppliesTo(Type("common.tower_wood").Id)); // category unit

        ModifierDefinition armor = Assert.Single(Base.Technologies[Tech("tech_scalearmor")].Effects);
        // The units on foot: not the knights, not the siege weapons.
        Assert.Equal(1, armor.Add);
        Assert.Contains(Type("west.footman").Id, armor.Types.ToArray());
        Assert.Contains(Type("west.mage").Id, armor.Types.ToArray());
        Assert.DoesNotContain(Type("west.knight").Id, armor.Types.ToArray());
        Assert.DoesNotContain(Type("common.catapult").Id, armor.Types.ToArray());

        ModifierDefinition supply = Assert.Single(Base.Technologies[Tech("tech_supplystorage")].Effects);
        Assert.Equal((ModifierStat.PopulationLimit, 2500), (supply.Stat, supply.BasisPoints)); // a quarter more
        Assert.Empty(Base.Technologies[Tech("tech_halberd")].Effects); // unlocks only
    }

    [Fact]
    public void M3_traits_compile_from_the_tables_and_the_yaml()
    {
        //: capture flags (OBJECTS type), EMIT influence; protected deletes.
        EntityTraits castle = Type("west.castle").Traits;
        Assert.NotNull(castle.Capturable);
        Assert.False(castle.Capturable!.Instant);
        Assert.Equal((300, -150), (castle.Influence!.Own, castle.Influence.Other));
        Assert.True(castle.ProtectedDelete);
        Assert.Null(Type("common.field").Traits.Capturable);
        Assert.True(Type("west.peon").Traits.IsCapturer);

        //: mana (max_mana) and mana costs.
        Assert.Equal(90, Type("west.mage").Traits.ManaPool!.Max);
        Assert.Equal(90, Type("west.mage").Traits.ManaPool!.RegenPerMinute); // 1.5 a second

        //: cows hold milk, regrow it and leave meat; fishing boats sail; fish patches have no footprint.
        EntityTypeDefinition cow = Type("common.cow");
        Assert.Equal(EntityCategory.Unit, cow.Traits.Category);
        Assert.Equal((40, 500, true), (cow.Traits.ResourceNode!.Amount, cow.Traits.ResourceNode.RegenMs, cow.Traits.ResourceNode.KeepWhenEmpty));
        Assert.Equal(Type("common.meat").Id, cow.Traits.SpawnOnDeath);
        Assert.Equal(Tech("tech_cattle_raiding"), cow.Traits.Capturable!.RequiredTechnology);
        Assert.True(cow.Traits.Capturable.Instant);
        Assert.Equal(Locomotor.Ship, Type("common.fishing_boat").Locomotor);
        Assert.NotNull(Type("common.fishing_boat").Traits.Harvester);
        EntityTypeDefinition fish = Type("common.fishpatch");
        Assert.False(fish.HasFootprint);
        Assert.Equal((EntityCategory.Resource, 333), (fish.Traits.Category, fish.Traits.ResourceNode!.Amount));
        Assert.Equal(DropOffAccess.Water, Type("west.harbor").Traits.DropOffAccess);
        Assert.Equal(PlacementKind.Coast, Type("west.harbor").Traits.Placement);
        Assert.True(Type("west.lumber").Traits.AutoGather);
        Assert.Equal(120_000, Type("common.meat").Traits.LifetimeMs);
        Assert.NotNull(Type("common.field").Traits.Decay);

        //: walls, gates, bridges; template removals pass on (fields and walls do not burn).
        Assert.True(Type("common.wall_wood").Traits.IsWall);
        Assert.False(Type("common.wall_wood").Traits.Burnable);
        Assert.False(Type("common.field").Traits.Burnable);
        Assert.True(Type("west.house").Traits.Burnable);
        Assert.True(Type("west.house").Traits.LeavesRuin);
        Assert.True(Type("west.house").Traits.IsRepairable);
        Assert.True(Type("common.galleon").Traits.IsRepairable);
        Assert.False(Type("common.galleon").LeavesCorpse);
        EntityTypeDefinition gate = Type("common.gate_wood");
        Assert.Equal((7, 1), (gate.FootprintWidth, gate.FootprintHeight)); // gw0_anim's cells
        Assert.Equal((1, 6), (gate.Turned.Width, gate.Turned.Height)); // gw2_anim's
        Assert.Equal(new byte[] { 0, 0, 1, 1, 1, 0, 0 }, gate.Traits.Gate!.Passage.ToArray()); // the door, the middle three
        Assert.Equal(new byte[] { 0, 1, 1, 1, 0, 0 }, gate.Traits.Gate!.TurnedPassage.ToArray());
        Assert.True(Type("common.bridge").Traits.IsBridge);
        Assert.Equal(PlacementKind.Bridge, Type("common.bridge").Traits.Placement);

        // Towers: buildings armed from the unit table.
        EntityTypeDefinition tower = Type("common.tower_wood");
        Assert.True(tower.HasFootprint);
        Assert.Equal(390, tower.MaxHealth);
        Assert.Equal((6, 7 * 2048), (tower.Traits.Armament!.Attack, tower.Traits.Armament.RangeUnits));
    }

    [Theory]
    [InlineData("tech_fields: { Technology: { effects: [{ stat: speed, percent: 5 }] } }", "unknown stat 'speed'")]
    [InlineData("tech_fields: { Technology: { effects: [{ stat: attack, groups: [nope] }] } }", "unknown group 'nope'")]
    [InlineData("tech_fields: { Technology: { effects: [{ stat: attack, percent: 5, wizards: 1 }] } }", "unknown field 'wizards'")]
    [InlineData("tech_fields: { Armament: { attack: 1 } }", "is not allowed on a technology")]
    [InlineData("west.castle: { Researcher: { technologies: [tech_nothing] } }", "unknown 'tech_nothing'")]
    [InlineData("up_ship_level3: { Upgrade: { after: [up_nothing] } }", "unknown upgrade 'up_nothing'")]
    public void Invalid_research_rules_fail(string yaml, string expected)
    {
        RulesException ex = Assert.Throws<RulesException>(() => SyntheticContent.CompileRuleset("base", new RulesetCompileOptions { OverrideTexts = [new KeyValuePair<string, string>("test.yaml", yaml)] }));
        Assert.Contains(expected, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Research_data_is_in_the_ruleset_hash()
    {
        Ruleset patched = SyntheticContent.CompileRuleset("base", new RulesetCompileOptions
        {
            OverrideTexts = [new KeyValuePair<string, string>("test.yaml", "tech_fields: { Technology: { effects: [{ stat: gatherRate, percent: 30, classes: [field] }] } }")],
        });
        Assert.NotEqual(Base.ContentHash, patched.ContentHash);
        Assert.Equal(Base.ContentHash, SyntheticContent.CompileRuleset().ContentHash);
    }
}
