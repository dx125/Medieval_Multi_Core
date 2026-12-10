using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.MapGen;
using MedievalWarfare.Content.Rules;
using MedievalWarfare.Content.Vfs;
using Xunit;

namespace MedievalWarfare.Content.Tests;

/// <summary>The ruleset compiler on synthetic tables.
/// </summary>
public class RulesetCompilerTests
{
    private static readonly Ruleset Base = SyntheticContent.CompileRuleset();

    private static EntityTypeDefinition Type(Ruleset ruleset, string key)
        => ruleset.EntityTypes[ruleset.EntityTypeId(key) is >= 0 and var id ? id : throw new InvalidOperationException($"no {key}")];

    private static int Resource(string key) => Base.ResourceId(key);

    [Fact]
    public void Each_ruin_picture_compiles_to_a_type_taken_by_fighters_that_scores_its_ruinpoints()
    {
        //: one type per gr_ picture; claimed as the magic gateway, nothing hurts it, its cells from the picture.
        EntityTypeDefinition statue = Type(Base, "common.gr_statue_1");
        Assert.Equal(("gr_statue_1", 5, ClaimBy.Military, true), (statue.Traits.World.RuinImage, statue.Traits.World.RuinPoints, statue.Traits.World.Claim, statue.Traits.World.Indestructible));
        Assert.Equal((2, 2, "ruin"), (statue.FootprintWidth, statue.FootprintHeight, statue.Traits.ClassKey));
        Assert.Equal("common.gr_water_pit_1", MapDecoration.RuinType("gr_water pit_1"));
    }

    [Fact]
    public void The_terrain_sets_decoration_pictures_compile_to_the_cells_they_close()
    {
        //: the object box in whole tiles; the picture's.dat grid (bit 2 = free) read at the box's width; no grid
        // closes every cell. A set's own picture comes before another set's of the same name, then the common one.
        SceneryShape grass = Base.Scenery.Find("grass", "GO_BOULDER_1")!;
        Assert.Equal((2, 1, false, true), (grass.Width, grass.Height, grass.Free[0], grass.Free[1]));
        SceneryShape summer = Base.Scenery.Find("summer", "go_boulder_1")!;
        Assert.Equal((1, 1, false), (summer.Width, summer.Height, summer.Free[0]));
        Assert.Same(grass, Base.Scenery.Find("desert", "go_boulder_1")); // no desert picture: the first set's
        SceneryShape statue = Base.Scenery.Find("snow", "gr_statue_1")!;
        Assert.Equal(("common", 2, 2), (statue.Set, statue.Width, statue.Height));
        Assert.All(statue.Free, Assert.False);
        Assert.Null(Base.Scenery.Find("grass", "gp_spot"));
        Assert.Equal(3, Base.Scenery.Shapes.Length);
    }

    [Fact]
    public void Base_compiles_the_listed_classes_with_dense_ids_in_key_order()
    {
        string[] keys = Base.EntityTypes.Select(t => t.Key).ToArray();
        Assert.Equal(keys.OrderBy(k => k, StringComparer.Ordinal), keys);
        // imports every unit and building of the tables, plus the YAML-only tree, meat and birds;
        // adds the item classes, the crusade anchor and the fog revealer and the armor item.
        string[] expected =
        [
            "south.zealot", "south.arcane_workshop", "south.peon", "common.bat", "common.bear", "common.bird",
            "common.bridge", "common.skybarge", "common.catapult", "common.cow", "common.dragon", "common.dummy", "common.dwarf",
            "common.eagle", "common.field", "common.fishing_boat", "common.fishpatch", "common.fog_revealer", "common.galleon",
            "common.gate_stone", "common.gate_wood", "common.ghost", "common.gr_statue_1", "common.ground_object", "common.hulk", "common.item", "common.item_armor", "common.item_flag",
            "common.item_health", "common.item_magic", "common.item_plusplus", "common.item_scroll", "common.item_soul",
            "common.spirit", "common.portal", "common.meat", "common.prophet", "common.brute", "common.res_gold", "common.res_stone",
            "common.resitem", "common.skeleton", "common.tower_stone", "common.tower_stone2", "common.tower_wood",
            "common.tower_wood2", "common.tree", "common.troll", "common.wall_stone", "common.wall_wood", "common.xebec", "west.academy",
            "west.archer", "west.barrack", "west.blacksmith", "west.castle", "west.cathedral", "west.crusadeanchor",
            "west.crusader", "west.farm", "west.footman", "west.harbor", "west.house", "west.knight", "west.lumber",
            "west.maceman", "west.mage", "west.mage_tower", "west.market", "west.outpost", "west.peon", "west.pikeman",
            "west.priest", "west.stable", "west.storage", "west.tavern", "west.merchant_guild", "west.trader", "west.workshop",
        ];
        Assert.Equal(expected.Order(StringComparer.Ordinal), keys);
        Assert.Equal(["food", "wood", "stone", "gold", "iron"], Base.ResourceTypes);
        Assert.Equal(["grass", "water"], Base.TerrainTypes.Select(t => t.Key));
        Assert.Equal(0, Base.TerrainTypes[0].Id); // test maps (ScenarioMaps) use grass = 0, water = 1
        Assert.True(Base.TerrainTypes[1].IsWater);
    }

    [Fact]
    public void Unit_columns_become_traits()
    {
        EntityTypeDefinition peon = Type(Base, "west.peon");
        EntityTraits t = peon.Traits;
        Assert.Equal(EntityCategory.Unit, t.Category);
        Assert.Equal("peon", t.ClassKey);
        Assert.Equal("west", t.Civilization);
        Assert.Equal(45, t.Cost[Resource("food")]);
        Assert.Equal(0, t.Cost[Resource("wood")]);
        Assert.Equal(9 * TimeUnits.MsPerTimeUnit, t.BuildTimeMs);
        Assert.Equal(7 * 2048, t.SightUnits);
        Assert.Equal(44, peon.MaxHealth);
        Assert.Equal(1, t.Defence);
        Assert.Equal(Locomotor.Foot, peon.Locomotor);
        Assert.Equal(36 * 64, peon.SpeedUnitsPerSecond); // a set speed whatever its SPEED
        Assert.Equal(5 * 10 * 64, Type(Base, "south.zealot").SpeedUnitsPerSecond); // no set speed: SPEED 5 x 10 px/s 
        Assert.Equal(14 * 64, peon.Radius); // 7/16 of its 32 px object box
        Assert.True(peon.LeavesCorpse);
        Assert.Equal(1, t.PopulationCost);
        Assert.NotNull(t.Armament);
        Assert.Equal(3, t.Armament!.Attack);
        Assert.Equal(0, t.Armament.RangeUnits);
        Assert.Equal(3000, t.Armament.CooldownMs); // 6,000 / RATE 2
        Assert.Equal(1500, t.Armament.HitDelayMs);
        Assert.False(t.Armament.AutoAcquire);
        Assert.Equal(DamageClass.Sword, t.Armament.DamageClass);
        Assert.Equal(10, t.Harvester!.Capacity);
        Assert.True(t.Harvester.CanGather(Resource("wood")));
        Assert.True(t.Harvester.CanGather(Resource("iron"))); // manual ch. 5: peasants carry iron too

        EntityTraits archer = Type(Base, "west.archer").Traits;
        Assert.Equal(7 * 2048, archer.Armament!.RangeUnits);
        Assert.Equal(DamageClass.Arrow, archer.Armament.DamageClass);
        Assert.True(archer.Armament.AutoAcquire);
        Assert.Equal(25, archer.Cost[Resource("wood")]);

        EntityTypeDefinition knight = Type(Base, "west.knight");
        Assert.Equal(Locomotor.Mounted, knight.Locomotor);
        Assert.Equal(14 * 64, knight.Radius); // a 32 px object box like the footman's
        Assert.Equal(10 * 64, knight.TerrainRadius); // the cavalry footprint on the terrain
        Assert.Equal("tech_platearmor", knight.Traits.RequiredTechnology);
    }

    [Fact]
    public void Builders_producers_and_drop_offs_are_linked()
    {
        EntityTraits peon = Type(Base, "west.peon").Traits;
        string[] builds = peon.Builds.Select(id => Base.EntityTypes[id].Key).ToArray();
        Assert.Contains("common.field", builds);
        Assert.Contains("common.wall_wood", builds);
        Assert.Contains("common.gate_wood", builds);
        Assert.Contains("common.bridge", builds);
        Assert.Contains("common.tower_wood", builds);
        Assert.Contains("west.castle", builds);
        Assert.Contains("west.academy", builds);
        Assert.DoesNotContain("common.tree", builds);
        Assert.DoesNotContain("common.res_gold", builds);

        EntityTypeDefinition castle = Type(Base, "west.castle");
        Assert.Equal(["west.peon", "west.priest"], castle.Traits.Producer!.Produces.Select(id => Base.EntityTypes[id].Key)); // the priest by its card
        Assert.Equal(ProducerDefinition.MaxQueueCapacity, castle.Traits.Producer.QueueCapacity);
        Assert.Equal(24, castle.Traits.PopulationProvided);
        Assert.Equal(0b11111, castle.Traits.DropOffMask);
        Assert.Equal(EntityCategory.Building, castle.Traits.Category);
        Assert.Equal(700, castle.Traits.Resistance); // buildings TSV RESISTANCE
        Assert.Equal(0, Type(Base, "common.field").Traits.Resistance); // "*"

        Assert.Equal(["west.archer", "west.footman", "west.knight", "west.maceman", "west.pikeman"],
            Type(Base, "west.barrack").Traits.Producer!.Produces.Select(id => Base.EntityTypes[id].Key));
        Assert.Equal(1 << Resource("wood"), Type(Base, "west.lumber").Traits.DropOffMask);
        Assert.Equal(12, Type(Base, "west.house").Traits.PopulationProvided);
        Assert.Null(Type(Base, "west.house").Traits.Producer);
    }

    [Fact]
    public void A_building_trains_what_its_menu_creates_as_well_as_what_the_unit_tables_name()
    {
        // The seventh play-test: the church's priest did nothing. The engine's the menu table [e_church] creates priests,
        // though the unit table names the cathedral; a CREATE order runs on the building whose card shows it. The
        // synthetic castle's card creates priests the same way.
        Assert.Contains(Base.EntityTypeId("west.priest"), Type(Base, "west.castle").Traits.Producer!.Produces.Select(p => (int)p));
        Assert.Contains(Base.EntityTypeId("west.priest"), Type(Base, "west.cathedral").Traits.Producer!.Produces.Select(p => (int)p));
    }

    [Fact]
    public void Footprints_come_from_the_sprite_boxes_and_dat_grids()
    {
        EntityTypeDefinition castle = Type(Base, "west.castle");
        Assert.Equal((5, 5), (castle.FootprintWidth, castle.FootprintHeight));
        byte[] mask = castle.Footprint.ToArray();
        Assert.Equal(0, mask[0]);
        Assert.Equal(0, mask[4]);
        Assert.Equal(0, mask[20]);
        Assert.Equal(1, mask[12]);
        Assert.Equal(21, mask.Sum(b => b));

        EntityTypeDefinition house = Type(Base, "west.house");
        Assert.Equal((2, 2), (house.FootprintWidth, house.FootprintHeight));
        Assert.Equal(4, house.Footprint.ToArray().Sum(b => b));

        EntityTypeDefinition field = Type(Base, "common.field"); // no object box: the selection box 
        Assert.Equal((3, 3), (field.FootprintWidth, field.FootprintHeight));
    }

    [Fact]
    public void Resource_nodes_take_their_amounts_from_res_ini()
    {
        EntityTraits gold = Type(Base, "common.res_gold").Traits;
        Assert.Equal(EntityCategory.Resource, gold.Category);
        Assert.Equal(new ResourceNodeDefinition(Resource("gold"), 5000), gold.ResourceNode);
        Assert.Equal(3000, Type(Base, "common.res_stone").Traits.ResourceNode!.Amount);
        Assert.Equal(new ResourceNodeDefinition(Resource("wood"), 100), Type(Base, "common.tree").Traits.ResourceNode);
        EntityTraits field = Type(Base, "common.field").Traits;
        Assert.Equal(ResourceNodeDefinition.Unlimited, field.ResourceNode!.Amount);
        Assert.Equal(17 * TimeUnits.MsPerTimeUnit, field.BuildTimeMs);
        Assert.False(Type(Base, "common.tree").LeavesCorpse);

        // Nodes may carry their own load: a peasant brings 50 food from a cow, the harvester's 10 elsewhere.
        Assert.Equal(50, Type(Base, "common.cow").Traits.ResourceNode!.CarryLoad);
        Assert.Equal(0, gold.ResourceNode!.CarryLoad);
    }

    [Fact]
    public void Gameplay_settings_and_starting_resources()
    {
        GameplaySettings g = Base.Gameplay;
        Assert.Equal(GroupMoveSpeed.Slowest, g.GroupMoveSpeed);
        Assert.Equal(["low", "medium", "high"], g.StartingResources.Select(s => s.Key));
        Assert.Equal("medium", g.StartingResources[g.DefaultStartingResources].Key);
        Assert.Equal([500, 500, 500, 500, 500], g.StartingResources[1].Amounts.ToArray());
        Assert.Equal([210, 220, 20, 10, 5], g.StartingResources[0].Amounts.ToArray());
        Assert.Equal(32 * 64, g.InteractionReachUnits);
        Assert.Equal(18 * 64, g.StructureReachUnits); // the next tile, a diagonal one too
        Assert.Equal(18 * 64, g.MeleeReachUnits); // a diagonal neighbour is in reach with units one to a tile
        Assert.Equal(MovementModel.Cells, g.Movement);
        Assert.Equal(200, g.AcquireIntervalMs);
    }

    [Fact]
    public void Bonus_ini_groups_become_type_pair_bonuses()
    {
        ushort footman = (ushort)Base.EntityTypeId("west.footman");
        ushort knight = (ushort)Base.EntityTypeId("west.knight");
        ushort archer = (ushort)Base.EntityTypeId("west.archer");
        Assert.Equal(5500, Base.BonusBasisPoints(footman, knight));
        Assert.Equal(-2500, Base.BonusBasisPoints(archer, footman));
        Assert.Equal(0, Base.BonusBasisPoints(knight, footman));
        Assert.Equal(2, Base.DamageBonuses.Count);
    }

    [Fact]
    public void The_blow_lands_at_the_action_row_of_the_attack_animation()
    {
        // Footman: 6 frames of 10 before the action row, 840 of 1,398 ms (600 thousandths); archer: 943 of 1,200 ms (785).
        ArmamentDefinition Arm(string key) => Type(Base, key).Traits.Armament!;
        Assert.Equal(Arm("west.footman").CooldownMs * 600 / 1000, Arm("west.footman").HitDelayMs);
        Assert.Equal(Arm("west.archer").CooldownMs * 785 / 1000, Arm("west.archer").HitDelayMs);
        Assert.Equal(Arm("west.maceman").CooldownMs * 50 / 100, Arm("west.maceman").HitDelayMs); // no animation data: hitDelayPercent
    }

    [Fact]
    public void Compilation_is_deterministic_and_rulesets_differ_by_hash()
    {
        Ruleset again = SyntheticContent.CompileRuleset();
        Assert.Equal(Base.ContentHash, again.ContentHash);
        Ruleset variant = SyntheticContent.CompileRuleset("variant");
        Assert.Equal("variant", variant.Name);
        Assert.NotEqual(Base.ContentHash, variant.ContentHash);
        Assert.Equal(Base.EntityTypes.Count, variant.EntityTypes.Count);
        Assert.Equal(GroupMoveSpeed.Slowest, variant.Gameplay.GroupMoveSpeed);
    }

    [Fact]
    public void Overrides_patch_fields_remove_traits_and_edit_lists()
    {
        Ruleset patched = SyntheticContent.CompileRuleset("base", new RulesetCompileOptions
        {
            OverrideTexts =
            [
                new("test-override.yaml", """
                    gameplay:
                      groupMoveSpeed: own
                    west.footman:
                      Health: { max: 999 }
                      -Armament:
                    west.house:
                      DropOff: { resources+=: [wood, food] }
                    west.castle:
                      DropOff: { resources-=: [iron] }
                    ^class.peon:
                      Harvester: { capacity: 7 }
                    """),
            ],
        });
        Assert.Equal(999, Type(patched, "west.footman").MaxHealth);
        Assert.Null(Type(patched, "west.footman").Traits.Armament);
        Assert.Equal((1 << 0) | (1 << 1), Type(patched, "west.house").Traits.DropOffMask);
        Assert.Equal(0b01111, Type(patched, "west.castle").Traits.DropOffMask);
        Assert.Equal(7, Type(patched, "west.peon").Traits.Harvester!.Capacity);
        Assert.Equal(GroupMoveSpeed.Own, patched.Gameplay.GroupMoveSpeed);
        Assert.NotEqual(Base.ContentHash, patched.ContentHash);
    }

    [Fact]
    public void Override_files_come_from_the_vfs()
    {
        VirtualFileSystem vfs = SyntheticContent.CreateFileSystem();
        vfs.Mount(new MemorySource("mod").Add("rules/mod.yaml", Encoding.UTF8.GetBytes("west.archer: { Armament: { range: 9 } }\n")));
        Ruleset ruleset = RulesetCompiler.Compile(vfs, "base", new RulesetCompileOptions { OverrideFiles = ["rules/mod.yaml"] }).Ruleset;
        Assert.Equal(9 * 2048, Type(ruleset, "west.archer").Traits.Armament!.RangeUnits);
    }

    [Theory]
    [InlineData("west.footman: { Tooltip: { name: x } }", "test.yaml:1: west.footman: unknown trait 'Tooltip'")]
    [InlineData("west.footman:\n  Health: { maximum: 3 }", "test.yaml:2: west.footman.Health: unknown field 'maximum'")]
    [InlineData("west.footman:\n  Cost: { silver: 3 }", "test.yaml:2: west.footman.Cost: unknown resource 'silver'")]
    [InlineData("^a: { inherits: [^b] }\n^b: { inherits: [^a] }\nwest.x: { new: true, inherits: [^a] }", "inheritance cycle")]
    [InlineData("west.x: { new: true, inherits: [^missing] }", "inherits unknown template '^missing'")]
    [InlineData("west.x: { new: true, inherits: [west.footman] }", "can only inherit templates")]
    [InlineData("west.x:\n  new: true\n  Producible: { by: [west.nothing] }", "unknown entity 'west.nothing'")]
    [InlineData("west.footmn: { Health: { max: 5 } }", "west.footmn: no such entry to patch")]
    [InlineData("west.footman: { new: true }", "'new: true' but the entry already exists")]
    [InlineData("west.footman: { RevealsShroud: { sight: 2000000 } }", "west.footman.RevealsShroud.sight: 2000000 is too large")]
    [InlineData("west.footman: { Armament: { range: 2000000 } }", "west.footman.Armament.range: 2000000 is too large")]
    [InlineData("west.footman: { Armament: { hitPermille: 1001 } }", "west.footman.Armament.hitPermille must be 0..1000")]
    [InlineData("common.item_health: { Item: { crafts: [strength] } }", "'strength' is neither an effect")]
    [InlineData("common.item_health: { Item: { crafts: [health item_potion9] } }", "look 'item_potion9' is not in looks")]
    [InlineData("south.zealot: { Mobile: { speed: 100000000 } }", "south.zealot.Mobile.pixelsPerSecond: 1000" + "000000 is too large")]
    [InlineData("west.footman: { Collision: { radius: 100000000 } }", "west.footman.Collision.radius: 100000000 is too large")]
    [InlineData("west.footman: { Health: { max: 99999" + "999999 } }", "is not an integer")]
    [InlineData("west.footman: { inherits-=: [^Unit] }", "west.footman.inherits-=: a trait must be a mapping")]
    [InlineData("gameplay: { groupMoveSpeed: fastest }", "'fastest' is not slowest/own")]
    [InlineData("gameplay: { colour: red }", "gameplay.colour: unknown setting")]
    [InlineData("west.x:\n  new: true\n  Mobile: { locomotor: wheels }", "unknown locomotor 'wheels'")]
    [InlineData("ruleset: { civilizations: [west, west] }", "ruleset.civilizations: 'west' is listed twice or is the common civilization")]
    [InlineData("ruleset: { civilizations: [west, common] }", "ruleset.civilizations: 'common' is listed twice or is the common civilization")]
    public void Invalid_rules_fail_with_their_source(string yaml, string expected)
    {
        RulesException ex = Assert.Throws<RulesException>(() => SyntheticContent.CompileRuleset("base", new RulesetCompileOptions
        {
            OverrideTexts = [new("test.yaml", yaml)],
        }));
        Assert.Contains(expected, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Civilizations_keep_the_rulesets_order_and_a_mod_adds_one_in_data()
    {
        //: the baseline order is the engine's race order, then the common key; a kingdom's civilization is an index
        // into it, so the order is part of the rules, not an accident of sorting.
        Ruleset baseline = SyntheticContent.CompileRuleset();
        Assert.Equal(["west", "south", "east", "common"], baseline.Civilizations);
        Assert.Equal("common", baseline.CommonCivilization);
        Assert.True(baseline.IsPlayableCivilization("east"));
        Assert.False(baseline.IsPlayableCivilization("common"));
        Assert.False(baseline.IsPlayableCivilization("elves"));

        Ruleset modded = SyntheticContent.CompileRuleset("base", new RulesetCompileOptions
        {
            OverrideTexts = [new("modded.yaml", "ruleset: { civilizations: [east, west, south, elves] }")],
        });
        Assert.Equal(["east", "west", "south", "elves", "common"], modded.Civilizations);
        Assert.True(modded.IsPlayableCivilization("elves"));
        Assert.NotEqual(baseline.ContentHash, modded.ContentHash);
    }

    [Fact]
    public void The_seat_and_the_feature_technologies_are_data()
    {
        // Code review 2026-10 (item 16): the castles victory counts the Seat trait, not the class name "castle"; the
        // tavern, gambling and loans name their technologies in world settings, not in code. A mod changes them in YAML.
        Ruleset baseline = SyntheticContent.CompileRuleset();
        Assert.True(baseline.EntityTypes[baseline.EntityTypeId("west.castle")].Traits.IsSeat);
        Assert.False(baseline.EntityTypes[baseline.EntityTypeId("west.house")].Traits.IsSeat);
        Assert.Equal(
            ("tech_mercenaries", "tech_heroes_call", "tech_fame", "tech_gambling", "tech_usury"),
            (baseline.World.MercenariesTechnology, baseline.World.HeroesTechnology, baseline.World.FameTechnology, baseline.World.GamblingTechnology, baseline.World.LoanTechnology));

        Ruleset modded = SyntheticContent.CompileRuleset("base", new RulesetCompileOptions
        {
            OverrideTexts = [new("modded.yaml", "world: { loanTechnology: tech_banking, gamblingTechnology: '' }\nwest.house: { Seat: {} }")],
        });
        Assert.Equal(("tech_banking", string.Empty), (modded.World.LoanTechnology, modded.World.GamblingTechnology));
        Assert.True(modded.EntityTypes[modded.EntityTypeId("west.house")].Traits.IsSeat);
        Assert.NotEqual(baseline.ContentHash, modded.ContentHash);
    }

    [Fact]
    public void Map_builders_take_the_seat_and_the_starting_worker_from_the_ruleset()
    {
        // Code review 2026-10 (item 16, rules as data): map generation and the test maps placed "<civ>.castle" and
        // "<civ>.peon". The trait StartingWorker marks the peasant as Seat marks the castle; a catalog bound to a ruleset
        // names both by their traits. In baseline they are exactly those keys, so maps do not change.
        Ruleset baseline = SyntheticContent.CompileRuleset();
        int[] workers = [.. baseline.EntityTypes.Where(t => t.Traits.IsStartingWorker).Select(t => (int)t.Id)];
        int[] peons = [.. baseline.Civilizations.Select(c => baseline.EntityTypeId(c + ".peon")).Where(id => id >= 0)];
        Assert.Equal(peons.Order(), workers.Order());
        MapGenCatalog bound = MapGenCatalog.Base.RestrictTo(baseline);
        foreach (string civ in bound.Civilizations)
        {
            Assert.Equal(baseline.EntityTypeId(civ + ".peon"), baseline.StartingWorkerTypeId(civ));
            Assert.Equal(civ + ".castle", bound.Kind(MapObjectRole.Castle)!.Value.KeyFor(civ));
            Assert.Equal(civ + ".peon", bound.Kind(MapObjectRole.Peasant)!.Value.KeyFor(civ));
        }

        // A mod whose Western kingdom starts from a house with footmen as its workers.
        Ruleset modded = SyntheticContent.CompileRuleset("base", new RulesetCompileOptions
        {
            OverrideTexts = [new("modded.yaml", "west.castle: { -Seat: }\nwest.house: { Seat: {} }\nwest.peon: { -StartingWorker: }\nwest.footman: { StartingWorker: {} }")],
        });
        MapGenCatalog moddedCatalog = MapGenCatalog.Base.RestrictTo(modded);
        Assert.Equal(("west.house", "west.footman"), (moddedCatalog.Kind(MapObjectRole.Castle)!.Value.KeyFor("west"), moddedCatalog.Kind(MapObjectRole.Peasant)!.Value.KeyFor("west")));
        Assert.Equal("south.castle", moddedCatalog.Kind(MapObjectRole.Castle)!.Value.KeyFor("south"));
    }

    [Fact]
    public void A_kingdom_can_be_of_a_playable_civilization_with_a_seat()
    {
        // Code review 2026-10 (item 16, rules as data): the match setup, the campaigns and the desync reports asked for a
        // type named "<civ>.castle"; they ask the ruleset now, which reads the Seat trait. In baseline the seats are
        // exactly the castles, so nothing changes there.
        Ruleset baseline = SyntheticContent.CompileRuleset();
        int[] seats = [.. baseline.EntityTypes.Where(t => t.Traits.IsSeat).Select(t => (int)t.Id)];
        int[] castles = [.. baseline.Civilizations.Select(c => baseline.EntityTypeId(c + ".castle")).Where(id => id >= 0)];
        Assert.Equal(castles.Order(), seats.Order());
        foreach (string civ in baseline.Civilizations)
        {
            Assert.Equal(baseline.EntityTypeId(civ + ".castle"), baseline.SeatTypeId(civ));
        }

        Assert.Equal([.. baseline.Civilizations.Where(c => baseline.IsPlayableCivilization(c) && baseline.EntityTypeId(c + ".castle") >= 0)], baseline.KingdomCivilizations);
        Assert.Equal("west", baseline.FirstKingdomCivilization);
        Assert.False(baseline.CanFoundKingdom("common"));
        Assert.False(baseline.CanFoundKingdom("elves"));

        // A mod's civilization without a seat cannot found a kingdom, whatever its place in the list. With two seats the
        // civilization's seat is the lower type id.
        Ruleset modded = SyntheticContent.CompileRuleset("base", new RulesetCompileOptions
        {
            OverrideTexts = [new("modded.yaml", "ruleset: { civilizations: [elves, west, south, east] }\nwest.house: { Seat: {} }")],
        });
        Assert.Equal(-1, modded.SeatTypeId("elves"));
        Assert.False(modded.CanFoundKingdom("elves"));
        Assert.Equal("west", modded.FirstKingdomCivilization);
        Assert.Equal(Math.Min(modded.EntityTypeId("west.house"), modded.EntityTypeId("west.castle")), modded.SeatTypeId("west"));
    }

    [Fact]
    public void A_unit_walks_at_the_speed_of_its_walk_sheets_stride_unless_measured()
    {
        // The engine steps a pixel every (32000 / move_len) >> 5 of its ms, which last 1.25 of ours: the five
        // strides measured come out as measured.
        Assert.Equal([2560, 4654, 3011, 4266, 1651], new[] { 50, 85, 56, 80, 32 }.Select(EntityCompiler.StrideUnitsPerSecond));
        Assert.Equal(2048, EntityCompiler.StrideUnitsPerSecond(40)); // catapults and ballistas: 32 px/s

        Ruleset r = SyntheticContent.CompileRuleset("base", new RulesetCompileOptions
        {
            OverrideTexts = [new("t.yaml", "south.zealot: { Mobile: { stride: 85 } }\nwest.footman: { Mobile: { stride: 85 } }")],
        });
        Assert.Equal(4654, Type(r, "south.zealot").SpeedUnitsPerSecond); // the stride before SPEED x 10
        Assert.Equal(36 * 64, Type(r, "west.footman").SpeedUnitsPerSecond); // a set speed before the stride
    }

    [Fact]
    public void Nesting_up_to_the_limit_parses()
    {
        string flow = "x: " + new string('[', 60) + new string(']', 60);
        Assert.IsType<YamlMapping>(RulesYaml.Parse(flow));
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(70)]
    public void A_long_template_chain_is_a_typed_error(int depth)
    {
        // Review B2/R10.
        var sb = new System.Text.StringBuilder("^t0: {}\n");
        for (int i = 1; i < depth; i++)
        {
            sb.Append("^t").Append(i).Append(": { inherits: [^t").Append(i - 1).Append("] }\n");
        }

        sb.Append("west.footman: { inherits+=: [^t").Append(depth - 1).Append("] }\n");
        RulesException ex = Assert.Throws<RulesException>(() => SyntheticContent.CompileRuleset("base", new RulesetCompileOptions { OverrideTexts = [new("chain.yaml", sb.ToString())] }));
        Assert.Contains("deeper than 64 levels", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Malformed_manifests_are_typed_errors()
    {
        // Review S5: the sprite index and footprints are untrusted package content.
        VirtualFileSystem vfs = SyntheticContent.CreateFileSystem();
        vfs.Mount(new MemorySource("bad").Add("manifests/footprints.json", Encoding.UTF8.GetBytes("[{\"source\":\"x\",\"gridWidth\":1.5,\"gridHeight\":1,\"grid\":[0]}]")));
        Assert.Throws<RulesException>(() => RulesetCompiler.Compile(vfs, "base"));
    }

    [Fact]
    public void Base_without_the_imported_tables_explains_what_is_missing()
    {
        var vfs = new VirtualFileSystem();
        vfs.Mount(new EngineDefaultsSource());
        RulesException ex = Assert.Throws<RulesException>(() => RulesetCompiler.Compile(vfs, "base"));
        Assert.Contains("mount the tables package", ex.Message, StringComparison.Ordinal);
        Assert.Throws<RulesException>(() => RulesetCompiler.Compile(vfs, "nonexistent"));
    }

    [Fact]
    public void Tables_are_patched_by_yaml_not_replaced()
    {
        // A YAML entry with the same key as an imported one changes only the fields it names.
        Ruleset patched = SyntheticContent.CompileRuleset("base", new RulesetCompileOptions
        {
            OverrideTexts = [new("t.yaml", "west.archer:\n  Cost: { wood: 0 }\n")],
        });
        EntityTraits archer = Type(patched, "west.archer").Traits;
        Assert.Equal(35, archer.Cost[Resource("food")]);
        Assert.Equal(0, archer.Cost[Resource("wood")]);
        Assert.Equal(7, archer.Armament!.Attack);
    }

    [Fact]
    public void Engine_defaults_serve_the_rules_files()
    {
        var source = new EngineDefaultsSource();
        Assert.Contains("rules/base.yaml", source.Paths);
        Assert.Contains("rules/variant.yaml", source.Paths);
        string text = Encoding.UTF8.GetString(source.ReadAllBytes("rules/base.yaml"));
        Assert.Contains("ruleset:", text, StringComparison.Ordinal);
    }
}

/// <summary>The rules YAML subset.</summary>
public class RulesYamlTests
{
    [Fact]
    public void Parses_block_and_flow_collections_comments_and_quotes()
    {
        var root = (YamlMapping)RulesYaml.Parse("""
            a: 1   # comment
            b: { x: [1, 2], "y z": 'q' }
            c:
              - one
              - two: 2
                three: 3
            -Trait:
            d+=: [k]
            """);
        Assert.Equal("1", ((YamlScalar)root.Get("a")!).Value);
        var b = (YamlMapping)root.Get("b")!;
        Assert.Equal(2, ((YamlSequence)b.Get("x")!).Items.Count);
        Assert.True(((YamlScalar)b.Get("y z")!).Quoted);
        var c = (YamlSequence)root.Get("c")!;
        Assert.Equal("one", ((YamlScalar)c.Items[0]).Value);
        Assert.Equal("3", ((YamlScalar)((YamlMapping)c.Items[1]).Get("three")!).Value);
        Assert.True(((YamlScalar)root.Get("-Trait")!).IsNull);
        Assert.NotNull(root.Get("d+="));
    }

    [Theory]
    [InlineData("a: 1\na: 2", "duplicate key")]
    [InlineData("a: &x 1", "unsupported YAML feature")]
    [InlineData("a: [1, 2", "unterminated")]
    [InlineData("\ta: 1", "tabs")]
    public void Rejects_malformed_yaml(string text, string expected)
    {
        YamlException ex = Assert.Throws<YamlException>(() => RulesYaml.Parse(text));
        Assert.Contains(expected, ex.Message, StringComparison.Ordinal);
    }
}
