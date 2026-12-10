using System.Reflection;
using MedievalWarfare.Core;
using Xunit;

namespace MedievalWarfare.Net.Tests;

public class NetAssemblyTests
{
    [Fact]
    public void Assembly_markers_match_its_role()
    {
        Assembly assembly = typeof(NetAssembly).Assembly;
        Assert.Equal(NetAssembly.Name, assembly.GetName().Name);
        Assert.Null(assembly.GetCustomAttribute<MedievalWarfareDeterministicAttribute>());
        Assert.Null(assembly.GetCustomAttribute<MedievalWarfareNoIOAttribute>());
    }
}
