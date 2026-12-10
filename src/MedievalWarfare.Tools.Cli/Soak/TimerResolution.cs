using System;
using System.Runtime.InteropServices;

namespace MedievalWarfare.Tools.Cli.Soak;

/// <summary>Windows timer resolution for the soak's relay and peers (<c>timeBeginPeriod(1)</c>): otherwise a 1 ms
/// sleep lasts 15.6 ms and the relay's 12.5 ms tick deadlines (4x speed) would close in bursts.
/// </summary>
internal static partial class TimerResolution
{
    public static void Begin()
    {
        if (OperatingSystem.IsWindows())
        {
            _ = TimeBeginPeriod(1);
        }
    }

    [LibraryImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static partial uint TimeBeginPeriod(uint period);
}
