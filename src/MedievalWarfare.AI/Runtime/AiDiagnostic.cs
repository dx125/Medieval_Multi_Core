using System;

namespace MedievalWarfare.AI.Runtime;

/// <summary>How serious a message about a plan is.</summary>
public enum AiDiagnosticSeverity : byte
{
    /// <summary>Worth knowing; the plan still runs as written.</summary>
    Warning = 1,

    /// <summary>The plan cannot run as written; the broken part is skipped.</summary>
    Error = 2,
}

/// <summary>What a message about a plan is about.</summary>
public enum AiDiagnosticCode : byte
{
    /// <summary>A name the ruleset does not know.</summary>
    UnknownName = 1,

    /// <summary>A name used where its kind makes no sense.</summary>
    MisusedName = 2,
}

/// <summary>A message raised when a plan is bound to a ruleset.</summary>
/// <param name="Severity">How serious it is.</param>
/// <param name="Code">What it is about.</param>
/// <param name="Message">The text.</param>
public readonly record struct AiDiagnostic(AiDiagnosticSeverity Severity, AiDiagnosticCode Code, string Message)
{
    /// <inheritdoc />
    public override string ToString() => $"{Severity}: {Message}";
}
