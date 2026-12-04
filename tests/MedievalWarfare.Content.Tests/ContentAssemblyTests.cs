using System.Reflection;
using MedievalWarfare.Core;
using Xunit;

namespace MedievalWarfare.Content.Tests;

public class ContentAssemblyTests
{
    [Fact]
    public void Assembly_markers_match_its_role()
    {
        // The ruleset compiler runs on every peer: deterministic, but it reads packages, so I/O is allowed.
        Assembly assembly = typeof(ContentAssembly).Assembly;
        Assert.Equal(ContentAssembly.Name, assembly.GetName().Name);
        Assert.NotNull(assembly.GetCustomAttribute<MedievalWarfareDeterministicAttribute>());
        Assert.Null(assembly.GetCustomAttribute<MedievalWarfareNoIOAttribute>());
    }
}
