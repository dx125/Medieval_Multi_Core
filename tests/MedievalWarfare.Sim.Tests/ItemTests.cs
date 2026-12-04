using System.Linq;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Core.Ids;
using MedievalWarfare.Sim.Commands;
using MedievalWarfare.Sim.Components;
using MedievalWarfare.Sim.Events;
using Xunit;
using static MedievalWarfare.Sim.Tests.CombatMagicFixtures;
using static MedievalWarfare.Sim.Tests.GameplayFixtures;

namespace MedievalWarfare.Sim.Tests;

/// <summary>picking up, dropping, using and giving items; their effects; crafting.</summary>
public class ItemTests
{
    private static MapObject Item(string key, int tileX, int tileY) => Unit(key, MapObject.Nature, tileX, tileY);

    private static void Pick(SimDriver d, EntityId unit, EntityId item)
    {
        d.Order(d.World.Identities.Get(unit).Owner, CommandKind.PickItem, [unit], target: item);
        d.RunUntil(() => d.World.IsHeld(item) || !d.World.Entities.IsAlive(item), 400);
    }

    [Fact]
    public void A_weapon_raises_attack_while_carried()
    {
        // footman 9 - defence 2 = 7; with the weapon 12 - 2 = 10... minus nothing: 10.
        using var d = new SimDriver(TestMap(24, 12, Unit("west.footman", 0, 4, 4), Item("common.item", 6, 4), Unit("west.footman", 1, 10, 4)), ruleset: Base);
        EntityId footman = OfType(d.World, "west.footman", 0).Single();
        EntityId enemy = OfType(d.World, "west.footman", 1).Single();
        EntityId sword = OfType(d.World, "common.item").Single();
        d.Order(1, CommandKind.SetStance, [enemy], arg0: (int)CombatStance.HoldFire);
        Pick(d, footman, sword);
        Assert.True(d.World.IsHeld(sword));
        Assert.Equal(1, d.World.Inventories.Get(footman).Count);
        d.Order(0, CommandKind.Attack, [footman], target: enemy);
        d.RunUntil(() => d.Count(SimEventKind.Damaged) > 0, 400);
        Assert.Equal(10, Of(d, SimEventKind.Damaged).First().Arg);

        d.Order(0, CommandKind.DropItem, [footman], arg0: 0);
        d.Step();
        Assert.False(d.World.IsHeld(sword));
        Assert.Equal(0, d.World.Inventories.Get(footman).Count);
        d.Order(0, CommandKind.Attack, [footman], target: enemy);
        int before = d.Count(SimEventKind.Damaged);
        d.RunUntil(() => d.Count(SimEventKind.Damaged) > before, 400);
        Assert.Equal(7, Of(d, SimEventKind.Damaged).Last().Arg);
    }

    [Fact]
    public void Two_units_racing_for_one_item_never_duplicate_it()
    {
        using var d = new SimDriver(TestMap(24, 12, Unit("west.footman", 0, 4, 4), Unit("west.footman", 0, 8, 4), Item("common.item", 6, 4)), ruleset: Base);
        EntityId[] footmen = [.. OfType(d.World, "west.footman")];
        EntityId sword = OfType(d.World, "common.item").Single();
        d.Order(0, CommandKind.PickItem, footmen, target: sword);
        d.RunUntil(() => d.World.Errands.Count == 0, 400);
        Assert.Equal(1, d.World.Items.Count);
        Assert.Equal(1, footmen.Sum(f => d.World.Inventories.Get(f).Count));
        Assert.Equal(1, d.Count(SimEventKind.ItemPicked));
    }

    [Fact]
    public void A_full_inventory_takes_nothing_more()
    {
        Ruleset rules = BaseWith("west.footman: { Inventory: { slots: 1 } }");
        using var d = new SimDriver(TestMap(24, 12, Unit("west.footman", 0, 4, 4), Item("common.item", 5, 4), Item("common.item_armor", 5, 6)), ruleset: rules);
        EntityId footman = OfType(d.World, "west.footman").Single();
        Pick(d, footman, OfType(d.World, "common.item").Single());
        d.Order(0, CommandKind.PickItem, [footman], target: OfType(d.World, "common.item_armor").Single());
        d.Step();
        Assert.Contains(CommandRejection.InventoryFull, d.Rejections());
    }

    [Fact]
    public void A_peasant_delivers_its_load_at_the_store_it_is_sent_to()
    {
        using var d = new SimDriver(
            TestMap(40, 12, Structure("west.castle", 0, 2, 2), Structure("west.storage", 0, 30, 2), Unit("west.peon", 0, 8, 8), Item("common.resitem", 9, 8)),
            ruleset: Base);
        int goldId = Resource("gold");
        int gold = d.World.Players[0].Resources[goldId];
        EntityId peon = OfType(d.World, "west.peon").Single();
        Pick(d, peon, OfType(d.World, "common.resitem").Single());
        Assert.Equal(100, d.World.Workers.Get(peon).CarryAmount); // on its way to the nearest store, the castle

        // Sent to the storage instead.
        EntityId storage = OfType(d.World, "west.storage").Single();
        d.Order(0, CommandKind.Harvest, [peon], target: storage);
        d.RunUntil(() => d.World.Workers.Get(peon).CarryAmount == 0, 3000);
        Assert.Equal(gold + 100, d.World.Players[0].Resources[goldId]);
        Assert.Equal(storage.Index, d.Events.Last(e => e.Event.Kind == SimEventKind.ResourceDelivered).Event.Y);
        for (int t = 0; t < 100; t++)
        {
            d.Step();
        }

        Assert.Equal(WorkerTask.None, d.World.Workers.Get(peon).Task); // the order ends with the delivery

        // A peasant with nothing to deliver is not sent.
        d.Order(0, CommandKind.Harvest, [peon], target: storage);
        d.Step();
        Assert.Contains(CommandRejection.NoValidEntities, d.Rejections());
    }

    [Fact]
    public void Resource_items_go_to_the_stockpile_and_a_peasant_carries_them_home()
    {
        using var d = new SimDriver(
            TestMap(24, 12, Structure("west.castle", 0, 14, 2), Unit("west.footman", 0, 4, 4), Unit("west.peon", 0, 4, 8), Item("common.resitem", 6, 4), Item("common.resitem", 6, 8)),
            ruleset: Base);
        int goldId = Resource("gold");
        int gold = d.World.Players[0].Resources[goldId];
        EntityId[] items = [.. OfType(d.World, "common.resitem").OrderBy(i => d.World.Positions.Get(i).Y)];
        Pick(d, OfType(d.World, "west.footman").Single(), items[0]);
        Assert.False(d.World.Entities.IsAlive(items[0]));
        Assert.Equal(gold + 100, d.World.Players[0].Resources[goldId]); // at once (default amount)

        // A peasant takes it as its load and delivers it.
        EntityId peon = OfType(d.World, "west.peon").Single();
        Pick(d, peon, items[1]);
        Assert.Equal((100, goldId), (d.World.Workers.Get(peon).CarryAmount, (int)d.World.Workers.Get(peon).CarryResource));
        Assert.Equal(gold + 100, d.World.Players[0].Resources[goldId]);
        d.RunUntil(() => d.World.Workers.Get(peon).CarryAmount == 0, 2000);
        Assert.Equal(gold + 200, d.World.Players[0].Resources[goldId]);
    }

    [Fact]
    public void Potions_raise_the_maximum_health_and_give_experience_and_are_used_up()
    {
        using var d = new SimDriver(TestMap(24, 12, Unit("west.footman", 0, 4, 4), Item("common.item_health", 5, 4), Item("common.item_health", 5, 6)), ruleset: Base);
        Grant(d.World, 0, "tech_learning");
        EntityId footman = OfType(d.World, "west.footman").Single();
        EntityId potion = OfType(d.World, "common.item_health").First();
        EntityId plus = OfType(d.World, "common.item_health").Last();
        d.World.Items.Get(plus).Effect = ItemEffect.Levels; // a potion of one point of experience
        d.World.Items.Get(plus).Power = 1;
        Pick(d, footman, potion);
        Pick(d, footman, plus);
        int max = d.World.Healths.Get(footman).Max;
        d.World.Healths.Get(footman).Current = 10;
        d.Order(0, CommandKind.UseItem, [footman], arg0: 0);
        d.Step();
        // its 100 hit points raise the maximum for good and fill by as much.
        Assert.Equal(max + 100, d.World.Healths.Get(footman).Max);
        Assert.Equal(110, Hp(d, footman));
        Assert.False(d.World.Entities.IsAlive(potion));
        d.Order(0, CommandKind.UseItem, [footman], arg0: 0);
        d.Step();
        Assert.Equal(1, d.World.Experiences.Get(footman).Level); // one point: the first level
        Assert.Equal(0, d.World.Inventories.Get(footman).Count);
        d.World.RefreshMaxHealth(footman);
        Assert.Equal(max + 100, d.World.Healths.Get(footman).Max); // it stays
    }

    [Fact]
    public void A_spell_book_has_charges_and_a_cooldown()
    {
        // The Fire Rain book: 3 charges, 10 s between uses, no mana needed.
        using var d = new SimDriver(TestMap(32, 16, Unit("west.footman", 0, 4, 4), Item("common.item_magic", 5, 4)), ruleset: Base);
        EntityId footman = OfType(d.World, "west.footman").Single();
        EntityId book = OfType(d.World, "common.item_magic").Single();
        Pick(d, footman, book);
        for (int use = 0; use < 3; use++)
        {
            d.Order(0, CommandKind.UseItem, [footman], (12 * Tile) + use, 8 * Tile, arg0: 0);
            d.RunUntil(() => d.Count(SimEventKind.SpellCast) == use + 1, 400);
            Assert.Equal(use + 1, d.Count(SimEventKind.SpellCast));
            if (use < 2)
            {
                d.Order(0, CommandKind.UseItem, [footman], 12 * Tile, 8 * Tile, arg0: 0);
                d.Step();
                Assert.Contains(CommandRejection.SpellNotReady, d.Rejections());
                d.RunUntil(() => false, 200); // the 10 s cooldown
            }
        }

        Assert.False(d.World.Entities.IsAlive(book)); // spent
        Assert.Equal(0, d.World.Inventories.Get(footman).Count);
    }

    [Fact]
    public void A_unit_with_mana_learns_a_books_spell_and_casts_it_as_its_own()
    {
        // 0x4640f0: a book used with no target teaches its spell to a holder with a mana pool that does not
        // know it; the book is used up. The spell then costs the unit's own mana and needs the same research.
        using var d = new SimDriver(
            TestMap(32, 12, Unit("west.mage", 0, 4, 4), Item("common.item_magic", 5, 4), Unit("west.footman", 0, 4, 8), Item("common.item_magic", 5, 8), Unit("west.footman", 1, 10, 4)),
            ruleset: Base);
        Ruleset rules = d.World.Ruleset;
        EntityId mage = OfType(d.World, "west.mage").Single();
        EntityId footman = OfType(d.World, "west.footman", 0).Single();
        EntityId enemy = OfType(d.World, "west.footman", 1).Single();
        EntityId[] books = [.. OfType(d.World, "common.item_magic").OrderBy(b => d.World.Positions.Get(b).Y)];
        EntityTraits traits = d.World.TypeOf(mage).Traits;
        int spell = Enumerable.Range(0, rules.Spells.Count).First(s => !traits.CanCast((ushort)s) && rules.Spells[s].Target == SpellTarget.Unit
            && rules.Spells[s].Effect != SpellEffect.Heal);
        int gate = rules.OrderTechnology(rules.Spells[spell].Key, "west");
        if (gate >= 0)
        {
            Grant(d.World, 0, rules.Technologies[gate].Key);
        }

        d.Order(1, CommandKind.SetStance, [enemy], arg0: (int)CombatStance.HoldFire);
        d.Order(0, CommandKind.SetStance, [mage, footman], arg0: (int)CombatStance.HoldFire);
        foreach (EntityId b in books)
        {
            d.World.Items.Get(b).Spell = (ushort)(spell + 1);
        }

        Pick(d, mage, books[0]);
        Pick(d, footman, books[1]);
        int rejected = d.Rejections().Count;
        d.Order(0, CommandKind.CastSpell, [mage], target: enemy, arg0: spell);
        d.Step();
        Assert.Equal(rejected + 1, d.Rejections().Count); // not yet its spell

        d.Order(0, CommandKind.UseItem, [mage], target: mage, arg0: 0, arg1: 1);
        d.Step();
        Assert.True(d.World.HasLearned(mage, spell));
        Assert.False(d.World.Entities.IsAlive(books[0])); // used up, whatever its charges
        Assert.Equal(spell, Of(d, SimEventKind.ItemUsed).Last().Y);

        d.World.Manas.Get(mage).MilliMana = 90_000;
        d.Order(0, CommandKind.CastSpell, [mage], target: enemy, arg0: spell);
        d.RunUntil(() => d.Count(SimEventKind.SpellCast) == 1, 400);
        Assert.Equal(1, d.Count(SimEventKind.SpellCast));
        Assert.True(d.World.Manas.Get(mage).MilliMana < 90_000); // its own mana

        // A unit without a mana pool cannot learn; a unit that knows the spell already cannot learn it again.
        rejected = d.Rejections().Count;
        d.Order(0, CommandKind.UseItem, [footman], target: footman, arg0: 0, arg1: 1);
        d.Step();
        Assert.Equal(rejected + 1, d.Rejections().Count);
        Assert.True(d.World.Entities.IsAlive(books[1]));
    }

    [Fact]
    public void A_map_book_may_never_run_out_and_waits_its_own_pool()
    {
        //: a book without limited charges is endless; one that needs mana waits its own pool (6 s here) instead of
        // the type's 10 s. The caster itself waits for nothing.
        using var d = new SimDriver(TestMap(32, 16, Unit("west.footman", 0, 4, 4), Item("common.item_magic", 5, 4)), ruleset: Base);
        EntityId footman = OfType(d.World, "west.footman").Single();
        EntityId book = OfType(d.World, "common.item_magic").Single();
        ref ItemState state = ref d.World.Items.Get(book);
        state.Flags = ItemStateFlags.Endless | ItemStateFlags.OwnCooldown;
        state.CooldownMs = 6_000;
        int charges = state.Charges;
        Pick(d, footman, book);
        int tickMs = d.World.Config.TickLengthMilliseconds;
        int NotReady() => d.Rejections().Count(r => r == CommandRejection.SpellNotReady);
        for (int use = 0; use < 5; use++) // more casts than the type's three charges
        {
            d.Order(0, CommandKind.UseItem, [footman], (12 * Tile) + use, 8 * Tile, arg0: 0);
            d.RunUntil(() => d.Count(SimEventKind.SpellCast) == use + 1, 400);
            Assert.Equal(use + 1, d.Count(SimEventKind.SpellCast));
            d.RunUntil(() => false, 5_500 / tickMs); // not yet the pool
            int rejected = NotReady();
            d.Order(0, CommandKind.UseItem, [footman], 12 * Tile, 8 * Tile, arg0: 0);
            d.Step();
            Assert.Equal(rejected + 1, NotReady()); // its own pool refills first
            d.RunUntil(() => false, 1_000 / tickMs); // 6.5 s: the pool is full, the type's 10 s are not over
        }

        Assert.True(d.World.Entities.IsAlive(book)); // never used up
        Assert.Equal(charges, d.World.Items.Get(book).Charges);

        // An own pool of 0 (the record does not need mana): no wait at all, never the type's 10 s.
        d.World.Items.Get(book).CooldownMs = 0;
        d.RunUntil(() => false, 6_000 / tickMs);
        int casts = d.Count(SimEventKind.SpellCast);
        d.Order(0, CommandKind.UseItem, [footman], 12 * Tile, 8 * Tile, arg0: 0);
        d.RunUntil(() => d.Count(SimEventKind.SpellCast) == casts + 1, 400);
        int before = NotReady();
        d.Order(0, CommandKind.UseItem, [footman], 13 * Tile, 8 * Tile, arg0: 0);
        d.Step();
        Assert.Equal(before, NotReady());
        d.RunUntil(() => d.Count(SimEventKind.SpellCast) == casts + 2, 400);
        Assert.Equal(casts + 2, d.Count(SimEventKind.SpellCast));
    }

    [Fact]
    public void A_dead_units_items_fall_to_the_ground_and_friends_can_be_given_items()
    {
        using var d = new SimDriver(TestMap(24, 12, Unit("west.footman", 0, 4, 4), Unit("west.archer", 0, 4, 7), Item("common.item", 5, 4), Item("common.item_armor", 5, 5)), ruleset: Base);
        EntityId footman = OfType(d.World, "west.footman").Single();
        EntityId archer = OfType(d.World, "west.archer").Single();
        EntityId sword = OfType(d.World, "common.item").Single();
        EntityId armor = OfType(d.World, "common.item_armor").Single();
        Pick(d, footman, sword);
        Pick(d, footman, armor);
        d.Order(0, CommandKind.GiveItem, [footman], target: archer, arg0: 1);
        d.RunUntil(() => d.World.Inventories.Get(archer).Count == 1, 400);
        Assert.True(d.World.Helds.Get(armor).Holder == archer.Value);

        Position at = d.PositionOf(footman);
        d.Order(0, CommandKind.DebugKill, [footman]);
        d.Step();
        Assert.False(d.World.IsHeld(sword));
        Assert.Equal(at, d.PositionOf(sword));
        Assert.Contains(Of(d, SimEventKind.ItemDropped), e => e.Entity == sword);
    }

    [Fact]
    public void The_magic_workshop_makes_an_item_from_the_gold_paid_one_at_a_time_for_a_kingdom()
    {
        using var d = new SimDriver(TestMap(32, 16, Structure("south.arcane_workshop", 0, 8, 4), Structure("south.arcane_workshop", 0, 20, 4)), ruleset: Base);
        EntityId[] workshops = [.. OfType(d.World, "south.arcane_workshop")];
        int gold = d.World.Players[0].Resources[Resource("gold")];
        d.Order(0, CommandKind.CraftItem, [workshops[0]], arg0: Id("common.item_plusplus"), arg1: 320);
        d.Step();
        Assert.Equal(gold - 320, d.World.Players[0].Resources[Resource("gold")]); // all of it, at once
        d.Order(0, CommandKind.CraftItem, [workshops[1]], arg0: Id("common.item_plusplus"), arg1: 100);
        d.Step();
        Assert.Contains(CommandRejection.QueueFull, d.Rejections()); // one magic item per kingdom at a time (K+0x12a)
        int start = d.World.Tick.Value;
        d.RunUntil(() => d.Count(SimEventKind.ItemCrafted) > 0, 2000);
        Assert.InRange(d.World.Tick.Value - start, (320 * 250 / 50) - 2, (320 * 250 / 50) + 1); // 250 ms a gold
        EntityId item = OfType(d.World, "common.item_plusplus").Single();
        Assert.Equal((80, ItemEffect.Attack), (d.World.Items.Get(item).Power, d.World.Items.Get(item).Effect)); // a sword of 320 / 4
        d.Order(0, CommandKind.CraftItem, [workshops[1]], arg0: Id("common.item_plusplus"), arg1: 5);
        d.Step();
        Assert.Contains(CommandRejection.InvalidArgument, d.Rejections()); // at least 10 gold
    }

    [Fact]
    public void The_magic_workshop_makes_books_of_other_spells_potions_of_each_effect_and_shields()
    {
        using var d = new SimDriver(TestMap(32, 16, Structure("south.arcane_workshop", 0, 8, 4), Unit("west.footman", 0, 20, 4), Unit("west.footman", 1, 26, 4)), ruleset: Base);
        Grant(d.World, 0, "tech_learning");
        EntityId workshop = OfType(d.World, "south.arcane_workshop").Single();
        EntityId footman = OfType(d.World, "west.footman", 0).Single();
        d.World.Players[0].Resources[Resource("gold")] = 5000;
        EntityId enemy = OfType(d.World, "west.footman", 1).Single();
        d.Order(0, CommandKind.SetStance, [footman], arg0: (int)CombatStance.HoldFire); // no fight while the workshop works
        d.Order(1, CommandKind.SetStance, [enemy], arg0: (int)CombatStance.HoldFire);
        EntityId Make(string type, int variant, int gold)
        {
            int before = d.Count(SimEventKind.ItemCrafted);
            d.Order(0, CommandKind.CraftItem, [workshop], variant, 0, arg0: Id(type), arg1: gold);
            d.RunUntil(() => d.Count(SimEventKind.ItemCrafted) > before, 6000);
            Assert.Equal(before + 1, d.Count(SimEventKind.ItemCrafted));
            return Of(d, SimEventKind.ItemCrafted).Last().Entity;
        }

        // A shield (power items: sword, bow, shield): defence while carried, in its own look.
        ItemDefinition power = Base.EntityTypes[Id("common.item_plusplus")].Traits.Item!;
        EntityId shield = Make("common.item_plusplus", 2, 20);
        ItemState s = d.World.Items.Get(shield);
        Assert.Equal((ItemEffect.Defence, 5, "item_shield1"), (s.Effect, s.Power, power.Looks[s.Look - 1])); // 20 / 4
        int defence = Sim.Systems.CombatStats.Defence(d.World, footman, d.World.TypeOf(footman));
        int attack = Sim.Systems.CombatStats.Attack(d.World, footman, d.World.TypeOf(footman), d.World.TypeOf(footman).Traits.Armament!);
        Pick(d, footman, shield);
        Assert.Equal(defence + 5, Sim.Systems.CombatStats.Defence(d.World, footman, d.World.TypeOf(footman)));
        Assert.Equal(attack, Sim.Systems.CombatStats.Attack(d.World, footman, d.World.TypeOf(footman), d.World.TypeOf(footman).Traits.Armament!));

        // A potion of experience: 15 gold makes 3 points, the first two levels.
        EntityId potion = Make("common.item_health", 0, 15);
        Assert.Equal((ItemEffect.Levels, 3), (d.World.Items.Get(potion).Effect, d.World.Items.Get(potion).Power));
        int hp = Hp(d, footman);
        Pick(d, footman, potion);
        d.Order(0, CommandKind.UseItem, [footman], arg0: 1);
        d.Step();
        d.Step();
        Assert.False(d.World.Entities.IsAlive(potion));
        Assert.Equal(2, d.World.Experiences.Get(footman).Level);
        Assert.True(Hp(d, footman) >= hp); // no hit points from a potion of experience

        // A book of Lightning, not Fire Rain: (160 / 4) / 20 = two uses for 160 gold.
        EntityId book = Make("common.item_magic", 1, 160);
        Assert.Equal(Base.SpellId("spell_lightning"), d.World.ItemSpell(book));
        Assert.Equal(2, d.World.Items.Get(book).Charges);
        Pick(d, footman, book);
        d.Order(0, CommandKind.UseItem, [footman], target: enemy, arg0: 1);
        d.RunUntil(() => d.Count(SimEventKind.SpellCast) > 0, 400);
        Assert.Equal(1, d.World.Items.Get(book).Charges);

        // Out of range: a variant the type does not have.
        d.Order(0, CommandKind.CraftItem, [workshop], 3, 0, arg0: Id("common.item_plusplus"), arg1: 100);
        d.Step();
        Assert.Contains(CommandRejection.InvalidArgument, d.Rejections());
    }

    [Fact]
    public void A_spell_book_takes_twice_as_long_as_another_item_for_the_same_gold()
    {
        // 1.05: magic books made in the magic workshop are four times more expensive and take twice as long - a book's
        // charges are a quarter of its gold over its rate, and it takes 500 ms a gold against 250.
        (int Power, int LeftMs) Craft(string item)
        {
            using var d = new SimDriver(TestMap(24, 16, Structure("south.arcane_workshop", 0, 8, 4)), ruleset: Base);
            EntityId workshop = OfType(d.World, "south.arcane_workshop").Single();
            d.Order(0, CommandKind.CraftItem, [workshop], arg0: Id(item), arg1: 400);
            d.Step();
            CraftJob job = d.World.CraftJobs.Get(workshop);
            return (job.Power, job.LeftMs);
        }

        (int weaponPower, int weaponMs) = Craft("common.item_plusplus");
        (int bookPower, int bookMs) = Craft("common.item_magic");
        Assert.Equal((400, 400), (weaponPower, bookPower)); // the gold paid
        Assert.Equal(400 * 500, bookMs + 50); // one tick (50 ms) has run
        Assert.Equal(400 * 250, weaponMs + 50);
    }
}
