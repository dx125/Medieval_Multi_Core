using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MedievalWarfare.Content.Vfs;

namespace MedievalWarfare.Content.Rules;

/// <summary>The engine-default package: the rules files of the built-in rulesets (<c>rules/base.yaml</c>,
/// <c>rules/variant.yaml</c>) from <c>content/engine/</c> in the repository, embedded in this assembly. They hold
/// the mapping of the data tables onto traits and the rule constants; the tables themselves are mounted above them.
/// </summary>
public sealed class EngineDefaultsSource : IContentSource
{
    private const string Prefix = "engine/";

    private readonly SortedDictionary<string, string> _resources = new(StringComparer.Ordinal);

    /// <summary>Indexes the embedded files.</summary>
    public EngineDefaultsSource()
    {
        Assembly assembly = typeof(EngineDefaultsSource).Assembly;
        foreach (string name in assembly.GetManifestResourceNames())
        {
            string logical = name.Replace('\\', '/');
            if (logical.StartsWith(Prefix, StringComparison.Ordinal))
            {
                _resources[ContentPath.Normalize(logical[Prefix.Length..])] = name;
            }
        }

        var paths = new List<string>(_resources.Keys);
        Paths = paths;
    }

    /// <inheritdoc />
    public string Name => "engine defaults";

    /// <inheritdoc />
    public IReadOnlyList<string> Paths { get; }

    /// <inheritdoc />
    public bool Contains(string path) => _resources.ContainsKey(path);

    /// <inheritdoc />
    public byte[] ReadAllBytes(string path)
    {
        if (!_resources.TryGetValue(path, out string? name))
        {
            throw new FileNotFoundException($"'{path}' is not an engine default.", path);
        }

        using Stream stream = typeof(EngineDefaultsSource).Assembly.GetManifestResourceStream(name)
            ?? throw new FileNotFoundException($"Embedded resource '{name}' is missing.", path);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    /// <inheritdoc />
    public long GetSize(string path) => ReadAllBytes(path).LongLength;
}
