using System;
using System.Linq;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.Rules;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Game.Session;
using MedievalWarfare.Sim;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Kingdoms;
using MedievalWarfare.Sim.Snapshots;
using MedievalWarfare.Sim.Systems;
using Xunit;

namespace MedievalWarfare.Game.Tests;

/// <summary>
/// The presentation reads the sim's world systems: fog and last-seen structures in frames and in
/// the render snapshot, the day clock, scores, and the <c>hm*</c> chat codes.
/// </summary>
public sealed class WorldFrameTests
{
    private static readonly Lazy<Ruleset> Rules = new(() => SyntheticContent.CompileRuleset());

    [Fact]
    public void Frames_show_the_sims_fog_only_visible_units_and_remembered_structures()
    {
        using var session = new GameSession(SessionTests.Setup() with { CheatsAllowed = true, ComputerAi = false }, Rules.Value);
        session.Step(2);
        GameFrame frame = session.AcquireFrame(out _)!;
        World world = session.Simulation.World;
        var expected = new byte[world.Map.Width * world.Map.Height];
        world.Visibility.WriteStates(0, expected);
        Assert.Equal(expected, frame.Visibility);
        Assert.DoesNotContain(frame.Entities.ToArray(), e => e.Owner == 1 && Rules.Value.EntityTypes[e.TypeId].IsMobile);
        Assert.All(frame.Entities.ToArray(), e => Assert.True(e.Owner == 0 || e.Remembered || world.Visibility.CanSee(world, 0, e.Id)));
        Assert.Equal(world.DayMinute, frame.DayMinute);
        Assert.Equal(VictorySystem.Score(world.Kingdoms[0]), frame.Players[0].Score);

        // The reveal cheat: the whole map is explored and the enemy castle is remembered.
        Cheat(session, CheatCode.Reveal);
        session.Step(1);
        frame = session.AcquireFrame(out _)!;
        Assert.Contains(frame.Entities.ToArray(), e => e.Owner == 1 && e.Remembered && Rules.Value.EntityTypes[e.TypeId].Traits.ClassKey == "castle");
        Assert.All(frame.Entities.ToArray().Where(e => e.Remembered), e => Assert.Equal(-1, e.SeemsOwner)); // its own kingdom's flags
        Assert.DoesNotContain(frame.Visibility, v => v == (byte)TileVisibility.Unexplored);
    }

    [Fact]
    public void The_render_snapshot_carries_the_viewers_fog_and_the_clock()
    {
        Ruleset rules = Rules.Value;
        MatchSetup setup = SessionTests.Setup();
        MapData map = setup.Map.Create(rules, setup);
        using var sim = new Simulation(rules, map, new SimulationConfig { PlayerCount = 2, MatchSeed = 3 });
        sim.RenderOutput = new RenderSnapshotExchange { Viewer = 1 };
        sim.Tick(new CommandList());
        RenderSnapshot snapshot = sim.RenderOutput.AcquireLatest()!;
        Assert.Equal(1, snapshot.Viewer);
        Assert.Equal(map.Width * map.Height, snapshot.Visibility.Length);
        Assert.Contains(snapshot.Visibility.ToArray(), v => v == (byte)TileVisibility.Visible);
        Assert.All(snapshot.Entities.ToArray(), e => Assert.True(sim.World.Visibility.CanSee(sim.World, 1, e.Id)));
        Assert.Equal(sim.World.DayMinute, snapshot.DayMinute);

        sim.RenderOutput.Viewer = -1;
        sim.Tick(new CommandList());
        snapshot = sim.RenderOutput.AcquireLatest()!;
        Assert.Equal(-1, snapshot.Viewer);
        Assert.True(snapshot.Visibility.IsEmpty);
        Assert.Equal(sim.World.Identities.Count, snapshot.Entities.Length);
    }



    [Fact]
    public void Cheats_in_a_match_without_the_flag_are_refused_by_the_sim()
    {
        using var session = new GameSession(SessionTests.Setup() with { ComputerAi = false }, Rules.Value);
        int gold = Rules.Value.ResourceId("gold");
        int before = session.Simulation.World.Players[0].Resources[gold];
        Cheat(session, CheatCode.LargeResources);
        session.Step(1);
        Assert.Equal(before, session.Simulation.World.Players[0].Resources[gold]);

        using var sandbox = new GameSession(SessionTests.Setup() with { CheatsAllowed = true, ComputerAi = false }, Rules.Value);
        Cheat(sandbox, CheatCode.LargeResources);
        sandbox.Step(1);
        Assert.Equal(before + Rules.Value.World.CheatLargeResources, sandbox.Simulation.World.Players[0].Resources[gold]);
    }

    private static void Cheat(GameSession session, CheatCode code)
    {
        var batch = new CommandList();
        batch.Add(CommandKind.Cheat, [], arg0: (int)code);
        session.Submit(batch);
    }
}
