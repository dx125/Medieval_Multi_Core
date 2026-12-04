using System;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.Rules;
using MedievalWarfare.Core.Hashing;
using MedievalWarfare.Sim;
using MedievalWarfare.Sim.Scenarios;
using Xunit;
using Xunit.Abstractions;

namespace MedievalWarfare.Determinism.Tests;

/// <summary>
/// Cross-platform determinism of the gameplay systems: the economy-and-combat scenario —
/// base ruleset compiled from the synthetic tables, bases, harvesting, house building, training, and a battle of
/// four kingdoms — must give the same hash stream on Windows x64, Linux x64 and macOS arm64, on .NET 8 and .NET 10, in
/// Debug and Release and with any worker count. The ruleset hash is pinned too: the compiler is deterministic.
/// </summary>
public class GameplayGoldenHashTests(ITestOutputHelper output)
{
    // Changing the rules compiler, the base YAML, the synthetic tables, a gameplay system, the scenario or the
    // hashed layout changes these values on purpose: update them in the same commit and say why. History: (part C)
    // first; every unit, building, technology and upgrade imported; research, upgrades,
    // capture, repair, fire, gates, bridges and the new stores; the bot researches castle technologies; then
    // resistanceScale 100 -> 1000: only the ruleset hash changed, no hit on a building happens in these 1,600 ticks;
    // then (review of PR #21) paid, crew-limited repair, rate-limited gates, paid refunds, and a bot that attacks and
    // captures houses, repairs, builds a gate, drags a wall and bridges a river (the map gains a river per base);
    // then maxGateChangesPerTick 16 -> 4 (review): ruleset hash only; then the world systems:
    // visibility, diplomacy (kingdoms 0 and 1 ally, 2 turns neutral to 3), tributes, two markets and a caravan per
    // kingdom (0 and 1 trade under notech), a magic gateway, bears and wild cows in the middle, Standard victory
    // evaluation; new synthetic rows (trader, gateway, bear, orc, dwarf, ghost, skeleton); then (stream E, ADRs
    // 0090-0096) combat, experience, holders, items and magic: projectiles, splash, the new stores, spells, stances;
    // the map gains a mage, a priest and a catapult per base and items at the center; the bot researches Learning
    // first, garrisons and unloads soldiers, casts, bombards the center and picks items up; then a tavern for
    // kingdoms 0 and 1, who hire a mercenary group and a hero, and the tavern settings in the ruleset; then the inert
    // entity common.ground_object: entity type ids after it shift, which every hash sees; then (naval, ADRs
    // 0140-0143) synthetic hulk and xebec rows, two naval stores, boats fish only water nodes, no auto-chasing across
    // the shore; then a unit whose goal is taken by a standing unit settles next to it after 20 ticks, docks keep
    // clear of other ships. the TIME column is 1.25 s per unit: every training and construction takes 25 %
    // longer. a cow node carries its own load (ResourceNode.carry, hashed into the ruleset): only the ruleset hash
    // moves. SPEED 4 is 40 px/s (operator capture, unit-speed): speedPixelsPerSecondPerPoint 12 -> 10, every unit
    // walks a sixth slower; the bot repairs with the nearest busy peasant and picks items up within 24 tiles, so a
    // repair and a pickup still happen in 1,600 ticks. the engine ignores SPEED: measured classes walk at their own
    // speed (foot 40 px/s, mounted 72, troll 47, ghost 67, cow and bear 26); the bot repairs in its base with a crew
    // of three, and each kingdom's first house starts at three quarters of its hit points, so a repair completes
    // whatever the battle does. the day is 37.5 minutes (dayLengthMs 2,250,000, measured on the clock globe): only
    // the ruleset hash moves. peasants gather 900 ms per unit (measured once on wood, applied to every resource), not
    // 1,000. a claimed cow stops where it is, and its milker waits for the milk to regrow until the pail is full
    // instead of carrying home a unit or two at a time; fields are walkable (WalkableFootprint, in the ruleset hash).
    // a unit on a move-advance that is hit fights back and resumes its way; a unit may chase what can hit it. a unit
    // still walking to a structure works on, fights or boards it only next to it (interactionTouchPx 12, in the
    // ruleset hash). a queue takes any number of any items (queue entries; queueCapacity 24 and the idle-work
    // settings in the ruleset hash); loads but milk appear at once; the next node lies toward the drop-off and within
    // reach; units leave a building on free tiles of its open side; peasants of any civilization help on sites; idle
    // peasants find work after 10 s; hashed layout 8. every load goes to the drop-off nearest to where it was
    // gathered. Banking raises the profit at markets (it targeted the castle and did nothing) and Gunpowder raises
    // the cannon towers' attack: the ruleset hash only. (crafting on the command card, 2026-10-21) spell books cost
    // four times more and take twice as long to craft (1.05), two new combat settings: the ruleset hash only. the
    // spies' disguise store joins the hashed layout (version 9); behaviour unchanged. (the help, 2026-10-21) Landing
    // Tactics gives ships 50 % more room, not 4 places: the ruleset hash only. every storage takes gold and stone;
    // spies copy no machine, ship or magic creature: the ruleset hash only. the spy's disguise meter fills in
    // gameplay.disguiseMasteryMs: the ruleset hash only. the meter gains a point every 1.25 s as measured
    // (disguiseMasteryMs 125000): the ruleset hash only. repairs as measured: blows of max / (4 x TIME) every 1.25 s,
    // every repairer at full strength, free: the scenario's damaged houses are repaired more slowly, so the stream
    // and the final hash change too. the unmasking reach of a taken-over unit, two settings: the ruleset hash only.
    // (2026-10-22) one peasant per field (workers 1), catapult stones hurt their own side: the ruleset hash only.
    // items have looks and craft variants, power items are weapons: the ruleset hash. units get the engine's body
    // (14 px from the 32 px object box; terrain footprints stay): the ruleset, the stream and the final hash. Supply
    // Storage and Seafood raise the population limit, Ore Flotation halves what mines lose: the ruleset hash only.
    // gates are 7 x 1 or 1 x 6 with a door of three tiles, bridges turn into their own cells: the bot's gate and
    // bridge change, so the ruleset, the stream and the final hash. civilizations in the ruleset's order (west,
    // south, east, then common), not sorted: every kingdom's civilization index changes, so the ruleset, the stream
    // and the final hash; the match plays the same. the assassin moves as a climber, the cliff-climbing locomotor:
    // only the ruleset hash moves. (code review, 2026-10-22) the castle's Seat trait and the tavern, gambling and
    // loan technologies named in the world settings instead of in code: the ruleset hash only, the match is the same.
    // the curse, hypnosis, the banshee and the Messiah a synthetic Messiah shifts type ids,
    // status effects grow (hashed layout 13): the ruleset and the hashes. caravans carry 500 (Western) or 300
    // (Southern) and load 8 infantry, trade with any market: the ruleset, the stream and the final hash. Tournaments
    // pools experience for the Eastern pupils, Mastery teaches only lower levels: the ruleset hash only. healing,
    // freezing and raise dead skip machines and the bodiless: the ruleset hash only. souls are bound to a unit (item
    // state grows, hashed layout 14), the Messiah takes no magic damage. cows grow meat (a new store, hashed layout
    // 15) that falls as food items peasants carry home. the trade profit as the engine computes it (load x tiles x
    // 40 / (map side x 100), none under 12). experience on the engine's scale: a point per kill, none per damage,
    // level n at 1 + n(n-1)/2, dummies a point per 75 up to level 8, academies +10 to the cap. Jewelry: the markets'
    // offers (a new store, hashed layout 16) and the engine's spell numbering for map books. spells take the
    // engine's ranges and mana: the gameplay bot's casters cast less. the spells' strength, durations and areas as
    // reads them (lightning 150, freeze and confusion by area, bless +5). fire rain and the whirlpool as the
    // reference casts them (the spell fields square, scatter, delayMs, moveMs): only the ruleset hash moves, the
    // scenario casts neither. (code review, 2026-10-23) the crusade gathering pace, the crusaders' arrival and the
    // chase leash read from the ruleset with the same values (three new settings): the ruleset hash only, the match
    // is the same. (code review, 2026-10-23) the experience curve's step is a setting: the ruleset hash only, every
    // level costs what it did. (code review, 2026-10-23) a harbor's reach to the water is a field of its Building
    // trait (coastReachTiles 2, was a constant in Sim, the AI and the build ghost): the ruleset hash only. With both
    // settings (#225 merged after #226) the ruleset hash is the value below. (code review, 2026-10-23) the trait
    // StartingWorker marks the peasants (map builders take the seat and the starting worker by their traits): the
    // ruleset hash only, maps and the match are the same. With the three settings above (#226, #225, then this
    // change) the ruleset hash is the value below. the base spells lose their cooldownMs: the ruleset hash.
    // manaRegenPerMinute 120 and combat.natureManaRegenPercent 50: the ruleset hash. the assassin's murder becomes a
    // blow (effect murder, combat.murderBlowMana): the ruleset hash only. the target categories and priorities, the
    // help and guard radii (combat settings): the ruleset hash. gameplay.movement cells and meleeReachPx 18: the
    // ruleset hash. the field's trait ReadyAtOnce: the ruleset hash only (this scenario places no field). the Minor
    // trait, the night's hours, the meat's picture: the ruleset hash. gateWatchTiles and gateOrderHoldMs replace the
    // gate's reaches: the ruleset hash.
    private const ulong GoldenRulesetHash = 0xFD42CA4616A1AEE6UL;
    // the waypoint store joins the hashed layout (version 10): the hashes only. the footman's and the archer's blows
    // land at the action row of their attack animations (60 % and 78.5 % of the swing, not 50 %): the ruleset, the
    // stream and the final hash change. items keep their own spell, effect and look (layout 11): the stream and the
    // final hash. queued orders gain a kind and a target, explorers an area (hashed layout 12): the hashes only.
    // rules from gathered crusaders in the kingdom state, loads raised by the
    // gathering technologies, ship fire rates: the ruleset and the hashes. technology effects as the engine
    // computes them (whole points, cost and time cuts): the ruleset and the hashes. civilizations in the ruleset's
    // order: the kingdoms' civilization indices, so the hashes. the corner slide and allies as friends in movement
    // (kingdoms 0 and 1 are allies here): the stream and the final hash. the full hash takes the map's layers and the
    // visibility bitsets as the xxHash3 of 64 KiB chunks, hashed on the workers: the full hashes only (the tick
    // hashes and the match are the same). a spell book keeps its own pool and may be endless (item state grows,
    // hashed layout 17, snapshot 19): the hashes. no spell cooldowns (casters wait only for mana) and spells learned
    // from books (a new store, hashed layout 18, snapshot 20): the hashes. mana regrows 2 a second (Nature 1), a pool
    // below a spell's cost is raised to it, a summon costs its creature's mana (mana state grows, hashed layout 19,
    // snapshot 21): the hashes. workers take a tile of their own next to what they work at and are not shoved there
    // by the others of the same object: the stream and the final hash. footmen attacking a building take tiles of
    // their own around it: the stream and the final hash. the engine's choice of targets, the next target at once
    // and the calls for help; guards stand within three tiles: the stream and the final hash. land units step cell by
    // cell, one to a tile (a new store, hashed layout 20): the stream and the final hash. the meat of the cows killed
    // at the center wears its own picture (the item's look): the stream and the final hash. a unit held up goes round
    // every unit's tile, waits only behind one entering its tile, takes another target when its walks end short, and
    // faces where it steps: the stream and the final hash. the bot's gate stands open and closes for strangers at its
    // door, as the engine's: the stream and the final hash. each step from a short search round the units standing
    // in the way: the stream and the final hash. a gate needs the way before its door clear (the ruleset), and walls
    // and gates leave rubble that stays, every decal with its look (hashed state, snapshot 26): the ruleset, the
    // stream and the final hash. shells and bolts land on a tile and hurt the square round it (the ruleset), a store
    // for the flame balls' way (hashed layout 21, snapshot 27): the ruleset, the stream and the final hash. gateways
    // taken by presence and indestructible, cows taken only by Cow Poaching (the ruleset): the scenario's Nature cow
    // is no longer claimed by touch; the ruleset, the stream and the final hash. blows deal A² / (A + D) with the
    // last bonus entry, buildings lose their resistance against damage, towers and warships fire on their own period,
    // fields wither and grow back: the ruleset, the stream and the final hash. casters wait for their mana, the
    // freeze, confusion and the blessing are cast at a point, spells take any kingdom's units, the heal goes on while
    // its unit is wounded (the scenario's priest keeps healing): the ruleset, the stream and the final hash.
    private const ulong GoldenHashStream = 0xF19ECCAED0466CD3UL;
    private const ulong GoldenFinalFullHash = 0xB9D3EDDCD77719EDUL;

    private const int Ticks = 1600;

    private static readonly GameplayScenarioOptions Options = new()
    {
        MapSize = 128,
        Players = 4,
        WorkersPerPlayer = 20,
        SoldiersPerPlayer = 120,
        TreesPerPlayer = 120,
        Seed = 0x5EED_6A3EUL,
        Taverns = true,
    };

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Gameplay_scenario_produces_the_golden_hashes(int workers)
    {
        Ruleset ruleset = SyntheticContent.CompileRuleset();
        using var scenario = new GameplayScenario(ruleset, Options, workers);
        var stream = new StateHasher();
        for (int t = 0; t < Ticks; t++)
        {
            TickResult result = scenario.RunTick();
            stream.Add(result.StateHash).Add(result.FullHash ?? 0UL);
        }

        ulong final = scenario.Simulation.ComputeFullHash();
        output.WriteLine($"workers={workers} runtime={Environment.Version} ruleset={ruleset.ContentHash:X16} stream={stream.GetCurrentHash():X16} final={final:X16} {scenario.Describe()}");
        Assert.True(scenario.Delivered > 0 && scenario.Kills > 0 && scenario.Trained > 0 && scenario.Built > 0 && scenario.Researched > 0, scenario.Describe());
        Assert.True(scenario.M3Events is { Captured: > 0, Fires: > 0, Repaired: > 0 } && scenario.Simulation.World.Gates.Count > 0, scenario.Describe());
        Assert.True(scenario.WorldEvents is { Claimed: > 0, Sales: > 0, Tributes: > 0, Diplomacy: > 0 } && scenario.Hired > 0, scenario.Describe());
        Assert.True(scenario.CombatMagicEvents is { Spells: > 0, Projectiles: > 0, Boarded: > 0, Picked: > 0, Levels: > 0 }, scenario.Describe());
        Assert.Equal(GoldenRulesetHash, ruleset.ContentHash);
        Assert.Equal(GoldenHashStream, stream.GetCurrentHash());
        Assert.Equal(GoldenFinalFullHash, final);
    }
}
