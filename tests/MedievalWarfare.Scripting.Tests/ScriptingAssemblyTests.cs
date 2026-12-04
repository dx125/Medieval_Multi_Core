using System.Reflection;
using MedievalWarfare.Core;
using Xunit;

using MedievalWarfare.Tests.Scenario;

namespace MedievalWarfare.Scripting.Tests;

public class ScriptingAssemblyTests
{
    [Fact]
    public void Assembly_markers_match_its_role()
    {
        Assembly assembly = typeof(ScriptingAssembly).Assembly;
        Assert.Equal(ScriptingAssembly.Name, assembly.GetName().Name);
        Assert.NotNull(assembly.GetCustomAttribute<MedievalWarfareDeterministicAttribute>());
        Assert.NotNull(assembly.GetCustomAttribute<MedievalWarfareNoIOAttribute>());
    }
}
