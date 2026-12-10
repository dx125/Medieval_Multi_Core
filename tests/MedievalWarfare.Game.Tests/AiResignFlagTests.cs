using System.IO;
using System.Linq;
using MedievalWarfare.Game.Session;
using Xunit;

namespace MedievalWarfare.Game.Tests;

/// <summary>The AI resign flag of the random map and multiplayer screens.</summary>
public class AiResignFlagTests
{
    [Fact]
    public void The_flag_is_a_match_setting_that_keeps_older_bytes_while_it_is_up()
    {
        var flag = new MatchSettings { Seed = 5 };
        Assert.True(flag.AiResign);
        Assert.Equal(1, flag.ToBytes()[0]); // as before the flag: older descriptions and replay headers keep their bytes

        MatchSettings sword = flag with { AiResign = false };
        byte[] bytes = sword.ToBytes();
        Assert.Equal(MatchSettings.Version, bytes[0]);
        Assert.Equal(sword, MatchSettings.Parse(bytes));

        MatchSettings custom = sword with { Map = MapSourceKind.CustomMap, CustomMapId = "m.mwmap", CustomMapHash = 9, UseMapSettings = false };
        Assert.Equal(custom, MatchSettings.Parse(custom.ToBytes()));
        MatchSettings customFlag = custom with { AiResign = true };
        Assert.Equal(2, customFlag.ToBytes()[0]);
        Assert.Equal(customFlag, MatchSettings.Parse(customFlag.ToBytes()));
    }

    [Fact]
    public void A_version_or_extras_this_build_does_not_know_is_refused_plainly()
    {
        byte[] bytes = new MatchSettings { AiResign = false }.ToBytes();
        byte[] newer = [.. bytes];
        newer[0] = MatchSettings.Version + 1;
        Assert.Contains("newer MedievalWarfare", Assert.Throws<InvalidDataException>(() => MatchSettings.Parse(newer)).Message, System.StringComparison.Ordinal);

        byte[] extras = [.. bytes];
        extras[^1] = 0x80;
        Assert.Throws<InvalidDataException>(() => MatchSettings.Parse(extras));

        byte[] claimsCustom = [.. bytes];
        claimsCustom[^1] = 3; // a custom map the map source does not name
        Assert.Throws<InvalidDataException>(() => MatchSettings.Parse(claimsCustom));
    }

    [Fact]
    public void The_flag_reaches_the_match_from_a_description()
    {
        var players = new[] { new MatchPlayer(0, "A", "west", ControllerKind.Human, Difficulty.Normal, 0), new MatchPlayer(1, "", "south", ControllerKind.Computer, Difficulty.Normal, 0) };
        var d = new MatchDescriptor(new MatchSettings { AiResign = false }, [.. players]);
        MatchSetup setup = d.ToSetup(SkirmishAi.Default, multiplayer: false, localSlot: null);
        Assert.False(setup.AiResign);
        Assert.False(MatchDescriptor.Parse(d.ToBytes()).Settings.AiResign);
        Assert.False(MatchDescriptor.Of(setup with { Descriptor = null })!.Settings.AiResign);
    }

}
