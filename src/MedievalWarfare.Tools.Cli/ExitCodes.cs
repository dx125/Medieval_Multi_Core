namespace MedievalWarfare.Tools.Cli;

/// <summary>Process exit codes of <c>mw</c>.
/// </summary>
internal static class ExitCodes
{
    public const int Success = 0;

    /// <summary>The command ran and found a mismatch.</summary>
    public const int Mismatch = 1;

    /// <summary>Invalid arguments, or input that cannot be read.</summary>
    public const int UsageError = 2;
}
