using System.Collections.Generic;
using System.Linq;
using ScenarioData = MedievalWarfare.Content.Compiled.Scenario.ScenarioData;
using MedievalWarfare.Game.Campaigns;
using MedievalWarfare.Game.Multiplayer;
using MedievalWarfare.Game.Session;
using MedievalWarfare.Replay;
using MedievalWarfare.Sim;
using MedievalWarfare.Tests.Scenario;
using Xunit;

namespace MedievalWarfare.Game.Tests;

/// <summary>
/// Custom maps in multiplayer: the map chosen in the lobby is found on every peer by its hash,
/// lobby slot k plays kingdom k, MAP SETTINGS keeps the map's own settings, and the time and score limits.
/// </summary>
[Collection("multiplayer")]
public sealed class MultiplayerCustomMapTests
{
    private static readonly AiPlanOption[] Scripts = [new("Random", string.Empty)];

    /// <summary>Three kingdoms with castles and peasants; the map says population limit 120, fog on.</summary>
    internal static CustomMapEntry Map(string id = "three", int kingdoms = 3)
    {
        var b = new ScenarioBuilder { Width = 64, Height = 48 };
        for (int k = 0; k < kingdoms; k++)
        {
            b.Structure("west.castle", k, 6 + (k % 3 * 20), 6 + (k / 3 * 20) + (k % 3 * 6));
            b.Unit("west.peon", k, 10 + (k % 3 * 20), 10 + (k / 3 * 20) + (k % 3 * 6));
        }

        ScenarioData plain = b.Scenario();
        var scenario = new ScenarioData(
            plain.Properties with { Title = "Three kingdoms", PopulationLimit = 120 },
            plain.ObjectCount,
            plain.Objects,
            plain.Kingdoms,
            plain.Diplomacy,
            plain.Variables,
            plain.Events,
            plain.Actions,
            plain.Rules,
            plain.Conversations,
            plain.Sounds,
            plain.Music);
        return new CustomMapEntry(id, "Three kingdoms", "invented", new MissionContent(b.Map(), scenario));
    }

    private static LobbyView Lobby(MatchSettings settings, bool host = true, SlotKind third = SlotKind.Open) => new(
        "ABCDEF",
        "test",
        settings,
        [
            new LobbySlotView(0, SlotKind.Human, "host", false, true, 10, SlotChoice.Default, IsHost: true, IsLocal: host),
            new LobbySlotView(1, SlotKind.Human, "guest", true, true, 10, SlotChoice.Default, IsHost: false, IsLocal: !host),
            new LobbySlotView(2, third, string.Empty, false, false, 0, SlotChoice.Default, IsHost: false, IsLocal: false),
            new LobbySlotView(3, SlotKind.Open, string.Empty, false, false, 0, SlotChoice.Default, IsHost: false, IsLocal: false),
        ],
        host);




    [Fact]
    public void Custom_map_settings_keep_their_old_bytes_without_a_map_and_round_trip_with_one()
    {
        var random = new MatchSettings();
        Assert.Equal(1, random.ToBytes()[0]); // version 1 as before: lobbies, replays and saves without a custom map are unchanged
        var custom = random with { Map = MapSourceKind.CustomMap, CustomMapId = "three", CustomMapHash = 0x1234, UseMapSettings = false };
        Assert.Equal(custom, MatchSettings.Parse(custom.ToBytes()));
        Assert.Throws<System.IO.InvalidDataException>(() => new MatchDescriptor(custom, [new MatchPlayer(0, "a", "west", ControllerKind.Human, Difficulty.Normal, 0)]).ToSetup(SkirmishAi.Default, false, null));
    }


}
