using System.Collections.Generic;
using System.Linq;
using MedievalWarfare.Content.Compiled.Scenario;
using MedievalWarfare.Game.Campaigns;
using MedievalWarfare.Game.Scenario;
using Xunit;

namespace MedievalWarfare.Game.Tests;

public class MapResourcesTests
{
    [Fact]
    public void A_maps_resources_are_found_by_the_path_its_scenario_names_case_aside_and_the_campaigns_after()
    {
        //: a converted map names "user/sartor.png"; an authored one may name "sartor.png"; a campaign shares its music.
        var shared = new MapAssets(new Dictionary<string, byte[]> { ["user/1.mid"] = [9] });
        var map = new MapAssets(new Dictionary<string, byte[]> { ["user/Sartor.png"] = [1], ["user/bad1.png"] = [2] }, shared);
        Assert.Equal([1], map.Find("user/sartor.PNG"));
        Assert.Equal([1], map.Find("Sartor.png"));
        Assert.Equal([2], map.Find(@"user\bad1.png"));
        Assert.Equal([9], map.Find("user/1.mid"));
        Assert.Null(map.Find("user/none.wav"));
        Assert.Null(map.Find(null));
        Assert.Equal(0, MapAssets.None.Count);
    }

}
