using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MedievalWarfare.Content.MapGen;
using MedievalWarfare.Content.Rules;
using MedievalWarfare.Content.Vfs;
using MedievalWarfare.Game.Multiplayer;
using MedievalWarfare.Game.Session;
using MedievalWarfare.Sim;
using Xunit;

namespace MedievalWarfare.Game.Tests;

/// <summary>
/// The multiplayer setup and settings: each player's colour and strategy, who may
/// change what, the host's settings, and that the choices reach the match on every peer.
/// </summary>
[Collection("multiplayer")]
public sealed class MultiplayerSetupTests
{

    private static readonly AiPlanOption[] Scripts = [new("Random", string.Empty), new("War", "war.ais")];

    private static LobbyView Lobby(bool localIsHost, bool guestReady = false, byte guestColour = SlotChoice.AnyColour, MatchSettings? settings = null) => new(
        "ABCDEF",
        "test",
        settings ?? new MatchSettings(),
        [
            new LobbySlotView(0, SlotKind.Human, "host", false, true, 10, SlotChoice.Default, IsHost: true, IsLocal: localIsHost),
            new LobbySlotView(1, SlotKind.Human, "guest", guestReady, true, 10, SlotChoice.Default with { Colour = guestColour }, IsHost: false, IsLocal: !localIsHost),
            new LobbySlotView(2, SlotKind.Computer, string.Empty, false, true, 0, SlotChoice.Default with { AiPlan = "war.ais" }, IsHost: false, IsLocal: false),
            new LobbySlotView(3, SlotKind.Open, string.Empty, false, false, 0, SlotChoice.Default, IsHost: false, IsLocal: false),
        ],
        localIsHost);


    [Fact]
    public void Colour_wishes_are_granted_in_slot_order_and_the_rest_take_the_free_colours()
    {
        Assert.Equal([0, 1, 2], LobbyDescription.Colours([255, 255, 255]));
        Assert.Equal([3, 0, 1], LobbyDescription.Colours([3, 255, 255]));
        Assert.Equal([4, 0, 1], LobbyDescription.Colours([4, 4, 255])); // the second wish for 4 is not granted
    }


    [Fact]
    public void Colours_and_strategies_survive_the_lobby_blob_and_the_match_description()
    {
        var choice = new SlotChoice("south", 2, Difficulty.Hard, "war.ais", 6);
        Assert.Equal(choice, SlotChoice.Parse(choice.ToBytes()));
        Assert.Equal(SlotChoice.Default.ToBytes(), new SlotChoice("west", 0, Difficulty.Normal).ToBytes()); // no wish: the old bytes

        var plain = new MatchDescriptor(new MatchSettings(), [new MatchPlayer(0, "a", "west", ControllerKind.Human, Difficulty.Normal, 0)]);
        var chosen = plain with { Players = [plain.Players[0] with { AiPlan = "war.ais", Colour = 3 }] };
        Assert.Equal(plain.ToBytes().Length + 1 + 1 + 1 + "war.ais".Length, chosen.ToBytes().Length);
        Assert.Equal(chosen.Players[0], MatchDescriptor.Parse(chosen.ToBytes()).Players[0]);
        Assert.Equal(plain.Players[0], MatchDescriptor.Parse(plain.ToBytes()).Players[0]);
        PlayerSetup p = chosen.ToSetup(SkirmishAi.Default, multiplayer: false, localSlot: null).Players[0];
        Assert.Equal((3, "war.ais"), (p.ColourIndex, p.AiPlan));
    }

}
