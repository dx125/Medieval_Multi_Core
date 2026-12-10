; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
MWD001 | Determinism | Error | DeterminismAnalyzer, floating point
MWD002 | Determinism | Error | DeterminismAnalyzer, non-deterministic random source
MWD003 | Determinism | Error | DeterminismAnalyzer, wall-clock time
MWD004 | Determinism | Error | DeterminismAnalyzer, unordered collection iteration
MWD005 | Determinism | Error | DeterminismAnalyzer, runtime code generation
MWD006 | Determinism | Error | DeterminismAnalyzer, file or network I/O
MWC001 | Globalization | Error | CultureAnalyzer, interpolated string formatted with the current culture
