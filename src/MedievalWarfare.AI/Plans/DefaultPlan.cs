using MedievalWarfare.AI.Runtime;

namespace MedievalWarfare.AI.Plans;

/// <summary>
/// The default plan of a computer player: housing, a town of peasants, a first guard, then an army that grows with the
/// economy. It names only classes of the base ruleset, so it also documents what the rule engine can express. The
/// thresholds were chosen for this plan: the castle's room plus about one house per eight to twelve units, rounded so that
/// a house is started before the room runs out.
/// </summary>
public static class DefaultPlan
{
    /// <summary>The plan's name; it is part of the match fingerprint.</summary>
    public const string Name = "default";

    /// <summary>Builds the plan.</summary>
    public static AiProgram Create()
    {
        var plan = new AiProgramBuilder(Name);

        plan.Rule(r => r.Say("Computer player ready").ForgetThis());

        // Housing: keep room for the next units.
        plan.Block(b =>
        {
            b.Rule(r => r.Critical().WhenOwn("castle", 1));
            b.Rule(r => r.WhenOwn("units", 18).Have("house", 1));
            b.Rule(r => r.WhenOwn("units", 26).Have("house", 2));
            b.Rule(r => r.WhenOwn("units", 34).Have("house", 4));
            b.Rule(r => r.WhenOwn("units", 44).Have("house", 6));
            b.Rule(r => r.WhenOwn("units", 58).Have("house", 9));
            b.Rule(r => r.WhenOwn("units", 76).Have("house", 12));
            b.Rule(r => r.WhenOwn("units", 100).Have("house", 16));
            b.Rule(r => r.WhenOwn("units", 130).Have("house", 20));
        });

        // The town.
        plan.Rule(r => r.Have("castle"));
        plan.Block(b =>
        {
            b.Rule(r => r.Critical().WhenOwn("castle", 1));
            b.Rule(r => r.Have("peon", 10));
            b.Rule(r => r.WhenOwn("units", 16).Have("peon", 16));
            b.Rule(r => r.WhenOwn("units", 30).Have("peon", 22));
            b.Rule(r => r.WhenOwn("units", 50).Have("peon", 28));
            b.Rule(r => r.WhenDifficulty("hard").Have("peon", 40, percent: true));
            b.Rule(r => r.WhenDifficulty("hard", negated: true).Have("peon", 30, percent: true));
            b.Rule(r => r.WhenOwn("peon", 6).Have("farm"));
            b.Rule(r => r.WhenOwn("peon", 9).Have("lumber"));
            b.Rule(r => r.WhenOwn("peon", 12).Have("storage"));
        });

        // Hard: save stone for the second barracks (what follows may not spend it until 400 are stocked).
        plan.Block(b =>
        {
            b.Rule(r => r.Critical().WhenDifficulty("hard").WhenOwn("barrack").WhenOwn("barrack", 2, negated: true));
            b.Rule(r => r.Have("stone", 400));
            b.Rule(r => r.Have("needs_locked"));
        });

        // A first guard, then barracks.
        plan.Block(b =>
        {
            b.Rule(r => r.Critical().WhenOwn("castle").WhenOwn("peon", 8));
            b.Rule(r => r.Critical().Have("barrack", 1));
            b.Rule(r => r.Have("footman", 6));
            b.Rule(r => r.Have("archer", 4));
            b.Rule(r => r.WhenOwn("footman", 6).SetFlag("Guarded"));
        });
        plan.Rule(r => r.WhenFlag("Guarded").Say("My town is guarded").ForgetThis());

        // The army grows with the economy.
        plan.Block(b =>
        {
            b.Rule(r => r.Critical().WhenFlag("Guarded"));
            b.Rule(r => r.WhenOwn("peon", 16).Have("barrack", 2));
            b.Rule(r => r.Have("footman", 12));
            b.Rule(r => r.Have("archer", 8));
            b.Rule(r => r.Have("maceman", 6));
            b.Rule(r => r.WhenOwn("units", 50).Have("footman", 20, percent: true));
            b.Rule(r => r.WhenOwn("units", 50).Have("archer", 15, percent: true));
            b.Rule(r => r.WhenOwn("units", 70).Have("maceman", 10, percent: true));
            b.Rule(r => r.WhenOwn("knight").Have("knight", 10));
        });

        // What each culture trains best.
        plan.Block(b =>
        {
            b.Rule(r => r.Critical().WhenFlag("Guarded"));
            b.Rule(r => r.WhenCivilization("west").WhenOwn("barrack", 2).Have("pikeman", 10));
            b.Rule(r => r.WhenCivilization("south").WhenOwn("barrack", 2).Have("pikeman", 10));
            b.Rule(r => r.WhenCivilization("south").Have("heavy_cavalry", 8));
            b.Rule(r => r.WhenCivilization("east").Have("swift_rider", 8));
        });

        // Answer what the enemy brings.
        plan.Rule(r => r.ClearFlag("FacingCavalry"));
        plan.Rule(r => r.WhenEnemyHas("knight", 8).SetFlag("FacingCavalry"));
        plan.Rule(r => r.WhenEnemyHas("heavy_cavalry", 8).SetFlag("FacingCavalry"));
        plan.Rule(r => r.WhenFlag("FacingCavalry").WhenCivilization("west").Have("pikeman", 16));
        plan.Rule(r => r.WhenFlag("FacingCavalry").WhenCivilization("east").Have("maceman", 16));

        return plan.Build();
    }
}
