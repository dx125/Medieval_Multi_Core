using System;
using MedievalWarfare.Core.Hashing;
using MedievalWarfare.Sim;
using MedievalWarfare.Sim.Scenarios;
using Xunit;
using Xunit.Abstractions;

namespace MedievalWarfare.Determinism.Tests;

/// <summary>
/// Cross-platform determinism of the sim core: the synthetic scenario — generated map,
/// 2,000 units, bot move orders and delete/respawn churn through the command codec, fork/join movement — must give
/// the same hash stream on Windows x64, Linux x64 and macOS arm64, on .NET 8 and .NET 10, in Debug (overflow policy
/// Throw) and Release (Saturate), and with any worker count. CI's <c>determinism</c> job runs this on all three OSes.
/// </summary>
public class SimGoldenHashTests(ITestOutputHelper output)
{
    // Changing the scenario, a system, the command codec, the hashed layout or a Core primitive changes these values
    // on purpose: update them in the same commit and say why. An unexpected change, or a difference between
    // platforms, is a determinism bug. History: (part A) 06D4D032CD216BBC / 25418CEBC3F46249 -> 297C6D90FC748B9E /
    // 38232E7ED6D36D86: occupancy counts became int instead of ushort, which changes the bytes of the full-state hash
    // only (per-tick hashes are unchanged; the stream includes the full hashes every 20 ticks) -> (part B, ADRs
    // 0021-0025) 271B3EF84BB7433F / F8763BDE53F22E5B: pathfinding and movement replace the straight-line mover; the
    // ruleset, Motion and the hashed layout gained fields (decals, paths, path queue) -> (part B review)
    // B4BF7619451DBAE2 / 56C6C54762811D13: passability version in the map hash, route plans carry portal tiles,
    // enemies block movers, crowd give-up rule -> 2D1E33CB90510133 /
    // C8B62DE0DA848E64: the gameplay stores (combat, worker, resource, construction, production) join the hashed
    // layout, PlayerState holds a resource array and population (the hashed layout); and movers held by an enemy now
    // side-step around it, which changes this four-player scenario's movement. Its units have no gameplay traits
    // otherwise -> B435A37AFB3A1448 / 5A3E1509E520C33D: the stores, the bridge layer,
    // PlayerState technologies and civilization join the hashed layout; behaviour unchanged -> (PR #21 review)
    // CCD85F529731EEC1 / 618722F6DFB2231D: GateState, Production and Construction grew (paid costs), a repair store
    // -> BC950AE8AB330411 / A9EC6EED34BA1812: kingdom state and diplomacy join the tick hash,
    // visibility (stamps, explored, last-seen) the full hash, two stores (trade, Nature homes) the layout -> (
    // stream E,) the  stores join the hashed layout; behaviour unchanged ->
    // 430E1DC0BEC256CB / F0A9532388B6ED2C: the docking and explorer stores join the layout -> ECB4C7BEBF9D9D91 /
    // 793657126549046E: the production queue holds entries (an item and a count) and the worker an idle timer, so the
    // hashed layout version is 8; behaviour unchanged -> 6E50902314F85F51 / E5B45D0EB91557CC: the spies' disguise
    // store joins the layout (version 9); behaviour unchanged. the curse, hypnosis, the banshee and the Messiah as
    // reads them: a synthetic Messiah shifts type ids, status effects grow (hashed layout 13): the hashes
    // only. souls are bound to a unit (item state grows, hashed layout 14), the Messiah takes no magic damage: the
    // hashes. cows grow meat (a new store, hashed layout 15) that falls as food items peasants carry home: the
    // hashes. Jewelry: the markets' offers (a new store, hashed layout 16) and the engine's spell numbering for map
    // books: the hashes. the full hash takes the map's layers and the visibility bitsets as the xxHash3 of 64 KiB
    // chunks, hashed on the workers: the full hashes only (the tick hashes and the match are the same). a spell book
    // keeps its own pool and may be endless (item state grows, hashed layout 17, snapshot 19): the hashes. no spell
    // cooldowns (casters wait only for mana) and spells learned from books (a new store, hashed layout 18, snapshot
    // 20): the hashes. mana regrows 2 a second (Nature 1), a pool below a spell's cost is raised to it, a summon
    // costs its creature's mana (mana state grows, hashed layout 19, snapshot 21): the hashes. a new store for the
    // land units' steps (hashed layout 20; this scenario keeps the continuous movement): the hashes only. the decals
    // carry their look and the rubble that stays (hashed state): the hashes only. a store for the flame balls' way
    // (hashed layout 21; no shots here): the hashes only.
    private const ulong GoldenFinalFullHash = 0x83014207BC0538A4UL;
    // the waypoint store joins the hashed layout (version 10): the hashes only. items keep their own spell, effect
    // and look, craft jobs their variant (layout 11): the hashes only. queued orders gain a kind and a target,
    // explorers an area (hashed layout 12): the hashes only. rules from gathered
    // crusaders in the kingdom state, loads raised by the gathering technologies, ship fire rates: the ruleset and
    // the hashes. a unit meeting a blocked corner almost head-on slides past it at its full step; mutual allies shove
    // and queue like friends: movement changes. the full hash takes the map's layers and the visibility bitsets as
    // the xxHash3 of 64 KiB chunks, hashed on the workers: the full hashes only (the tick hashes and the match are
    // the same). the hashed layout 20 (the steps' store): the hashes only. the decals' looks and the rubble that
    // stays: the hashes only. the flame balls' store: the hashes only.
    private const ulong GoldenHashStream = 0xEAC64E51460D7A48UL;

    private const int Ticks = 300;

    private static readonly SyntheticScenarioOptions Options = new()
    {
        MapSize = 128,
        EntityCount = 2000,
        Players = 4,
        Seed = 0x5EED_2026UL,
        OrdersPerPlayerPerTick = 12,
        ChurnPerPlayerPerTick = 2,
    };

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Sim_scenario_produces_the_golden_hashes(int workers)
    {
        (ulong stream, ulong final) = Run(workers);
        output.WriteLine($"workers={workers} runtime={Environment.Version} arch={System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture} stream={stream:X16} final={final:X16}");
        Assert.Equal(GoldenHashStream, stream);
        Assert.Equal(GoldenFinalFullHash, final);
    }

    private static (ulong Stream, ulong Final) Run(int workers)
    {
        using var scenario = new SyntheticScenario(Options, workers);
        var stream = new StateHasher();
        for (int t = 0; t < Ticks; t++)
        {
            TickResult result = scenario.RunTick();
            stream.Add(result.StateHash).Add(result.FullHash ?? 0UL);
        }

        return (stream.GetCurrentHash(), scenario.Simulation.ComputeFullHash());
    }
}
