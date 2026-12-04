using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MedievalWarfare.Tools.Cli.Commands;

namespace MedievalWarfare.Tools.Cli;

/// <summary>Command dispatcher for <c>mw</c>.</summary>
internal static class CliApp
{
    private static readonly (string Name, string Summary, Func<string[], TextWriter, TextWriter, int> Run)[] Commands =
    [
        ("mapgen [options]", "generate a random map; --out <dir> writes a debug dump, a summary and a PNG preview", MapGenCommand.Run),
        ("bench [options]", "run the synthetic sim benchmark; reports tick p50/p99 and the final hash", BenchCommand.Run),
        ("campaign run (--demo | <file>)", "play campaigns headless with the scripted solver; reports which missions complete", CampaignCommand.Run),
        ("replay verify|record|info", "verify replays headlessly (every stored hash), record a computer match, show a header", ReplayCommand.Run),
        ("desync diff|extract", "component diff of two snapshots or a desync report; extract a report's snapshots", DesyncCommand.Run),
        ("soak [options]", "multiplayer soak: matches through a real relay with impaired UDP and disconnects", SoakCommand.Run),
    ];

    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        if (args.Length == 0)
        {
            PrintUsage(stderr);
            return ExitCodes.UsageError;
        }

        if (args[0] is "-h" or "--help" or "help")
        {
            PrintUsage(stdout);
            return ExitCodes.Success;
        }

        foreach ((string name, _, Func<string[], TextWriter, TextWriter, int> run) in Commands)
        {
            if (name.Split(' ')[0] == args[0])
            {
                return run(args.AsSpan(1).ToArray(), stdout, stderr);
            }
        }

        stderr.WriteLine($"mw: unknown command '{args[0]}'. Run 'mw --help' for the list of commands.");
        return ExitCodes.UsageError;
    }

    private static void PrintUsage(TextWriter output)
    {
        output.WriteLine("Usage: mw <command> [options]");
        output.WriteLine();
        output.WriteLine("Commands:");
        int width = Commands.Max(c => c.Name.Length) + 2;
        foreach ((string command, string summary, _) in Commands)
        {
            output.WriteLine($"  {command.PadRight(width)}{summary}");
        }
    }
}
