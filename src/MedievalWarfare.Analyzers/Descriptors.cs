using Microsoft.CodeAnalysis;

namespace MedievalWarfare.Analyzers;

/// <summary>Diagnostic descriptors of the determinism rules.</summary>
public static class Descriptors
{
    private const string Category = "Determinism";

    /// <summary>MWD001: floating point.</summary>
    public static readonly DiagnosticDescriptor FloatingPoint = new(
        id: "MWD001",
        title: "Floating point is not allowed in deterministic code",
        messageFormat: "Floating-point type '{0}' is not allowed in a [MedievalWarfareDeterministic] assembly; use MedievalWarfare.Core.Numerics.Fixed or integers",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "float, double, decimal, Half, MathF and System.Numerics vector types give results that can differ between platforms, compilers and JIT modes.");

    /// <summary>MWD002: non-deterministic random source.</summary>
    public static readonly DiagnosticDescriptor RandomSource = new(
        id: "MWD002",
        title: "Non-deterministic random source",
        messageFormat: "'{0}' is not allowed in a [MedievalWarfareDeterministic] assembly; use the match's MedievalWarfare.Core.Rng.RngStreams",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "System.Random, RandomNumberGenerator, Guid.NewGuid and Path.GetRandomFileName are not reproducible from the match seed; System.HashCode, string hash codes and RuntimeHelpers.GetHashCode are randomized per process.");

    /// <summary>MWD003: wall-clock time.</summary>
    public static readonly DiagnosticDescriptor WallClock = new(
        id: "MWD003",
        title: "Wall-clock time in deterministic code",
        messageFormat: "'{0}' reads wall-clock time and is not allowed in a [MedievalWarfareDeterministic] assembly; use the sim tick",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "DateTime.Now/UtcNow/Today, DateTimeOffset.Now/UtcNow, Stopwatch, TimeProvider and Environment.TickCount differ between peers.");

    /// <summary>MWD004: iteration over an unordered collection.</summary>
    public static readonly DiagnosticDescriptor UnorderedIteration = new(
        id: "MWD004",
        title: "Iteration over an unordered collection",
        messageFormat: "foreach over '{0}' has no defined order; iterate a sorted or insertion-ordered collection instead",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Dictionary and HashSet enumeration order (including their Keys and Values, and through casts) depends on hash codes and the history of the collection.");

    /// <summary>MWD005: runtime code generation.</summary>
    public static readonly DiagnosticDescriptor CodeGeneration = new(
        id: "MWD005",
        title: "Runtime code generation",
        messageFormat: "'{0}' generates code at runtime and is not allowed",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "System.Reflection.Emit and compiling expression trees do not work under NativeAOT.");

    /// <summary>MWD006: file or network I/O.</summary>
    public static readonly DiagnosticDescriptor InputOutput = new(
        id: "MWD006",
        title: "File or network I/O in simulation code",
        messageFormat: "'{0}' performs file or network I/O, which is not allowed in a [MedievalWarfareNoIO] assembly",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Sim, Scripting and AI consume only compiled Ruleset and MapData objects and never perform I/O.");

    /// <summary>MWC001: an interpolated string formats a culture-sensitive value with the machine's culture.</summary>
    public static readonly DiagnosticDescriptor CultureFormatting = new(
        id: "MWC001",
        title: "Interpolated string formats with the current culture",
        messageFormat: "This hole formats a '{0}' with the machine's culture; build the string with CultureInfo.InvariantCulture (string.Create, FormattableString.Invariant)",
        category: "Globalization",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Output that changes with the machine's locale breaks reports, facts and hashes made from it; CA1305 does not cover interpolation.");
}
