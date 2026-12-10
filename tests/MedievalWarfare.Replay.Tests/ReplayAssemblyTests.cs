using System.Reflection;
using MedievalWarfare.Core;
using Xunit;

namespace MedievalWarfare.Replay.Tests;

public class ReplayAssemblyTests
{
    [Fact]
    public void Assembly_markers_match_its_role()
    {
        Assembly assembly = typeof(ReplayAssembly).Assembly;
        Assert.Equal(ReplayAssembly.Name, assembly.GetName().Name);
        Assert.NotNull(assembly.GetCustomAttribute<MedievalWarfareDeterministicAttribute>());
        Assert.Null(assembly.GetCustomAttribute<MedievalWarfareNoIOAttribute>());
    }
}
