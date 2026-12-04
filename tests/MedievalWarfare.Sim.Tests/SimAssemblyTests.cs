using System.Reflection;
using MedievalWarfare.Core;
using Xunit;

namespace MedievalWarfare.Sim.Tests;

public class SimAssemblyTests
{
    [Fact]
    public void Assembly_markers_match_its_role()
    {
        Assembly assembly = typeof(SimAssembly).Assembly;
        Assert.Equal(SimAssembly.Name, assembly.GetName().Name);
        Assert.NotNull(assembly.GetCustomAttribute<MedievalWarfareDeterministicAttribute>());
        Assert.NotNull(assembly.GetCustomAttribute<MedievalWarfareNoIOAttribute>());
    }
}
