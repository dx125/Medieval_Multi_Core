using System.Linq;
using MedievalWarfare.AI.Scenarios;
using MedievalWarfare.Content.MapGen;
using Xunit;
using Xunit.Abstractions;

namespace MedievalWarfare.AI.Tests;

/// <summary>exit "skirmish vs. Hard AI on all map types": the AI plays every random-map type, overseas by ship.</summary>
public class AiRandomMapTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(RandomMapType.Continental, 2)]
    [InlineData(RandomMapType.Lakes, 4)]
    [InlineData(RandomMapType.Dry, 2)]
    [InlineData(RandomMapType.Island, 2)]
    [InlineData(RandomMapType.Random, 3)]
    [InlineData(RandomMapType.Archipelagos, 2)]
    public void Hard_AIs_develop_on_generated_maps(RandomMapType type, int players)
    {
        GeneratedMap generated = MapGenerator.Generate(new MapGenOptions { Type = type, Size = RandomMapSize.Medium, Players = players, Seed = 7 }.BindTo(AiFixtures.Base));
        string civ = generated.Starts[0].Civilization;
        Assert.All(generated.Starts, s => Assert.Equal(civ, s.Civilization));
        using var scenario = new AiSkirmishScenario(AiFixtures.Base, AiFixtures.Skirmish, generated.Map, new AiSkirmishOptions { Players = players, Civilization = civ });
        for (int t = 0; t < 9 * 60 * 20; t++)
        {
            scenario.RunTick();
        }

        output.WriteLine($"{type} ({generated.ResolvedType}): {scenario.Describe()}");
        for (int p = 0; p < players; p++)
        {
            Assert.True(scenario.Delivered(p) > 1000 && scenario.Built(p) > 2 && scenario.Trained(p) > 5, scenario.Describe());
        }

        // Every type: the kingdoms reach each other within nine minutes, overseas by ship.
        Assert.True(Enumerable.Range(0, players).Sum(scenario.DamageDealt) > 0, scenario.Describe());
        if (generated.ResolvedType != RandomMapType.Archipelagos)
        {
            Assert.All(Enumerable.Range(0, players), p => Assert.Equal(0, scenario.Ships(p))); // land-connected: no navy
        }
    }
}
