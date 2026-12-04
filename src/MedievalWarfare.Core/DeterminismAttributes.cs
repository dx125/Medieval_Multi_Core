using System;

namespace MedievalWarfare.Core;

/// <summary>
/// Marks an assembly as determinism-critical. MedievalWarfare.Analyzers then reports floating point,
/// wall-clock time, non-deterministic random sources, unordered hash-collection iteration and runtime
/// code generation as errors. Applied automatically by the <c>MedievalWarfareDeterministic</c> MSBuild property.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
public sealed class MedievalWarfareDeterministicAttribute : Attribute
{
}

/// <summary>
/// Marks an assembly that must not perform file or network I/O.
/// Applied automatically by the <c>MedievalWarfareNoIO</c> MSBuild property.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
public sealed class MedievalWarfareNoIOAttribute : Attribute
{
}
