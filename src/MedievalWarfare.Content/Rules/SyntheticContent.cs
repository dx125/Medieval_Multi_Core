using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.Vfs;

namespace MedievalWarfare.Content.Rules;

/// <summary>Synthetic stand-ins for the imported tables: the same shape the importer writes
/// (<c>tables/data/*.json</c>, the sprite index, DAT footprints) for one civilization (<c>west</c>) and the common
/// objects. Every number is invented and differs from the engine in every column. The technology tree, command
/// cards and unit groups are a reduced mix: some relations are the ones the manual describes in its own words
/// (Architecture unlocks stone walls, gates and bridges; Domestication cows), others are deliberately permuted
/// (Halberd after Scale Armor, galleons after Usury) so the fixture is not a copy of the engine tree; the guard
/// test covers numbers only. The keys and display-name conventions are the engine's stable identifiers. The
/// <c>base</c> ruleset compiles from it exactly as from a real install, so tests, benchmarks and the determinism
/// CI run the real compiler and rules.
/// </summary>
public static class SyntheticContent
{
    /// <summary>The 87 technology keys of the engine.
    /// </summary>
    public static IReadOnlyList<string> TechnologyKeys { get; } =
    [
        "tech_fields", "tech_livestock", "tech_feudalism", "tech_architecture", "tech_longbow", "tech_platearmor", "tech_woodplus", "tech_stoneplus",
        "tech_goldplus", "tech_ironplus", "tech_halberd", "tech_learning", "tech_temperiron", "tech_crossbow", "tech_scalearmor", "tech_chainmail",
        "tech_engineering", "tech_cannontower", "tech_heroism", "tech_nobility", "tech_honor", "tech_warfare", "tech_tactics", "tech_mercenaries",
        "tech_heroes_call", "tech_fame", "tech_siegetactics", "tech_bodybuilding", "tech_fanaticism", "tech_crusade", "tech_espionage",
        "tech_inquisition", "tech_healing", "tech_medicine", "tech_bless", "tech_traderoutes", "tech_mapmaking", "tech_usury", "tech_gambling",
        "tech_supplystorage", "tech_bribery", "tech_tradetaxes", "tech_bats", "tech_cloaking", "tech_lightning", "tech_freeze",
        "tech_stonegolem", "tech_landingtactics", "tech_cattle_raiding", "tech_slavery", "tech_ridinghorses", "tech_household_guard", "tech_holy_war",
        "tech_skybarge", "tech_spirits", "tech_hexes", "tech_rainoffire", "tech_magicvision", "tech_necromancy", "tech_horsemanship",
        "tech_scimitar", "tech_jewelry", "tech_orefloatation", "tech_greatwall", "tech_devotion", "tech_irrigation", "tech_armored_wagon",
        "tech_warrior_code", "tech_war_treatise", "tech_meditation", "tech_philosophy", "tech_unarmed_drill", "tech_shadow_school", "tech_weapon_mastery", "tech_jousting",
        "tech_banking", "tech_chemistry", "tech_gunpowder", "tech_fire_arrow", "tech_seafood", "tech_concentration", "tech_berserk",
        "tech_flamebolt", "tech_whirlpool", "tech_dragon", "tech_turntostone", "tech_horsecraft",
    ];

    /// <summary>The 12 upgrade keys of the engine and what each turns into (null = a level upgrade).
    /// </summary>
    public static IReadOnlyList<(string Key, string? Into)> UpgradeKeys { get; } =
    [
        ("up_wtower2", "tower_wood2"), ("up_stower", "tower_stone"), ("up_stower2_1", "tower_stone2"), ("up_stower2_2", "tower_stone2"),
        ("up_wall_stone", "wall_stone"), ("up_gate_stone", "gate_stone"), ("up_ship_level2", null), ("up_ship_level3", null),
        ("up_ship_level4", null), ("up_ship_level5", null), ("up_ship_level6", null), ("up_convertres", null),
    ];

    /// <summary>The spell orders of the engine.
    /// </summary>
    public static IReadOnlyList<string> SpellOrders { get; } =
    [
        "spell_heal", "spell_summon_dragon", "spell_raiseexp", "spell_flamebolt", "spell_bless", "spell_freeze", "spell_whirlpool",
        "spell_turntostone", "spell_lightning", "spell_firerain", "spell_summon_bats", "spell_summon_golem", "spell_summon_skybarge",
        "spell_summon_spirit", "spell_magicvision", "spell_berserk", "spell_hypnotize", "spell_cloak", "spell_curse",
    ];

    /// <summary>A VFS with the engine defaults and the synthetic tables mounted.</summary>
    /// <param name="scenery">Whether the tables hold the terrain sets' decoration pictures: without them
    /// the ruleset has the tables of the versions before, which older saves were written with.</param>
    public static VirtualFileSystem CreateFileSystem(bool scenery = true)
    {
        var vfs = new VirtualFileSystem();
        vfs.Mount(new EngineDefaultsSource());
        vfs.Mount(CreateTables(scenery));
        return vfs;
    }

    /// <summary>Compiles the <c>base</c> ruleset (or <paramref name="name"/>) from the synthetic tables.</summary>
    public static Ruleset CompileRuleset(string name = "base", RulesetCompileOptions? options = null)
        => RulesetCompiler.Compile(CreateFileSystem(), name, options).Ruleset;

    /// <summary>Compiles <c>base</c> from the synthetic tables without the decoration pictures (no ruin types): the
    /// tables older saves were written with.</summary>
    public static Ruleset CompileRulesetWithoutScenery()
        => RulesetCompiler.Compile(CreateFileSystem(scenery: false), "base").Ruleset;

    /// <summary>The synthetic tables as a package-shaped source.</summary>
    public static MemorySource CreateTables(bool scenery = true)
    {
        var source = new MemorySource("synthetic tables");
        string[] unitHeader = ["UNIT", "CLASS", "COST", "TIME", "SIGHT", "RANGE", "HEALTH", "ATTACK", "DEFENCE", "SPEED", "RATE", "SPECIAL", "DEPEND ON"];
        string[] buildingHeader = ["BUILDING", "CLASS", "COST", "TIME", "SIGHT", "RESISTANCE", "HEALTH", "EMIT (own/other)", "DEPENDS ON"];
        source.Add("tables/west-units.json", Tsv("west-units", unitHeader,
        [
            ["Peon", "peon", "45f", "9", "7", "", "44", "3", "1", "5", "2", "Castle", "*"],
            ["Footman", "footman", "66f", "11", "6", "", "70", "9", "2", "5", "6", "Barracks", "*"],
            ["Archer", "archer", "35f, 25w", "13", "9", "7", "38", "7", "1", "5", "3", "Barracks", "*"],
            [],
            ["Maceman", "maceman", "110f", "15", "7", "", "90", "11", "1", "2", "2", "Barracks", "*"],
            ["Knight", "knight", "130f, 60g", "21", "6", "", "130", "13", "5", "7", "3", "Barracks", "tech_platearmor"],
            ["Pikeman", "pikeman", "95f, 35g", "17", "6", "", "73", "9", "3", "3", "3", "Barracks", "tech_halberd"],
            ["Mage", "mage", "140g", "29", "14", "9", "58", "4", "1", "5", "2", "Mage Tower", "*"],
            ["Trader", "trader", "390f, 210w", "49", "8", "", "340", "", "", "", "", "Market", "tech_traderoutes"],
            ["Priest", "priest", "160g", "31", "20", "16", "64", "18", "1", "5", "2", "Cathedral", "*"],
            ["Crusader", "crusader", "", "", "6", "", "190", "15", "7", "6", "2", "Spawn", "tech_crusade"],
        ]));
        source.Add("tables/west-buildings.json", Tsv("west-buildings", buildingHeader,
        [
            ["House", "house", "55w", "16", "3", "40", "420", "*", "*"],
            ["Lumber Mill", "lumber", "85w", "21", "3", "60", "610", "*", "*"],
            ["Storage", "storage", "160w", "26", "4", "70", "630", "*", "*"],
            ["Farm", "farm", "170w", "27", "6", "90", "640", "*", "*"],
            ["Barracks", "barrack", "160s,140f", "42", "7", "300", "1250", "*", "*"],
            ["Harbor", "harbor", "190w,210f", "59", "7", "190", "1350", "+90,-40", "*"],
            ["Blacksmith", "blacksmith", "160w,140f", "41", "6", "85", "790", "*", "*"],
            ["Workshop", "workshop", "140w,160f", "39", "4", "75", "810", "*", "blacksmith"],
            ["Tavern", "tavern", "210w,190f", "41", "6", "140", "990", "-40,-60", "*"],
            ["Stable", "stable", "190w,190f", "39", "6", "70", "820", "*", "*"],
            ["Market", "market", "210w,210f", "61", "7", "210", "1450", "*", "merchant_guild"],
            ["Outpost", "outpost", "410s,190w", "61", "9", "510", "2100", "+190,-210", "castle"],
            [],
            ["Castle", "castle", "900s,1100w", "90", "11", "700", "5500", "+300,-150", "*"],
            ["Cathedral", "cathedral", "1900s,2100g", "89", "9", "690", "4900", "+290,-60", "*"],
            ["Mage Guild", "mage_tower", "2050s,1950g", "92", "7", "680", "5200", "+320,-70", "*"],
            ["Merchants Guild", "merchant_guild", "1950s,2050g", "88", "9", "720", "5050", "+280,-45", "tavern"],
            ["Warriors Guild", "academy", "2100s,1900g", "91", "7", "710", "5100", "+310,-40", "blacksmith"],
        ]));
        source.Add("tables/common-buildings.json", Tsv("common-buildings", buildingHeader,
        [
            ["Field", "field", "110w", "17", "2", "*", "130", "*", "*"],
            [],
            ["Wood wall", "wall_wood", "23w", "7", "2", "*", "2100", "*", "*"],
            ["Stone wall", "wall_stone", "24s", "5", "3", "*", "3900", "*", "tech_architecture"],
            ["Wood Gate", "gate_wood", "190w", "24", "7", "*", "1450", "*", "*"],
            ["Stone Gate", "gate_stone", "210s", "34", "11", "*", "3100", "*", "tech_architecture"],
            ["Bridge", "bridge", "310s", "21", "2", "*", "9900", "*", "tech_architecture"],
            [],
            ["Watch tower", "tower_wood", "315w", "11", "14", "110", "", "*", "*"],
            ["Guard tower", "tower_wood2", "320w", "16", "14", "140", "", "*", "*"],
            ["Keep tower", "tower_stone", "330w", "21", "16", "310", "", "*", "*"],
            ["Cannon tower", "tower_stone2", "340w", "26", "16", "290", "", "*", "tech_cannontower"],
            [],
            ["Portal", "portal", "290w", "11", "9", "*", "1950", "*", "*"],
            ["Dummy", "dummy", "290w", "11", "", "", "5100", "*", "tech_tactics"],
        ]));
        source.Add("tables/common-units.json", Tsv("common-units", unitHeader,
        [
            ["Catapult", "catapult", "610w", "31", "19", "15", "105", "11", "1", "1", "3", "Workshop", "*"],
            [],
            ["Galleon", "galleon", "810f,1190w", "49", "15", "11", "1150", "33", "1", "5", "5", "Harbor", "tech_mapmaking"],
            ["Fishing Boat", "fishing_boat", "110f,190w", "19", "11", "7", "55", "2", "1", "5", "5", "Harbor", "*"],
            ["Hulk", "hulk", "430f,610w", "37", "13", "9", "820", "21", "1", "5", "5", "Harbor", "*"],
            ["Xebec", "xebec", "260f,370w", "29", "14", "9", "540", "13", "1", "6", "6", "Harbor", "*"],
            [],
            ["Watch tower", "tower_wood", "310w", "29", "11", "7", "390", "6", "1", "", "4", "", "*"],
            ["Guard tower", "tower_wood2", "305w", "34", "15", "11", "990", "11", "1", "", "4", "", "*"],
            ["Keep tower", "tower_stone", "320w", "39", "17", "13", "1900", "15", "1", "", "3", "", "*"],
            ["Cannon tower", "tower_stone2", "330w", "44", "17", "9", "2400", "39", "1", "", "4", "", "tech_cannontower"],
            [],
            ["Cow", "cow", "290f", "21", "4", "", "75", "", "", "2", "", "Farm", "tech_cattle"],
            [],
            ["Bear", "bear", "", "", "4", "", "66", "9", "1", "5", "3", "", "*"],
            ["Brute", "brute", "64g", "13", "6", "", "72", "17", "3", "5", "3", "Gate", "*"],
            ["Dwarf", "dwarf", "84g", "14", "4", "", "115", "8", "6", "5", "3", "Gate", "*"],
            ["Skeleton", "skeleton", "34f", "7", "6", "", "42", "5", "1", "5", "3", "Spawn", "*"],
            ["Ghost", "ghost", "44g", "16", "6", "", "58", "9", "1", "5", "3", "Spawn", "*"],
            ["Bat", "bat", "30m", "", "11", "", "22", "4", "", "7", "3", "Spawn", "tech_bats"],
            ["Stone Golem", "troll", "110g,650m", "", "9", "", "420", "24", "4", "3", "3", "Spawn", "tech_stonegolem"],
            ["Dragon", "dragon", "75g,850m", "", "13", "3", "310", "24", "1", "5", "3", "Spawn", "tech_dragon"],
            ["Spirit", "spirit", "90g,320m", "", "9", "", "290", "21", "4", "5", "3", "Spawn", "tech_spirits"],
            ["Sky barge", "skybarge", "85g,450m", "", "9", "", "95", "", "", "", "", "Spawn", "tech_skybarge"],
            ["Prophet", "prophet", "1900g", "", "24", "", "900", "45", "9", "5", "5", "Spawn", "*"],
        ]));
        source.Add("tables/south-units.json", Tsv("south-units", unitHeader,
        [
            ["Peon", "peon", "55f", "9", "6", "", "48", "4", "1", "5", "2", "Castle", "*"],
            ["Zealot", "zealot", "105f", "9", "6", "", "72", "11", "3", "5", "", "From Peasant", "tech_holy_war"],
        ]));
        source.Add("tables/south-buildings.json", Tsv("south-buildings", buildingHeader,
        [
            ["Arcane Workshop", "arcane_workshop", "310s", "21", "6", "190", "1250", "*", "*"],
        ]));
        source.Add("tables/heroes.json", Ini("heroes",
        [
            ("west", [("Synthia", string.Empty), ("Testor", string.Empty), ("Fixturo", string.Empty)]),
            ("south", [("Mockad", string.Empty), ("Stubbir", string.Empty)]),
        ]));
        source.Add("tables/resources.json", Ini("resources",
        [
            ("Low", [("gold", "10"), ("stone", "20"), ("iron", "5"), ("food", "210"), ("wood", "220")]),
            ("Medium", [("gold", "500"), ("stone", "500"), ("iron", "500"), ("food", "500"), ("wood", "500")]),
            ("High", [("gold", "1000"), ("stone", "1000"), ("iron", "1000"), ("food", "1000"), ("wood", "1000")]),
            ("Others", [("golden rocks", "5000"), ("rocks", "3000"), ("fish patch", "333")]),
        ]));
        source.Add("tables/bonuses.json", Ini("bonuses",
        [
            ("groups",
            [
                ("mounted", "w knight"), ("arrow_unit", "archer"), ("infantry_units", "footman, archer, pikeman, maceman"),
                ("siege", "catapult"), ("ships", "galleon, hulk, xebec, fishing_boat"),
            ]),
            ("footman", [("mounted", "+55%")]),
            ("arrow_unit", [("footman", "-25%")]),
        ]));
        AddTechnologyTables(source);
        AddObjects(source);
        source.Add("manifests/sprite-index.json", SpriteIndex(scenery,
        [
            // Units: their images table object boxes give their bodies.
            ("west_peon", "unit/west_peon.png", "object", "0,0,32,32"),
            ("south_peon", "unit/south_peon.png", "object", "0,0,32,32"),
            ("west_footman", "unit/west_footman.png", "object", "0,0,32,32"),
            ("west_archer1", "unit/west_archer1.png", "object", "0,0,32,32"),
            ("west_maceman", "unit/west_maceman.png", "object", "0,0,32,32"),
            ("west_knight", "unit/west_knight.png", "object", "0,0,32,32"),
            ("west_pikeman", "unit/west_pikeman.png", "object", "0,0,32,32"),
            ("west_mage", "unit/west_mage.png", "object", "0,0,32,32"),
            ("west_priest", "unit/west_priest.png", "object", "0,0,32,32"),
            ("west_crusader", "unit/west_crusader.png", "object", "0,0,32,32"),
            ("troll", "unit/troll.png", "object", "0,0,32,32"),
            ("spirit", "unit/spirit.png", "object", "0,0,32,32"),
            ("skeleton", "unit/skeleton.png", "object", "0,0,32,32"),
            ("south_zealot", "unit/south_zealot.png", "object", "0,0,32,32"),
            ("cow", "unit/cow.png", "object", "0,0,32,32"),
            ("caravan", "unit/caravan.png", "object", "0,0,32,32"),
            ("bear", "unit/bear.png", "object", "0,0,32,32"),
            ("brute", "unit/brute.png", "object", "0,0,32,32"),
            ("dwarf", "unit/dwarf.png", "object", "0,0,32,32"),
            ("west_ghost", "unit/west_ghost.png", "object", "0,0,32,32"),
            ("prophet", "unit/prophet.png", "object", "0,0,32,32"),
            ("catapult", "unit/catapult.png", "object", "0,0,64,64"),
            ("west_castle", "building/west castle.png", "object", "0,0,160,160"),
            ("west_house", "building/west houses.png", "object", "0,0,64,64"),
            ("west_barrack", "building/west barrack.png", "object", "0,0,96,96"),
            ("west_storage", "building/west storage.png", "object", "0,0,64,64"),
            ("west_lumber", "building/west lumbermill.png", "object", "0,0,96,96"),
            ("west_farm", "building/west farm.png", "object", "0,0,96,96"),
            ("west_harbor", "building/west harbor.png", "object", "0,0,96,96"),
            ("west_blacksmith", "building/west blacksmith.png", "object", "0,0,96,96"),
            ("west_workshop", "building/west workshop.png", "object", "0,0,96,96"),
            ("west_tavern", "building/west tavern.png", "object", "0,0,96,96"),
            ("west_stable", "building/west stable.png", "object", "0,0,96,96"),
            ("west_market", "building/west market.png", "object", "0,0,96,96"),
            ("west_cathedral", "building/west cathedral.png", "object", "0,0,128,128"),
            ("west_magetower", "building/west mage.png", "object", "0,0,128,128"),
            ("west_tcguild", "building/west guild.png", "object", "0,0,128,128"),
            ("west_academy", "building/west academy.png", "object", "0,0,128,128"),
            ("west_outpost", "building/west outpost.png", "object", "0,0,96,96"),
            ("dummy", "building/dummy.png", "object", "0,0,32,32"),
            ("south_magicworkshop", "building/south magic workshop.png", "object", "0,0,96,96"),
            ("field", "building/fields.png", "selection", "0,0,96,96"),
            ("wall_wood", "building/walls/wood.png", "object", "0,0,32,32"),
            ("wall_stone", "building/walls/stone.png", "object", "0,0,32,32"),
            ("bridge", "building/bridge/bridge.png", "object", "0,0,160,64"),
            ("gw0_anim", "building/gates/gw0_anim.png", "object", "32,64,224,32"),
            ("gw2_anim", "building/gates/gw2_anim.png", "object", "160,64,32,192"),
            ("gs0_anim", "building/gates/gs0_anim.png", "object", "32,64,224,32"),
            ("gs2_anim", "building/gates/gs2_anim.png", "object", "160,64,32,192"),
            ("tower_wood", "building/tower wood.png", "object", "0,0,64,64"),
            ("tower_wood2", "building/tower wood 2.png", "object", "0,0,64,64"),
            ("tower_stone", "building/tower stone.png", "object", "0,0,64,64"),
            ("tower_stone2", "building/tower stone 2.png", "object", "0,0,64,64"),
            ("magic_gateway", "building/magic gateway.png", "object", "0,0,96,96"),
            ("res_gold", "scenery/res gold.png", "object", "0,0,64,64"),
            ("res_stone", "scenery/res stone.png", "object", "0,0,64,64"),
            ("west_peon", "unit/west peasant.png", "object", "10,10,30,30"),
        ]));

        // The castle's DAT grid cuts its four corners (2 = free), like most large buildings.
        source.Add("manifests/footprints.json", Json(w =>
        {
            w.WriteStartArray();
            w.WriteStartObject();
            w.WriteString("source", "images/building/west castle.footprint");
            w.WriteStartArray("footprint");
            foreach (int v in new[] { 0, 0, 159, 159 })
            {
                w.WriteNumberValue(v);
            }

            w.WriteEndArray();
            w.WriteNumber("gridWidth", 5);
            w.WriteNumber("gridHeight", 5);
            w.WriteStartArray("grid");
            for (int y = 0; y < 5; y++)
            {
                for (int x = 0; x < 5; x++)
                {
                    w.WriteNumberValue((x is 0 or 4) && (y is 0 or 4) ? 2 : 0);
                }
            }

            w.WriteEndArray();
            w.WriteNumber("frameBoxes", -1);
            w.WriteEndObject();

            // The grass rock's grid: its left cell closed, its right one free.
            w.WriteStartObject();
            w.WriteString("source", "images/terrain/grass/scenery/go_boulder 1.footprint");
            w.WriteStartArray("footprint");
            foreach (int v in new[] { 0, 0, 63, 31 })
            {
                w.WriteNumberValue(v);
            }

            w.WriteEndArray();
            w.WriteNumber("gridWidth", 2);
            w.WriteNumber("gridHeight", 1);
            w.WriteStartArray("grid");
            w.WriteNumberValue(0);
            w.WriteNumberValue(2);
            w.WriteEndArray();
            w.WriteNumber("frameBoxes", -1);
            w.WriteEndObject();
            w.WriteEndArray();
        }));
        return source;
    }

    // the technologies table, the upgrades table (invented times and costs), a reduced, partly permuted west tree, and the command cards
    // (the menu table, the orders table) that say which building researches what.
    private static void AddTechnologyTables(MemorySource source)
    {
        var technologies = new List<(string, List<(string, string)>)>();
        for (int i = 0; i < TechnologyKeys.Count; i++)
        {
            // Invented: times end in 3 ms and gold amounts in 4, which no reference value does.
            technologies.Add((TechnologyKeys[i], [("displayname", "Synthetic " + i.ToString(CultureInfo.InvariantCulture)),
                ("time", (10_003 + (i * 1000)).ToString(CultureInfo.InvariantCulture)), ("gold", (104 + (i * 10)).ToString(CultureInfo.InvariantCulture))]));
        }

        source.Add("tables/technologies.json", Ini("technologies", [.. technologies]));
        var upgrades = new List<(string, List<(string, string)>)>();
        for (int i = 0; i < UpgradeKeys.Count; i++)
        {
            upgrades.Add((UpgradeKeys[i].Key, [("displayname", "Synthetic upgrade " + i.ToString(CultureInfo.InvariantCulture)),
                ("time", (2_003 + (i * 500)).ToString(CultureInfo.InvariantCulture)), (i < 4 ? "wood" : "stone", (21 + (i * 10)).ToString(CultureInfo.InvariantCulture))]));
        }

        source.Add("tables/upgrades.json", Ini("upgrades", [.. upgrades]));
        source.Add("tables/techtree-west.json", Ini("techtree-west",
        [
            ("depend",
            [
                ("cow", "tech_livestock"), ("galleon", "tech_usury"), ("bridge", "tech_architecture"), ("wall_stone", "tech_architecture"),
                ("gate_stone", "tech_architecture"), ("up_wall_stone", "tech_architecture"), ("up_gate_stone", "tech_architecture"),
                ("up_stower", "tech_architecture"), ("up_stower2_1", "tech_cannontower"), ("up_stower2_2", "tech_cannontower"),
                ("academy", "tech_learning"), ("tech_halberd", "tech_scalearmor"), ("tech_chainmail", "tech_platearmor"), ("tech_tactics", "tech_bodybuilding"),
                ("tech_irrigation", "tech_livestock"),
            ]),
            ("required", [("knight", "stable"), ("workshop", "blacksmith"), ("market", "merchant_guild")]),
            ("orders", [("spell_heal", "tech_healing"), ("loan", "tech_usury"), ("spell_freeze", "tech_freeze"), ("raisedead", "tech_necromancy"), ("spell_bless", "tech_bless")]),
        ]));
        source.Add("tables/menu.json", Ini("menu",
        [
            // The castle's card also creates priests, which the unit table gives the cathedral: a building trains what its
            // card creates. A synthetic pairing, adding no type.
            ("west_castle", [("west_peon", "P"), ("tech_feudalism", "D"), ("tech_architecture", "A"), ("tech_learning", "L"), ("west_priest", "R")]),
            ("west_farm", [("cow", "C"), ("tech_fields", "F"), ("tech_irrigation", "I"), ("tech_livestock", "D"), ("tech_cattle_raiding", "P")]),
            ("west_blacksmith", [("tech_temperiron", "T"), ("tech_halberd", "H"), ("tech_scalearmor", "S"), ("tech_chainmail", "C"), ("tech_platearmor", "P")]),
            ("west_lumber", [("tech_woodplus", "S"), ("tech_crossbow", "C"), ("tech_longbow", "L")]),
            ("west_storage", [("tech_goldplus", "G"), ("tech_stoneplus", "S")]),
            ("west_workshop", [("tech_engineering", "E"), ("tech_cannontower", "C")]),
            ("west_academy", [("tech_heroism", "H"), ("tech_warfare", "W"), ("tech_tactics", "T"), ("tech_bodybuilding", "B")]),
            ("west_cathedral", [("tech_fanaticism", "F"), ("tech_devotion", "B"), ("tech_healing", "H")]),
            ("west_tcguild", [("tech_supplystorage", "S"), ("tech_usury", "U"), ("tech_mapmaking", "M")]),
            ("west_magetower", [("tech_concentration", "C")]),
            ("west_harbor", [("tech_landingtactics", "L"), ("tech_greatwall", "G")]),
            ("tower_wood", [("attack", "A"), ("up_wtower2", "G")]),
            ("tower_wood2", [("up_stower", "G"), ("up_stower2_1", "C")]),
            ("tower_stone", [("up_stower2_2", "C")]),
            ("wall_wood", [("up_wall_stone", "S")]),
            ("gate_wood_00", [("gateopen", "O"), ("up_gate_stone", "S")]),
            ("west_galleon", [("up_ship_level2", "L")]),
            // A reduced, mixed caster card: one mage casts the spells of all three civilizations.
            ("west_mage", [("spell_lightning", "L"), ("spell_freeze", "Z"), ("spell_summon_bats", "T"), ("spell_cloak", "I"), ("spell_firerain", "R"),
                ("spell_whirlpool", "W"), ("spell_turntostone", "U"), ("spell_berserk", "X"), ("spell_magicvision", "V"), ("raisedead", "D"),
                ("spell_summon_golem", "O"), ("spell_summon_skybarge", "C"), ("spell_flamebolt", "F")]),
            ("west_priest", [("spell_heal", "H"), ("spell_bless", "B"), ("spell_raiseexp", "Y")]),
            ("south_peon", [("become_zealot", "J"), ("bribe", "I")]),
            ("south_magicworkshop", [("build_item", "I")]),
        ]));
        var orders = new List<(string, List<(string, string)>)>();
        foreach (string tech in TechnologyKeys)
        {
            orders.Add((tech, [("ACTION", "TECHNOLOGY"), ("CLASSNAME", tech), ("IMG", "1")]));
        }

        foreach ((string key, string? into) in UpgradeKeys)
        {
            orders.Add((key, [("ACTION", "UPGRADE " + (into ?? key)), ("CLASSNAME", key), ("IMG", "2")]));
        }

        orders.Add(("west_peon", [("ACTION", "CREATE peon"), ("CLASSNAME", "peon"), ("IMG", "3")]));
        orders.Add(("west_priest", [("ACTION", "CREATE priest"), ("CLASSNAME", "priest"), ("IMG", "5")]));
        orders.Add(("gateopen", [("ACTION", "gateopen"), ("IMG", "4")]));
        foreach (string spell in SpellOrders)
        {
            orders.Add((spell, [("ACTION", "spell " + spell), ("PLACE", "command_spell"), ("IMG", "905")]));
        }

        orders.Add(("raisedead", [("ACTION", "raisedead"), ("PLACE", "command_spell"), ("IMG", "906")]));
        orders.Add(("cloak", [("ACTION", "cloak"), ("IMG", "907")]));
        orders.Add(("murder", [("ACTION", "murder"), ("PLACE", "command_murder"), ("IMG", "908")]));
        orders.Add(("become_zealot", [("ACTION", "become_zealot"), ("IMG", "909")]));
        orders.Add(("bribe", [("ACTION", "bribe"), ("PLACE", "command_bribe"), ("IMG", "910")]));
        orders.Add(("build_item", [("ACTION", "build_item"), ("IMG", "911")]));
        source.Add("tables/orders.json", Ini("orders", [.. orders]));
    }

    private static void AddObjects(MemorySource source)
    {
        AddObjectSections(source, "PEON", [("general", [("class", "peon"), ("type", "unit")]), ("west", [("image", "west_peon"), ("max_obj_in_holder", "6")]), ("south", [("image", "south_peon"), ("max_obj_in_holder", "6"), ("menu", "south_peon")])]);
        AddObject(source, "footman", "unit", "west", "west_footman", extra: [("image_attack", "west_footman_attack"), ("max_obj_in_holder", "7")]);
        AddObject(source, "archer", "unit", "west", "west_archer1", extra: [("image_attack", "west_archer1_attack"), ("max_obj_in_holder", "7")]);
        AddObject(source, "maceman", "unit", "west", "west_maceman", extra: [("max_obj_in_holder", "7")]);
        AddObject(source, "knight", "unit", "west", "west_knight", extra: [("max_obj_in_holder", "7")]);
        AddObject(source, "pikeman", "unit", "west", "west_pikeman", extra: [("max_obj_in_holder", "7")]);
        AddObject(source, "mage", "unit", "west", "west_mage", extra: [("max_mana", "90"), ("menu", "west_mage"), ("max_obj_in_holder", "7")]);
        AddObject(source, "priest", "unit", "west", "west_priest", extra: [("max_mana", "95"), ("menu", "west_priest"), ("max_obj_in_holder", "7")]);
        AddObject(source, "crusader", "unit, mounted", "west", "west_crusader", extra: [("max_obj_in_holder", "7")]);
        AddObject(source, "bat", "unit", "common", "bat", teren: "0");
        AddObject(source, "troll", "unit", "common", "troll", extra: [("max_obj_in_holder", "7")]);
        AddObject(source, "dragon", "unit", "common", "dragon", teren: "0");
        AddObject(source, "spirit", "unit", "common", "spirit", extra: [("max_obj_in_holder", "7")]);
        AddObject(source, "skeleton", "unit", "common", "skeleton", extra: [("max_obj_in_holder", "7")]);
        AddObjectSections(source, "CARPET", [("general", [("class", "skybarge"), ("locomotion", "0"), ("type", "unit")]), ("common", [("image", "skybarge"), ("max_obj_in_holder", "6")]), ("accept", [("infantryunits", string.Empty), ("mountedunits", string.Empty)])]);
        AddObject(source, "zealot", "unit", "south", "south_zealot", extra: [("max_obj_in_holder", "7")]);
        AddObject(source, "arcane_workshop", "building, capture", "south", "south_magicworkshop", extra: [("menu", "south_magicworkshop")]);
        AddObject(source, "dummy", "building", "common", "dummy");
        AddObjectSections(source, "CRUSADE_ANCHOR", [("general", [("class", "CrusadeAnchor"), ("locomotion", "1")]), ("west", [("menu", "crusade_anchor"), ("cost", "1100g,1900f"), ("fog_range", "4")])]);
        AddObjectSections(source, "FOG_REVEALER", [("general", [("class", "fog_revealer")]), ("common", [("fog_range", "9")])]);
        AddObjectSections(source, "ITEM", [("general", [("class", "item"), ("type", "item")]), ("common", []), ("enter", [("infantryunits", string.Empty), ("mountedunits", string.Empty)])]);
        AddObjectSections(source, "ITEM_HEALTH", [("general", [("class", "item_health"), ("type", "item")]), ("common", [("menu", "resitem")]), ("enter", [("infantryunits", string.Empty), ("mountedunits", string.Empty)])]);
        AddObjectSections(source, "ITEM_MAGIC", [("general", [("class", "item_magic"), ("type", "item")]), ("common", [("menu", "resitem")]), ("enter", [("infantryunits", string.Empty)])]);
        AddObjectSections(source, "ITEM_PLUSPLUS", [("general", [("class", "item_plusplus"), ("type", "item")]), ("common", [("menu", "resitem")]), ("enter", [("infantryunits", string.Empty), ("mountedunits", string.Empty)])]);
        AddObjectSections(source, "ITEM_SCROLL", [("general", [("class", "item_scroll"), ("type", "item")]), ("common", [("menu", "resitem")]), ("enter", [("infantryunits", string.Empty), ("mountedunits", string.Empty)])]);
        AddObjectSections(source, "ITEM_SOUL", [("general", [("class", "item_soul"), ("type", "item")]), ("common", [("menu", "item_soul")]), ("enter", [("infantryunits", string.Empty), ("mountedunits", string.Empty)])]);
        AddObjectSections(source, "ITEM_FLAG", [("general", [("class", "item_flag"), ("type", "item")]), ("common", [("menu", "resitem")]), ("enter", [("peon", string.Empty)])]);
        AddObjectSections(source, "RESITEM", [("general", [("class", "resitem")]), ("common", [("menu", "resitem")]), ("enter", [("peon", string.Empty), ("infantryunits", string.Empty), ("castle", string.Empty)])]);
        AddObjectSections(source, "OUTPOST", [("general", [("class", "outpost"), ("type", "building, capture")]), ("damage", [("00", "85,15"), ("01", "75,25"), ("02", "65,35")]), ("west", [("image", "west_outpost"), ("max_obj_in_holder", "40")]), ("accept", [("allunits", string.Empty)])]);
        AddObjectSections(source, "CASTLE", [("general", [("class", "castle"), ("type", "building, capture")]), ("damage", [("00", "95,5"), ("01", "95,5"), ("02", "85,15")]), ("west", [("image", "west_castle"), ("pop_count", "24"), ("menu", "west_castle"), ("max_obj_in_holder", "45")]), ("accept", [("allunits", string.Empty)])]);
        AddObject(source, "house", "building, capture", "west", "west_house", extra: [("pop_count", "12")]);
        AddObject(source, "barrack", "building, capture", "west", "west_barrack");
        AddObject(source, "storage", "building, capture", "west", "west_storage", extra: [("menu", "west_storage")]);
        AddObject(source, "lumber", "building, capture", "west", "west_lumber", extra: [("menu", "west_lumber")]);
        AddObject(source, "farm", "building, capture", "west", "west_farm", extra: [("menu", "west_farm")]);
        AddObject(source, "harbor", "building, capture", "west", "west_harbor", extra: [("menu", "west_harbor")]);
        AddObject(source, "blacksmith", "building, capture", "west", "west_blacksmith", extra: [("menu", "west_blacksmith")]);
        AddObject(source, "workshop", "building, capture", "west", "west_workshop", extra: [("menu", "west_workshop")]);
        AddObject(source, "tavern", "building, capture", "west", "west_tavern");
        AddObject(source, "stable", "building, capture", "west", "west_stable");
        AddObject(source, "market", "building, capture", "west", "west_market");
        AddObject(source, "cathedral", "building, capture", "west", "west_cathedral", extra: [("menu", "west_cathedral")]);
        AddObject(source, "mage_tower", "building, capture", "west", "west_magetower", extra: [("menu", "west_magetower")]);
        AddObject(source, "merchant_guild", "building, capture", "west", "west_tcguild", extra: [("menu", "west_tcguild")]);
        AddObject(source, "academy", "building, capture", "west", "west_academy", extra: [("menu", "west_academy")]);
        AddObject(source, "field", "building", "common", "field");
        AddObject(source, "wall_wood", "building", "common", "wall_wood", extra: [("menu", "wall_wood")]);
        AddObject(source, "wall_stone", "building", "common", "wall_stone");
        AddObject(source, "gate_wood", "building", "common", "anim_none", extra: [("menu", "gate_wood_00")]);
        AddObject(source, "gate_stone", "building", "common", "anim_none");
        AddObject(source, "bridge", "building", "common", "bridge");
        AddObject(source, "tower_wood", "building, capture", "common", "tower_wood", file: "tower wood", extra: [("menu", "tower_wood")]);
        AddObject(source, "tower_wood2", "building, capture", "common", "tower_wood2", file: "tower wood2", extra: [("menu", "tower_wood2")]);
        AddObject(source, "tower_stone", "building, capture", "common", "tower_stone", file: "tower stone", extra: [("menu", "tower_stone")]);
        AddObject(source, "tower_stone2", "building, capture", "common", "tower_stone2", file: "tower stone2", extra: [("max_damage", "45"), ("min_attack_range", "1")]);
        AddObject(source, "catapult", "unit", "common", "catapult", teren: "1", extra: [("min_attack_range", "3")]);
        AddObjectSections(source, "GALLEON", [("general", [("class", "galleon"), ("locomotion", "2"), ("type", "unit")]), ("damage", [("00", "85,15"), ("01", "75,25"), ("02", "65,35")]), ("common", [("image", "galleon"), ("menu", "west_galleon"), ("max_obj_in_holder", "20")]), ("accept", [("earthunits", string.Empty)])]);
        AddObjectSections(source, "HULK", [("general", [("class", "hulk"), ("locomotion", "2"), ("type", "unit")]), ("common", [("image", "hulk"), ("max_obj_in_holder", "12")]), ("accept", [("earthunits", string.Empty)])]);
        AddObjectSections(source, "XEBEC", [("general", [("class", "xebec"), ("locomotion", "2"), ("type", "unit")]), ("common", [("image", "xebec"), ("max_obj_in_holder", "6")]), ("accept", [("earthunits", string.Empty)])]);
        AddObject(source, "fishing_boat", "unit", "common", "boat", teren: "2");
        AddObject(source, "cow", "unit, animal", "common", "cow", teren: "1", extra: [("max_mana", "40")]);
        AddObjectSections(source, "TRADER", [("general", [("class", "trader"), ("type", "unit, mounted")]), ("west", [("image", "caravan"), ("max_obj_in_holder", "9")]), ("accept", [("infantryunits", string.Empty)])]);
        AddObject(source, "bear", "unit, animal", "common", "bear", teren: "1");
        AddObject(source, "brute", "unit", "common", "brute");
        AddObject(source, "dwarf", "unit", "common", "dwarf");
        AddObject(source, "skeleton", "unit", "common", "skeleton");
        AddObject(source, "ghost", "unit", "common", "west_ghost");
        AddObject(source, "prophet", "unit", "common", "prophet");
        AddObject(source, "portal", "building", "common", "magic_gateway");
        AddObject(source, "fishpatch", null, "common", "FISH_1", teren: "2");
        AddObject(source, "res_gold", null, "common", "res_gold", file: "res gold");
        AddObject(source, "res_stone", null, "common", "res_stone", file: "res stone");
    }

    private static void AddObject(MemorySource source, string cls, string? type, string civ, string image, string? file = null, string? teren = null, (string Key, string Value)[]? extra = null)
    {
        var general = new List<(string, string)> { ("class", cls) };
        if (type is not null)
        {
            general.Add(("type", type));
        }

        if (teren is not null)
        {
            general.Add(("locomotion", teren));
        }

        var section = new List<(string, string)> { ("image", image) };
        section.AddRange(extra ?? []);
        source.Add($"tables/objects/{file ?? cls}.json", Ini($"objects/{file ?? cls}", [("general", general), (civ, section)]));
    }

    private static void AddObjectSections(MemorySource source, string file, (string Section, List<(string Key, string Value)> Entries)[] sections)
        => source.Add($"tables/objects/{file.ToLowerInvariant()}.json", Ini($"objects/{file.ToLowerInvariant()}", sections));

    private static byte[] Tsv(string name, string[] header, string[][] rows) => Json(w =>
    {
        w.WriteStartObject();
        w.WriteString("source", name);
        w.WriteNumber("codePage", 1252);
        w.WriteStartArray("header");
        foreach (string h in header)
        {
            w.WriteStringValue(h);
        }

        w.WriteEndArray();
        w.WriteStartArray("rows");
        foreach (string[] row in rows)
        {
            w.WriteStartArray();
            foreach (string cell in row)
            {
                w.WriteStringValue(cell);
            }

            w.WriteEndArray();
        }

        w.WriteEndArray();
        w.WriteEndObject();
    });

    private static byte[] Ini(string name, (string Section, List<(string Key, string Value)> Entries)[] sections) => Json(w =>
    {
        w.WriteStartObject();
        w.WriteString("source", name);
        w.WriteNumber("codePage", 1252);
        w.WriteStartArray("sections");
        int line = 1;
        foreach ((string section, List<(string Key, string Value)> entries) in sections)
        {
            w.WriteStartObject();
            w.WriteString("name", section);
            w.WriteNumber("line", line++);
            w.WriteStartArray("entries");
            foreach ((string key, string value) in entries)
            {
                w.WriteStartArray();
                w.WriteStringValue(key);
                w.WriteStringValue(value);
                w.WriteEndArray();
                line++;
            }

            w.WriteEndArray();
            w.WriteEndObject();
        }

        w.WriteEndArray();
        w.WriteEndObject();
    });

    // Attack animations: rows, the action row and the frame delays.
    private static readonly (string Name, string Image, int Rows, int ActionRow, string Delay)[] AttackSprites =
    [
        ("west_footman_attack", "unit/west footman attack.png", 10, 6, "140,140,140,140,140,140,138,140,140,140"),
        ("west_archer1_attack", "unit/west archer1 attack.png", 14, 11, "86,86,85,86,86,85,86,86,85,86,86,85,86,86"),
    ];

    private static byte[] SpriteIndex(bool scenery, (string Name, string Image, string BoxKey, string Box)[] entries) => Json(w =>
    {
        w.WriteStartArray();
        foreach ((string name, string image, int rows, int action, string delay) in AttackSprites)
        {
            w.WriteStartObject();
            w.WriteString("name", name);
            w.WriteString("ini", "images");
            w.WriteString("image", image);
            w.WriteNull("asset");
            w.WriteStartObject("properties");
            foreach ((string k, string v) in new[] { ("image", image), ("rows", rows.ToString(CultureInfo.InvariantCulture)), ("actionrow", action.ToString(CultureInfo.InvariantCulture)), ("delay", delay) })
            {
                w.WriteStartArray(k);
                w.WriteStringValue(v);
                w.WriteEndArray();
            }

            w.WriteEndObject();
            w.WriteEndObject();
        }

        foreach ((string name, string image, string boxKey, string box) in entries)
        {
            w.WriteStartObject();
            w.WriteString("name", name);
            w.WriteString("ini", "images");
            w.WriteString("image", image);
            w.WriteNull("asset");
            w.WriteStartObject("properties");
            w.WriteStartArray("image");
            w.WriteStringValue(image);
            w.WriteEndArray();
            w.WriteStartArray(boxKey);
            w.WriteStringValue(box);
            w.WriteEndArray();
            w.WriteEndObject();
            w.WriteEndObject();
        }

        foreach ((string name, string ini, string image, string box, string terrains, string shown) in scenery ? SceneryEntries : [])
        {
            w.WriteStartObject();
            w.WriteString("name", name);
            w.WriteString("ini", ini);
            w.WriteString("image", image);
            w.WriteNull("asset");
            w.WriteStartObject("properties");
            foreach ((string k, string v) in new[] { ("image", image), ("object", box), ("terrains", terrains), ("displayname", shown), ("ruinpoints", name.StartsWith("gr_", StringComparison.Ordinal) ? "5" : "0") })
            {
                w.WriteStartArray(k);
                w.WriteStringValue(v);
                w.WriteEndArray();
            }

            w.WriteEndObject();
            w.WriteEndObject();
        }

        w.WriteEndArray();
    });

    // Decoration pictures of the terrain sets: one rock named alike in two sets (grass's with a DAT grid that
    // leaves its right cell free, summer's without one), and a common statue of 2 x 2 cells.
    private static readonly (string Name, string Ini, string Image, string Box, string Terrains, string Shown)[] SceneryEntries =
    [
        ("go_boulder_1", "images/terrain/grass.scenery", "terrain/grass/scenery/go_boulder 1.png", "5,2,64,32", "land", "Boulder"),
        ("go_boulder_1", "images/terrain/summer.scenery", "terrain/summer/scenery/go_boulder 1.png", "5,2,32,32", "land", "Boulder"),
        ("gr_statue_1", "images/terrain/common.scenery", "terrain/common/gr_statue 1.png", "0,0,64,64", "land", "Special Locations"),
    ];

    private static byte[] Json(Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
        {
            write(writer);
        }

        return stream.ToArray();
    }
}
