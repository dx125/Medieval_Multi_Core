using System;
using System.Runtime.InteropServices;

namespace MedievalWarfare.Sim.Kingdoms;

/// <summary>Per-kingdom cheat switches.</summary>
[Flags]
public enum CheatFlags : byte
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary><c>nofog</c>: explored areas stay in sight.</summary>
    NoFog = 1,

    /// <summary><c>notech</c>: every requirement counts as met.</summary>
    NoTech = 2,

    /// <summary><c>god</c>: the kingdom's units and buildings take no damage.</summary>
    God = 4,

    /// <summary><c>buildozer</c>: construction, training and research finish at once.</summary>
    Buildozer = 8,
}

/// <summary>
/// Per-kingdom world state: match statistics (F4 scores and the statistics
/// file), the tavern loan, tribute rate limiting and cheat switches. Plain data, block-copied into snapshots and hashed
/// every tick.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct KingdomState
{
#pragma warning disable CA1051 // Plain data.
    /// <summary>Resources gathered and delivered, by resource type id.</summary>
    public ResourceAmounts Gathered;

    /// <summary>Total resources gathered (all types).</summary>
    public long GatheredTotal;

    /// <summary>
    /// The raw score: 500 for each building destroyed, 200 for anything else killed, and what each load of gold
    /// or stone gave as it was taken from its mine; shown as (raw + 50) / 100.
    /// </summary>
    public long Score;

    /// <summary>Resource value (cost) of own buildings completed and units trained.</summary>
    public long BuildValue;

    /// <summary>Profit earned by trade.</summary>
    public long TradeIncome;

    /// <summary>Resources sent as tribute.</summary>
    public long TributeSent;

    /// <summary>Resources received as tribute.</summary>
    public long TributeReceived;

    /// <summary>Units trained.</summary>
    public int UnitsTrained;

    /// <summary>Own units killed.</summary>
    public int UnitsLost;

    /// <summary>Enemy units killed.</summary>
    public int UnitsKilled;

    /// <summary>Own buildings completed.</summary>
    public int BuildingsBuilt;

    /// <summary>Own buildings destroyed (killed or burned down).</summary>
    public int BuildingsLost;

    /// <summary>Enemy buildings destroyed.</summary>
    public int BuildingsDestroyed;

    /// <summary>Buildings captured.</summary>
    public int BuildingsCaptured;

    /// <summary>Technologies researched.</summary>
    public int TechnologiesResearched;

    /// <summary>The tick of the last tribute sent (rate limit).</summary>
    public int LastTributeTick;

    /// <summary>Resource of the outstanding loan, or <see cref="NoLoan"/>.</summary>
    public int LoanResource;

    /// <summary>Amount of the outstanding loan (to pay back, interest included).</summary>
    public int LoanDue;

    /// <summary>How much the next loan may be.</summary>
    public int LoanLimit;

    /// <summary>From this tick on, <see cref="LoanLimit"/> is raised by the step after a repayment (-1 = no pending raise).</summary>
    public int LoanRaiseTick;

    /// <summary>The tick the kingdom was defeated or won (-1 while playing).</summary>
    public int OutcomeTick;

    /// <summary>Cheat switches.</summary>
    public CheatFlags Cheats;

    /// <summary>Unused since the taverns keep their own offers; always 0.</summary>
    public byte TavernTaken;

    /// <summary>The resource the tavern exchange under way takes.</summary>
    public byte ExchangeGive;

    /// <summary>The resource the tavern exchange under way gives, a unit at a time.</summary>
    public byte ExchangeReceive;

    /// <summary>Unused since the taverns keep their own offers; always 0.</summary>
    public int TavernPeriod;

    /// <summary>Units of the tavern exchange under way still to come; 0 when none is under way.</summary>
    public int ExchangeLeft;

    /// <summary>Units the exchange under way gives in all.</summary>
    public int ExchangeTotal;

    /// <summary>The tick the next unit of the exchange comes.</summary>
    public int ExchangeNextTick;

    /// <summary>The tavern exchanging (<c>EntityId.Value</c>): the exchange ends if it is lost.</summary>
    public uint ExchangeTavern;
#pragma warning restore CA1051

    /// <summary><see cref="LoanResource"/> when no loan is outstanding.</summary>
    public const int NoLoan = -1;
}
