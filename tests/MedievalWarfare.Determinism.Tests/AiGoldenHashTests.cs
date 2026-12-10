using System;
using System.Linq;
using System.Text;
using MedievalWarfare.AI.Plans;
using MedievalWarfare.AI.Runtime;
using MedievalWarfare.AI.Scenarios;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.Rules;
using MedievalWarfare.Core.Hashing;
using MedievalWarfare.Core.Serialization;
using MedievalWarfare.Sim;
using MedievalWarfare.Sim.Commands;
using Xunit;
using Xunit.Abstractions;

namespace MedievalWarfare.Determinism.Tests;

/// <summary>Cross-platform determinism of the AI: four AI kingdoms with the engine-default script on the
/// synthetic base ruleset must issue the same commands and produce the same hash stream on every OS, runtime,
/// configuration and worker count. The AI is part of the lockstep, so any divergence here is a desync.
/// </summary>
public class AiGoldenHashTests(ITestOutputHelper output)
{
    // Changing the AI (interpreter, executors, default script), a gameplay system, the scenario or the hashed layout
    // changes these values on purpose: update them in the same commit and say why. History: (part B) first; PR #20
    // review (duplicate goals once per run, bounded site searches); rebase onto -A (#21: economy, construction and
    // research rules change the match); research state and executor (the AI state now records the research view,
    // players get their civilization set); -F (#23: fog, diplomacy, victory change the match; the AI respects
    // stances); -A; naval (: synthetic hulk and xebec shift type ids, ships leave the census army and
    // workers, the naval executor runs first and does nothing on this land map); crowded landings: a unit whose goal
    // is taken by a standing unit settles next to it sooner. the TIME column is 1.25 s per unit: every
    // training and construction takes 25 % longer. SPEED 4 is 40 px/s (operator capture, unit-speed):
    // speedPixelsPerSecondPerPoint 12 -> 10, every unit walks a sixth slower. the engine ignores SPEED: measured
    // classes walk at their own speed (foot 40 px/s, mounted 72...). peasants gather 900 ms per unit, not 1,000.
    // fields are walkable and their farmers work on them; a claimed cow stops; a milker waits for the milk to regrow
    // until the pail is full. the AI's tactics weigh threats by difficulty (towers and buildings at home, waves and
    // retreat by power, targets by danger, gatherers avoid towers); a unit on a move-advance answers fire. a unit
    // still walking to a structure works on, fights or boards it only next to it (interactionTouchPx 12, in the
    // ruleset hash). the gather point and the waves' move-advance goals snap to the nearest reachable ground. queues
    // of entries (the AI keeps at most 10 items queued, as before), loads but milk appear at once, the next node
    // toward the drop-off, units leave on free tiles, idle peasants find work; layout 8. every load goes to the
    // drop-off nearest to where it was gathered. the spies' disguise store joins the hashed layout (version 9): the
    // hashes only, the commands are the same. one peasant per field: the AI's farmers spread over its fields, it
    // budgets wood for the missing ones and sends idle workers on to the next resource, so its economy and its
    // commands change. the waypoint store joins the hashed layout (version 10): the hashes only. footmen and archers
    // strike at the action row of their attack animations: the fights and so the commands change. the corner slide
    // and allies as friends in movement: the fights and so the commands change. the curse, hypnosis, the banshee and
    // the Messiah a synthetic Messiah shifts type ids, status effects grow (hashed layout 13):
    // the commands name the shifted type ids. workers take a tile of their own next to what they work at and are not
    // shoved there by the others of the same object: the economy changes, and so the commands. soldiers attacking a
    // building take tiles of their own around it: the fights, so the commands. a unit held up goes round every unit's
    // tile, waits only behind one entering its tile, takes another target when its walks end short, and faces where
    // it steps: the commands. each step from a short search round the units standing in the way: the commands. the
    // engine's blows and firing periods, farmers on their fields' middle tile: the fights and the economy, so the
    // commands.
    private const ulong GoldenCommandStream = 0x8432FD39331669F5UL;
    // items keep their own spell, effect and look (layout 11): the hashes only, the commands are the same. units get
    // the engine's body: crowds space out, the economy and the waves change; the run is now 10 minutes. queued
    // orders gain a kind and a target, explorers an area (hashed layout 12): the hashes only. rules from 's
    // reading of the engine: gathered crusaders in the kingdom state, loads raised by the gathering technologies,
    // ship fire rates: the ruleset and the hashes. civilizations in the ruleset's order (west first): the kingdoms'
    // civilization indices, so the hashes only; the commands are the same. movement: the corner slide, allies as
    // friends: the hashes. souls are bound to a unit (item state grows, hashed layout 14), the Messiah takes no magic
    // damage. cows grow meat (a new store, hashed layout 15) that falls as food items peasants carry home. Jewelry:
    // the markets' offers (a new store, hashed layout 16) and the engine's spell numbering for map books. the full
    // hash takes the map's layers and the visibility bitsets as the xxHash3 of 64 KiB chunks, hashed on the workers:
    // the full hashes only (the tick hashes and the match are the same). a spell book keeps its own pool and may be
    // endless (item state grows, hashed layout 17, snapshot 19): the hashes. no spell cooldowns (casters wait only
    // for mana) and spells learned from books (a new store, hashed layout 18, snapshot 20): the hashes. mana regrows
    // 2 a second (Nature 1), a pool below a spell's cost is raised to it, a summon costs its creature's mana (mana
    // state grows, hashed layout 19, snapshot 21): the hashes. the computer picks up and uses items: the hashes.
    // workers take a tile of their own next to what they work at: the hashes. soldiers attacking a building take
    // tiles of their own around it: the hashes. the engine's choice of targets, the next target at once and the
    // calls for help; guards stand within three tiles: the hashes. land units step cell by cell, one to a tile
    // (hashed layout 20): the hashes. a field is ready the moment it is placed and its farmer works its middle tile:
    // the hashes. a unit held up goes round every unit's tile, waits only behind one entering its tile, takes another
    // target when its walks end short, and faces where it steps: the hashes. each step from a short search round the
    // units standing in the way: the hashes. the decals carry their look and the rubble that stays (hashed state):
    // the hashes. shells and bolts land on a tile and hurt the square round it; a new store: the hashes. the
    // engine's blows, firing periods and fields: the hashes.
    private const ulong GoldenHashStream = 0x82E8D727788C2DE9UL;
    private const ulong GoldenFinalFullHash = 0x78A16024C64F3C62UL;

    // 10 minutes.
    private const int Ticks = 12000;

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Ai_skirmish_produces_the_golden_hashes(int workers)
    {
        Ruleset ruleset = SyntheticContent.CompileRuleset();
        AiProgram program = DefaultPlan.Create();
        using var scenario = new AiSkirmishScenario(ruleset, program, new AiSkirmishOptions { Players = 4, MapSize = 128, Seed = 0x5EED_A1UL }, workers);
        var states = new StateHasher();
        var commands = new StateHasher();
        var wire = new BinaryBufferWriter(1024);
        for (int t = 0; t < Ticks; t++)
        {
            TickResult result = scenario.RunTick();
            states.Add(result.StateHash).Add(result.FullHash ?? 0UL);
            wire.Clear();
            CommandCodec.WriteBatch(wire, scenario.Ai.LastCommands);
            commands.Add(wire.WrittenSpan);
        }

        ulong final = scenario.Simulation.ComputeFullHash();
        output.WriteLine($"workers={workers} runtime={Environment.Version} commands={commands.GetCurrentHash():X16} stream={states.GetCurrentHash():X16} final={final:X16} {scenario.Describe()}");
        // The computer plays: it gives orders, trains, and sends waves (since a kingdom's soldiers answer the calls
        // for help of its defence, and p0 sends its first wave after 10 minutes, the others before).
        Assert.True(scenario.Ai.Issued(0) > 0 && scenario.Trained(0) > 0 && scenario.Ai.Players.Any(p => p.Waves > 0), scenario.Describe());
        Assert.Equal(GoldenCommandStream, commands.GetCurrentHash());
        Assert.Equal(GoldenHashStream, states.GetCurrentHash());
        Assert.Equal(GoldenFinalFullHash, final);
    }
}
