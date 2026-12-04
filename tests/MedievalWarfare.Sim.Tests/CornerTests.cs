using System.Linq;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Sim.Components;
using Xunit;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

public class CornerTests
{
    [Fact]
    public void A_unit_steps_between_two_obstacles_that_touch_at_a_corner()
    {
        //: a line of
        // cliffs touching corner to corner is no wall for a unit that steps cell by cell.
        string[] rows =
        [
            ".......#",
            "......#.",
            ".....#..",
            "....#...",
            "...#....",
            "..#.....",
            ".#......",
            "#.......",
        ];
        using var d = new SimDriver(AsciiMap(rows, Unit("west.peon", 0, 1, 1)), ruleset: Base);
        EntityId peon = OfType(d.World, "west.peon").Single();
        d.MoveToTile(0, [peon], 6, 6);
        d.RunUntil(() => d.PositionOf(peon) is var p && p.X / SimDriver.Tile == 6 && p.Y / SimDriver.Tile == 6, 600);
        Position at = d.PositionOf(peon);
        Assert.Equal((6, 6), (at.X / SimDriver.Tile, at.Y / SimDriver.Tile));
    }
}
