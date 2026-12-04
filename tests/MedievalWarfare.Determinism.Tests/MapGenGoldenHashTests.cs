using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.MapGen;
using MedievalWarfare.Content.Rules;
using MedievalWarfare.Sim;
using Xunit;
using Xunit.Abstractions;

namespace MedievalWarfare.Determinism.Tests;

/// <summary>
/// Cross-platform determinism of the random map generator: every type × terrain set × size gives a
/// byte-identical <see cref="MapData"/> (pinned by <see cref="MapData.ContentHash"/>) on Windows x64, Linux x64 and macOS
/// arm64, on .NET 8 and .NET 10, in Debug and Release.
/// </summary>
public class MapGenGoldenHashTests(ITestOutputHelper output)
{
    // Changing the generator, its parameters, the catalog, the terrain profiles or MapData's hash changes these
    // values on purpose: update them in the same commit and say why. Order: type (Random…Dry) × set (grass, summer,
    // desert, winter) × size (tiny…real-world). History: (part C) first; (-C review) starting resources only
    // where their own castle is the nearest one, validator: castles block walking; the engine's forests from the
    // plasma field and [randomtreeset]; the engine's three item classes, their counts and properties; no cows, as
    // the engine's random maps.
    private static readonly ulong[] Golden =
    [
        // Random Grass
        0x4E8E8BDCB453A890UL, 0xC97A0067C747894DUL, 0x0A9CAEE02107B521UL, 0xA0CAE7B3BC963B89UL, 0x2052ED3559C35020UL, 0xE5E601CE4B9090D7UL, 0x865BB4C00C32A6E1UL,
        // Random Summer
        0x374E9E7F1727F3EFUL, 0xFEC260DA4C443EB2UL, 0xA929DCC984F203CAUL, 0x435B4E030D68B25EUL, 0xE6BFB1D9FF8A11F0UL, 0x728793EE903976A8UL, 0x7FD1E6730352EBB6UL,
        // Random Desert
        0xE67BE1746D50F6AAUL, 0x021CE2682E4401B1UL, 0xFDBC5840BDAF07A7UL, 0xE2ABD1932297539FUL, 0x36AE84A21A631F85UL, 0xE64989EC0ACE539DUL, 0x0DCCD93C4A2C72F5UL,
        // Random Winter
        0x21EADBA474F6B3DCUL, 0x7DD7F981EE1FCD9BUL, 0xD7CD29D3F7ED6A01UL, 0x16ED149AAC915109UL, 0x65A82F66183E63C9UL, 0xE9CD54BAD2494490UL, 0xEDCAD1C4C3444FC5UL,
        // Archipelagos Grass
        0xEEA9B1A36290F9DEUL, 0xD675B8A00F2FB9F7UL, 0xE57F1D216BC70283UL, 0xA1E3AB44939619BDUL, 0xE2A7A2EEBAF9A05AUL, 0x3D7F373B3C50C6C6UL, 0x8C07C3B41A1919AAUL,
        // Archipelagos Summer
        0x9E032105D1694BC3UL, 0xE9284E6A3D659769UL, 0xBF9A6B341A00300CUL, 0x6718CAD6C575E7B5UL, 0xADCA293D642C73D6UL, 0xDA53936E6F76F168UL, 0x589930B9A5C79D51UL,
        // Archipelagos Desert
        0x7D006191BF52DF91UL, 0x7EAB64E856C6028BUL, 0x9893229625D9396AUL, 0x02E7C994FFF54AC5UL, 0xB03E156A0805B17DUL, 0x7415849F2AE5221FUL, 0x921C2C6A2FA5E0B5UL,
        // Archipelagos Winter
        0xBD3056ED174C714EUL, 0x219C219F10D262F4UL, 0x1112F6663409E696UL, 0x3864E4918DB09909UL, 0x981BF1039CD764C6UL, 0x63DDD3A5783E1085UL, 0x140B4E332D1EDAA0UL,
        // Island Grass
        0xD467E4ABD18656B3UL, 0xD150893C15BFC126UL, 0x695577212F3C1440UL, 0x8DD7D4EB2F661956UL, 0xF36BA0994D6DA46CUL, 0x73E6AB4D860242B7UL, 0x0D0707D44A1C6CCEUL,
        // Island Summer
        0xC56E7388F1062F36UL, 0x45EC3032F7F66EF5UL, 0x7EE5D615B7378F74UL, 0x28B79D46DE24494BUL, 0x50C6262A88551F93UL, 0x72B61FA043257EFBUL, 0x1AAC1608D9B9446EUL,
        // Island Desert
        0xC7DE2160C380FE7BUL, 0xEA0A7BE50EB705F1UL, 0x3E119D80D3A24ECFUL, 0x09FFD22EFD25FC83UL, 0x93F7CFE4F2654DC1UL, 0x6AC00DC131BE6F56UL, 0xE1D0B93D69DBF877UL,
        // Island Winter
        0x4564903D4677C6D2UL, 0xAF95EAA66EA37078UL, 0xDB491C3B821FB6B9UL, 0xD1DCF248370807C0UL, 0x8F58B19327F229ADUL, 0x9ACCF637DEE5FB01UL, 0xD5EFDD7D0E920217UL,
        // Continental Grass
        0x239CD4FF077091AFUL, 0x9CDF87B1704612C2UL, 0xFAEDEBA119368B6DUL, 0x81E521E5FAF8E368UL, 0x369B7D0319E34DEDUL, 0x53940E89CECD9504UL, 0xDD28890BACAAA0AFUL,
        // Continental Summer
        0x40AA253B1D0C7065UL, 0xDD86C0776851E1D4UL, 0x055B087AD8E645A7UL, 0x71F4E9904F06DDE2UL, 0xA59E50A0D424EE72UL, 0xB0CBFC4FE6968612UL, 0x657DF86DE70E0F1AUL,
        // Continental Desert
        0xA32B19A8038E4D01UL, 0x6B3AB932F516FEA1UL, 0x306D4078FA7CFA29UL, 0x047474F3848FB135UL, 0xC2ACC49660624B8AUL, 0x8C3AC724785B6670UL, 0x4F9CD49D04831051UL,
        // Continental Winter
        0x90B0276CDF252C47UL, 0x0891D52642AD3781UL, 0x91EE7F3BF164161FUL, 0x7F87080D55848C6FUL, 0xBE63EB0B8A28D387UL, 0x41C195E32A702BE0UL, 0x2B82D47D9D3E2621UL,
        // Lakes Grass
        0x5312BD47C515D51DUL, 0xD2C903E9AB29188CUL, 0x42FCC309F895000DUL, 0x065CF3F0CFA1EE68UL, 0xB4718AF36E5CD40FUL, 0x4B0803E0BAEF7A3FUL, 0xAF89962FAA21CDBEUL,
        // Lakes Summer
        0x8802A89F206C3DBBUL, 0xB247A5DDDB17442BUL, 0xA18EEDB83AE60854UL, 0xB2072EAB9FB6808AUL, 0xEE835EF16A3A9774UL, 0xAEEFDB6B124ED75DUL, 0x3F21F761427A9D0FUL,
        // Lakes Desert
        0x7169765B1ACE339DUL, 0x809996196395415AUL, 0x88E64A81E0EF1036UL, 0x318D1E0E576B9D3CUL, 0xF4909FB71C4C8EC9UL, 0xCB93EE49F866960FUL, 0xD7DE9D2A8C98CFECUL,
        // Lakes Winter
        0xDBDC521958CE2CADUL, 0x10C23E7BE7822AEAUL, 0x2B8D3470744E51A8UL, 0xB4699767C94840BBUL, 0x78C62206CCA4E97EUL, 0x51E927615A360C92UL, 0xECAE2C6EB304A304UL,
        // Dry Grass
        0x38D81094C10C95A6UL, 0x72C50D906A08755AUL, 0x135241192978438CUL, 0x6993AA046A35BB87UL, 0x652DE0E782770EF9UL, 0xE69E543878656455UL, 0xB450925C1DEB4A96UL,
        // Dry Summer
        0xF7EE5DE6635CE254UL, 0xD57588DB7589350DUL, 0xDBA4361F498DDCDCUL, 0x1EF41F781997AA83UL, 0xBA448119BF34B05BUL, 0x9ACD0AC0720B7531UL, 0x3348579ACB16BA42UL,
        // Dry Desert
        0xE2DD73542C2D754BUL, 0xD2BA55986D9168CBUL, 0xE3AFEDC5C580C674UL, 0xB2C77A11EFAB9C39UL, 0xD1333719DB415013UL, 0x22C3004E2EBF1AC1UL, 0x60B117E3536B5D22UL,
        // Dry Winter
        0x82DA6BB6D764185CUL, 0x1BE698F977C6F031UL, 0x9823FA74153468D1UL, 0x635ED414A8B219DAUL, 0xD47D698DB55A8C62UL, 0x992B558C38FBDC63UL, 0xDC4B9459D6E26005UL,
    ];

    public static TheoryData<RandomMapType, MapTerrainSet> Cases()
    {
        var data = new TheoryData<RandomMapType, MapTerrainSet>();
        foreach (RandomMapType type in Enum.GetValues<RandomMapType>())
        {
            foreach (MapTerrainSet set in Enum.GetValues<MapTerrainSet>())
            {
                data.Add(type, set);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Every_size_produces_the_golden_hash(RandomMapType type, MapTerrainSet set)
    {
        var actual = new StringBuilder();
        var failures = new List<string>();
        foreach (RandomMapSize size in Enum.GetValues<RandomMapSize>())
        {
            int index = (((int)type * 4) + (int)set) * 7 + (int)size;
            GeneratedMap map = MapGenerator.Generate(OptionsFor(type, set, size, index));
            Assert.Empty(MapGenValidator.Validate(map));
            ulong hash = map.Map.ContentHash;
            actual.Append(CultureInfo.InvariantCulture, $"0x{hash:X16}UL, ");
            if (index >= Golden.Length || Golden[index] != hash)
            {
                failures.Add(string.Create(CultureInfo.InvariantCulture, $"{size}: 0x{hash:X16}"));
            }
        }

        output.WriteLine($"{type} {set} runtime={Environment.Version}: {actual}");
        Assert.True(failures.Count == 0, $"{type} {set} differs from the golden hashes: {string.Join(", ", failures)}");
    }

    [Fact]
    public void A_generated_map_bound_to_a_ruleset_loads_and_runs_in_the_simulation()
    {
        Ruleset ruleset = SyntheticContent.CompileRuleset();
        var options = new MapGenOptions { Type = RandomMapType.Lakes, Size = RandomMapSize.Medium, Players = 4, Seed = 0x5EED, Features = MapFeatures.All }.BindTo(ruleset);
        GeneratedMap map = MapGenerator.Generate(options);
        Assert.Empty(MapGenValidator.Validate(map));
        map.Map.Validate(ruleset);
        using var sim = new Simulation(ruleset, map.Map, new SimulationConfig { PlayerCount = options.Players, MatchSeed = 0x5EED });
        var none = new MedievalWarfare.Sim.Commands.CommandList();
        for (int t = 0; t < 40; t++)
        {
            sim.Tick(none);
        }

        Assert.Equal(map.Map.Objects.Length, sim.World.Entities.AliveCount);
    }

    private static MapGenOptions OptionsFor(RandomMapType type, MapTerrainSet set, RandomMapSize size, int index) => new()
    {
        Type = type,
        TerrainSet = set,
        Size = size,
        Players = size == RandomMapSize.RealWorld ? 8 : Math.Min(4, MapGenerator.MaxPlayersFor(size)),
        Seed = 0x7A2_0000UL + (ulong)index,
        Resources = (MapResourceLevel)(index % 3),
        Features = MapFeatures.All,
    };
}
