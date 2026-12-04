using System.Reflection;
using Xunit;

namespace MedievalWarfare.Core.Tests;

public class DeterminismMarkerTests
{
    [Fact]
    public void Core_is_marked_deterministic_but_may_do_io()
    {
        Assembly core = typeof(MedievalWarfareDeterministicAttribute).Assembly;
        Assert.NotNull(core.GetCustomAttribute<MedievalWarfareDeterministicAttribute>());
        Assert.Null(core.GetCustomAttribute<MedievalWarfareNoIOAttribute>());
    }
}
