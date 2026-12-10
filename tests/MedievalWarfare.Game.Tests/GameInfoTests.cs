using Xunit;

namespace MedievalWarfare.Game.Tests;

public class GameInfoTests
{
    [Fact]
    public void Version_is_available()
    {
        Assert.Equal("MedievalWarfare", GameInfo.Codename);
        Assert.False(string.IsNullOrWhiteSpace(GameInfo.Version));
    }
}
