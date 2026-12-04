using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using System.Xml.Linq;
using Xunit;

namespace MedievalWarfare.Architecture.Tests;

/// <summary>Enforces which projects and packages each project may reference, on the project files and the compiled assemblies.</summary>
public class DependencyRulesTests
{
    private static readonly string[] Libraries =
    [
        "MedievalWarfare.Core", "MedievalWarfare.Content", "MedievalWarfare.Sim", "MedievalWarfare.Scripting",
        "MedievalWarfare.AI", "MedievalWarfare.Net", "MedievalWarfare.Replay", "MedievalWarfare.Game",
    ];

    /// <summary>The MedievalWarfare projects each project may reference directly.</summary>
    public static readonly Dictionary<string, string[]> Allowed = new(StringComparer.Ordinal)
    {
        ["MedievalWarfare.Core"] = [],
        ["MedievalWarfare.Content"] = ["MedievalWarfare.Core"],
        ["MedievalWarfare.Sim"] = ["MedievalWarfare.Core", "MedievalWarfare.Content"],
        ["MedievalWarfare.Scripting"] = ["MedievalWarfare.Core", "MedievalWarfare.Sim"],
        ["MedievalWarfare.AI"] = ["MedievalWarfare.Core", "MedievalWarfare.Sim"],
        ["MedievalWarfare.Net"] = ["MedievalWarfare.Core"],
        ["MedievalWarfare.Replay"] = ["MedievalWarfare.Core", "MedievalWarfare.Sim"],
        ["MedievalWarfare.Game"] = ["MedievalWarfare.Core", "MedievalWarfare.Content", "MedievalWarfare.Sim", "MedievalWarfare.Scripting", "MedievalWarfare.AI", "MedievalWarfare.Net", "MedievalWarfare.Replay"],
        ["MedievalWarfare.Server"] = ["MedievalWarfare.Core", "MedievalWarfare.Net"],
        ["MedievalWarfare.Tools.Cli"] = Libraries,
        ["MedievalWarfare.Analyzers"] = [],
    };

    /// <summary>
    /// the AI consumes the compiled ruleset ("They consume only compiled Ruleset and MapData objects"), which
    /// it reaches through Sim (<c>World.Ruleset</c>). Its compiled IL may therefore reference MedievalWarfare.Content, but only the
    /// types of the compiled contract namespace, never the VFS, packages or the rules compiler. Project
    /// references still follow <see cref="Allowed"/>.
    /// </summary>
    public static readonly Dictionary<string, (string Assembly, string Namespace)[]> CompiledContract = new(StringComparer.Ordinal)
    {
        ["MedievalWarfare.AI"] = [("MedievalWarfare.Content", "MedievalWarfare.Content.Compiled")],

        // The sim consumes only the compiled ruleset and map, never the VFS, packages, rules compiler or editing model
        //.
        ["MedievalWarfare.Sim"] = [("MedievalWarfare.Content", "MedievalWarfare.Content.Compiled")],

        // The trigger engine consumes the scenario IR next to the compiled ruleset and map.
        ["MedievalWarfare.Scripting"] =
        [
            ("MedievalWarfare.Content", "MedievalWarfare.Content.Compiled"),
            ("MedievalWarfare.Content", "MedievalWarfare.Content.Compiled.Scenario"),
            ("MedievalWarfare.Content", "MedievalWarfare.Content.Compiled.Scenario.Expressions"),
        ],
    };

    /// <summary>
    /// /: the NuGet packages each source project may reference directly. Test projects are free.
    /// Core's "BCL only" admits the out-of-band BCL package System.IO.Hashing.
    /// </summary>
    public static readonly Dictionary<string, string[]> AllowedPackages = new(StringComparer.Ordinal)
    {
        ["MedievalWarfare.Core"] = ["System.IO.Hashing"],
        ["MedievalWarfare.Content"] = [],
        ["MedievalWarfare.Sim"] = [],
        ["MedievalWarfare.Scripting"] = [],
        ["MedievalWarfare.AI"] = [],
        ["MedievalWarfare.Net"] = ["LiteNetLib"],
        ["MedievalWarfare.Replay"] = [],
        ["MedievalWarfare.Game"] = [],
        ["MedievalWarfare.Server"] = [],
        ["MedievalWarfare.Tools.Cli"] = [],
        ["MedievalWarfare.Analyzers"] = ["Microsoft.CodeAnalysis.CSharp", "Microsoft.CodeAnalysis.Analyzers"],
    };

    /// <summary>Assembly names shipped by the allowed packages that compiled assemblies may reference.</summary>
    private static readonly Dictionary<string, string> PackageAssemblies = new(StringComparer.Ordinal)
    {
        ["System.IO.Hashing"] = "System.IO.Hashing",
        ["LiteNetLib"] = "LiteNetLib",
    };

    /// <summary>Compiled assembly name to project name, where they differ.</summary>
    private static readonly Dictionary<string, string> ProjectOfAssembly = new(StringComparer.Ordinal)
    {
        ["mw"] = "MedievalWarfare.Tools.Cli",
    };

    private static string[] ProjectNames { get; } = Directory.GetDirectories(Path.Combine(RepositoryPaths.Root, "src"))
        .Select(dir => Path.GetFileName(dir))
        .Order(StringComparer.Ordinal)
        .ToArray();

    public static TheoryData<string> SourceProjects() => new(ProjectNames);

    [Fact]
    public void Every_source_project_has_a_rule()
    {
        Assert.NotEmpty(ProjectNames);
        foreach (string project in ProjectNames)
        {
            Assert.True(Allowed.ContainsKey(project), $"src/{project} is not listed in DependencyRulesTests.Allowed.");
        }
    }

    [Theory]
    [MemberData(nameof(SourceProjects))]
    public void Project_references_follow_the_may_reference_rules(string project)
    {
        XDocument csproj = LoadProject(project);
        string[] references = csproj.Descendants("ProjectReference")
            .Select(e => Path.GetFileNameWithoutExtension(e.Attribute("Include")!.Value.Replace('\\', '/')))
            .ToArray();
        string[] forbidden = references.Except(Allowed[project], StringComparer.Ordinal).ToArray();
        Assert.True(forbidden.Length == 0, $"{project} references {string.Join(", ", forbidden)}, which is not allowed.");
    }

    [Fact]
    public void Every_source_project_has_a_package_rule()
    {
        foreach (string project in ProjectNames)
        {
            Assert.True(AllowedPackages.ContainsKey(project), $"src/{project} is not listed in DependencyRulesTests.AllowedPackages.");
        }
    }

    [Theory]
    [MemberData(nameof(SourceProjects))]
    public void Package_references_follow_the_allowed_package_map(string project)
    {
        string[] forbidden = ForbiddenPackages(project, LoadProject(project));
        Assert.True(forbidden.Length == 0, $"{project} references the package(s) {string.Join(", ", forbidden)}, which DependencyRulesTests.AllowedPackages does not allow.");
    }

    [Fact]
    public void Package_rule_rejects_an_unlisted_package()
    {
        XDocument csproj = XDocument.Parse("""
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="System.IO.Hashing" />
                <PackageReference Include="Newtonsoft.Json" Version="13.0.3" />
              </ItemGroup>
            </Project>
            """);
        Assert.Equal(["Newtonsoft.Json"], ForbiddenPackages("MedievalWarfare.Core", csproj));
        Assert.Equal(["Newtonsoft.Json", "System.IO.Hashing"], ForbiddenPackages("MedievalWarfare.Sim", csproj));
    }

    [Fact]
    public void Shared_build_files_add_no_packages_to_source_projects()
    {
        // Root-level Directory.Build.* files apply to every src project, bypassing the per-project map.
        foreach (string file in new[] { "Directory.Build.props", "Directory.Build.targets", "src/Directory.Build.props", "src/Directory.Build.targets" })
        {
            string path = Path.Combine(RepositoryPaths.Root, file);
            if (File.Exists(path))
            {
                Assert.DoesNotContain(XDocument.Load(path).Descendants(), e => e.Name.LocalName is "PackageReference" or "PackageDownload");
            }
        }
    }

    [Theory]
    [MemberData(nameof(SourceProjects))]
    public void Restored_direct_dependencies_follow_the_allowed_package_map(string project)
    {
        // project.assets.json reflects the evaluated project, including anything an SDK or imported file adds.
        string assets = Path.Combine(RepositoryPaths.Root, "src", project, "obj", "project.assets.json");
        Assert.True(File.Exists(assets), $"{assets} is missing; build the solution first.");

        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(assets));
        foreach (JsonProperty framework in json.RootElement.GetProperty("project").GetProperty("frameworks").EnumerateObject())
        {
            if (!framework.Value.TryGetProperty("dependencies", out JsonElement dependencies))
            {
                continue;
            }

            foreach (JsonProperty dependency in dependencies.EnumerateObject())
            {
                bool autoReferenced = dependency.Value.TryGetProperty("autoReferenced", out JsonElement auto) && auto.GetBoolean();
                Assert.True(
                    autoReferenced || AllowedPackages[project].Contains(dependency.Name, StringComparer.OrdinalIgnoreCase),
                    $"{project} ({framework.Name}) depends on the package {dependency.Name}, which DependencyRulesTests.AllowedPackages does not allow.");
            }
        }
    }

    [Theory]
    [MemberData(nameof(SourceProjects))]
    public void No_raw_assembly_references(string project)
        => Assert.Empty(LoadProject(project).Descendants("Reference"));

    [Fact]
    public void Simulation_layers_do_not_reach_the_server_or_the_tools_transitively()
    {
        // Sim, Scripting, AI, Replay and Game never see the relay server or the command-line tool.
        foreach (string project in new[] { "MedievalWarfare.Sim", "MedievalWarfare.Scripting", "MedievalWarfare.AI", "MedievalWarfare.Replay", "MedievalWarfare.Game" })
        {
            HashSet<string> closure = TransitiveReferences(project);
            Assert.DoesNotContain("MedievalWarfare.Server", closure);
            Assert.DoesNotContain("MedievalWarfare.Tools.Cli", closure);
        }
    }

    [Fact]
    public void Compiled_assemblies_reference_only_allowed_assemblies()
    {
        Assembly[] assemblies =
        [
            typeof(Core.MedievalWarfareDeterministicAttribute).Assembly,
            typeof(Content.ContentAssembly).Assembly,
            typeof(Sim.SimAssembly).Assembly,
            typeof(Scripting.ScriptingAssembly).Assembly,
            typeof(AI.AIAssembly).Assembly,
            typeof(Net.NetAssembly).Assembly,
            typeof(Replay.ReplayAssembly).Assembly,
            typeof(Game.GameInfo).Assembly,
            Assembly.Load(new AssemblyName("MedievalWarfare.Server")),
            Assembly.Load(new AssemblyName("mw")),
        ];

        Assert.Equal(
            Allowed.Keys.Except(["MedievalWarfare.Analyzers"]).Order(StringComparer.Ordinal),
            assemblies.Select(a => ProjectName(a.GetName().Name!)).Order(StringComparer.Ordinal));

        foreach (Assembly assembly in assemblies)
        {
            string name = ProjectName(assembly.GetName().Name!);
            string[] packageAssemblies = AllowedPackages[name].Where(PackageAssemblies.ContainsKey).Select(p => PackageAssemblies[p]).ToArray();
            foreach (AssemblyName reference in assembly.GetReferencedAssemblies())
            {
                string referenced = reference.Name!;
                if (referenced.StartsWith("MedievalWarfare.", StringComparison.Ordinal) || referenced == "mw")
                {
                    bool contract = CompiledContract.TryGetValue(name, out (string Assembly, string Namespace)[]? allowed)
                        && allowed.Any(c => c.Assembly == referenced);
                    Assert.True(Allowed[name].Contains(ProjectName(referenced)) || contract, $"{name} references {referenced}, which is not allowed.");
                }
                else
                {
                    bool framework = referenced is "mscorlib" or "netstandard"
                        || referenced.StartsWith("System.", StringComparison.Ordinal)
                        || referenced.StartsWith("Microsoft.", StringComparison.Ordinal);
                    Assert.True(
                        framework || packageAssemblies.Contains(referenced, StringComparer.Ordinal),
                        $"{name} references {referenced}, which is neither the framework nor an allowed package.");
                }
            }
        }
    }

    [Fact]
    public void Compiled_contract_references_stay_in_the_contract_namespace()
    {
        foreach ((string project, (string Assembly, string Namespace)[] contracts) in CompiledContract.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            Assembly assembly = Assembly.Load(new AssemblyName(project));
            using var stream = File.OpenRead(assembly.Location);
            using var pe = new PEReader(stream);
            MetadataReader metadata = pe.GetMetadataReader();
            int checkedTypes = 0;
            foreach (TypeReferenceHandle handle in metadata.TypeReferences)
            {
                (string scope, string ns, string type) = Resolve(metadata, metadata.GetTypeReference(handle));
                string[] allowed = contracts.Where(c => c.Assembly == scope).Select(c => c.Namespace).ToArray();
                if (allowed.Length > 0)
                {
                    checkedTypes++;
                    Assert.True(allowed.Contains(ns, StringComparer.Ordinal), $"{project} uses {ns}.{type} of {scope}; only {string.Join(", ", allowed)} is allowed.");
                }
            }

            Assert.True(checkedTypes > 0, $"{project} no longer uses the compiled contract; remove it from CompiledContract.");
        }

        static (string Scope, string Namespace, string Type) Resolve(MetadataReader metadata, TypeReference reference)
        {
            // Nested types resolve through their declaring type.
            while (reference.ResolutionScope.Kind == HandleKind.TypeReference)
            {
                reference = metadata.GetTypeReference((TypeReferenceHandle)reference.ResolutionScope);
            }

            string scope = reference.ResolutionScope.Kind == HandleKind.AssemblyReference
                ? metadata.GetString(metadata.GetAssemblyReference((AssemblyReferenceHandle)reference.ResolutionScope).Name)
                : string.Empty;
            return (scope, metadata.GetString(reference.Namespace), metadata.GetString(reference.Name));
        }
    }

    /// <summary>
    /// /: the AI is just another player. It changes the world only through commands
    /// (<c>CommandSystem.ExecuteInTick</c>), so its IL must not call the world's structural mutators.
    /// </summary>
    [Fact]
    public void The_ai_does_not_call_world_mutators()
    {
        var denied = new HashSet<string>(StringComparer.Ordinal)
        {
            "MedievalWarfare.Sim.World::Set", "MedievalWarfare.Sim.World::SetCold", "MedievalWarfare.Sim.World::Remove", "MedievalWarfare.Sim.World::Spawn",
            "MedievalWarfare.Sim.World::PlaceStructure", "MedievalWarfare.Sim.World::CompleteConstruction", "MedievalWarfare.Sim.World::Kill",
            "MedievalWarfare.Sim.World::Destroy", "MedievalWarfare.Sim.Map.MapState::AddBlocker", "MedievalWarfare.Sim.Map.MapState::RemoveBlocker",
            "MedievalWarfare.Sim.Map.MapState::AddOccupant", "MedievalWarfare.Sim.Map.MapState::RemoveOccupant",

            // Added by the code review of 2026-10 (item 16): the other public mutators of the world and the match.
            // World.SetCivilization is not here: it is match setup, refused once the first tick ran (the AI's skirmish
            // scenario sets up its kingdoms with it).
            "MedievalWarfare.Sim.World::ChangeOwner", "MedievalWarfare.Sim.World::ConvertType", "MedievalWarfare.Sim.World::RefreshMaxHealth",
            "MedievalWarfare.Sim.SimulationConfig::AddTechnology",
        };
        Assembly assembly = typeof(AI.AIAssembly).Assembly;
        using var stream = File.OpenRead(assembly.Location);
        using var pe = new PEReader(stream);
        MetadataReader metadata = pe.GetMetadataReader();
        int calls = 0;
        foreach (MemberReferenceHandle handle in metadata.MemberReferences)
        {
            MemberReference member = metadata.GetMemberReference(handle);
            if (member.Parent.Kind != HandleKind.TypeReference)
            {
                continue;
            }

            TypeReference type = metadata.GetTypeReference((TypeReferenceHandle)member.Parent);
            string name = $"{metadata.GetString(type.Namespace)}.{metadata.GetString(type.Name)}::{metadata.GetString(member.Name)}";
            calls += name.StartsWith("MedievalWarfare.Sim.", StringComparison.Ordinal) ? 1 : 0;
            Assert.False(denied.Contains(name), $"MedievalWarfare.AI calls {name}; the AI may change the world only through commands.");
        }

        Assert.True(calls > 0, "the check found no Sim member references at all");
    }

    private static string ProjectName(string assemblyName)
        => ProjectOfAssembly.TryGetValue(assemblyName, out string? project) ? project : assemblyName;

    private static string[] ForbiddenPackages(string project, XDocument csproj)
        => csproj.Descendants()
            .Where(e => e.Name.LocalName is "PackageReference" or "PackageDownload")
            .Select(e => (e.Attribute("Include") ?? e.Attribute("Update"))?.Value ?? string.Empty)
            .Where(id => !AllowedPackages[project].Contains(id, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

    private static XDocument LoadProject(string project)
        => XDocument.Load(Path.Combine(RepositoryPaths.Root, "src", project, project + ".csproj"));

    private static HashSet<string> TransitiveReferences(string project)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>([project]);
        while (pending.Count > 0)
        {
            string current = pending.Pop();
            foreach (XElement reference in LoadProject(current).Descendants("ProjectReference"))
            {
                string name = Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value.Replace('\\', '/'));
                if (seen.Add(name))
                {
                    pending.Push(name);
                }
            }
        }

        return seen;
    }
}
