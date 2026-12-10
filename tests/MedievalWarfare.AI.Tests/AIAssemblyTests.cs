using System.Reflection;
using MedievalWarfare.Core;
using Xunit;

namespace MedievalWarfare.AI.Tests;

public class AIAssemblyTests
{
    [Fact]
    public void Assembly_markers_match_its_role()
    {
        Assembly assembly = typeof(AIAssembly).Assembly;
        Assert.Equal(AIAssembly.Name, assembly.GetName().Name);
        Assert.NotNull(assembly.GetCustomAttribute<MedievalWarfareDeterministicAttribute>());
        Assert.NotNull(assembly.GetCustomAttribute<MedievalWarfareNoIOAttribute>());
    }
}
