using System;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Crafting;

/// <summary>一锅或一坛只留一件。按持有人所在世界的日历记封存、启封和下次可用日。</summary>
public struct Serving : IComponent
{
    /// <summary>功法、原批、经手人。配料明细在同件的用料表。</summary>
    public string Method, Batch, MakerName, Supply;
    public long Maker, Previous, LastGuest;
    /// <summary>城库中这坛所属的真实店址。随身行灶为空。</summary>
    public long Venue;
    /// <summary>初始分量、余量与实际交接次数。</summary>
    public int Portions, Left, Passed;
    /// <summary>制成时的品相和保存条件。</summary>
    public float Quality, Purity;
    /// <summary>日历日数。已开封后不再陈化，换主也不会重新计时。</summary>
    public double Made, Opened, Next;
    public bool Open;
    internal readonly bool Valid => Maker > 0 && !string.IsNullOrEmpty(Method) && !string.IsNullOrEmpty(Batch) &&
        Portions is >= 1 and <= 5 && Left > 0 && Left <= Portions && Passed >= 0 && Quality is > 0 and <= 3 &&
        Purity is >= .5f and <= 1 && double.IsFinite(Made + Opened + Next) && (!Open || Opened >= Made);
}

/// <summary>火候、辅料、陈化时间和每份用途随食方声明。陈年只看实历，不按行功次数或现实时间。</summary>
internal sealed class TableRecipe(string supply, Func<ItemShapeAsset> alternative, Func<ItemShapeAsset> vessel,
    float labor, float maturation, float sealedLife, float openedLife, int food, int heal, int spirit, Func<ItemShapeAsset> main = null)
{
    /// <summary>谷物与灵果同炊。没有麦子时可用整朵莲作第二味。</summary>
    internal static readonly TableRecipe Supper = new("wheat", () => ItemShapes.Lotus, () => ItemShapes.Ball, 3, 0, 90, 12, 18, 6, 3);
    /// <summary>一份石料作坛。未满一年可主动启封，此后再放也回不到原品相。</summary>
    internal static readonly TableRecipe Vintage = new("stone", () => ItemShapes.Stone, () => ItemShapes.Liquid, 6, 360, 3600, 60, 0, 0, 12);

    /// <summary>采灵叶入盏。草木各有灵性，离火六日便失味。</summary>
    internal static readonly TableRecipe Tea = new("wheat", () => ItemShapes.Flower, () => ItemShapes.Liquid, 2, 0, 30, 6, 2, 0, 8, () => ItemShapes.Herb);
    internal ItemShapeAsset Main => main?.Invoke() ?? ItemShapes.Fruit;
    internal readonly string Supply = supply;
    internal readonly Func<ItemShapeAsset> Alternative = alternative, Vessel = vessel;
    internal readonly float Days = labor, Maturity = maturation;
    internal readonly int Food = food, Heal = heal, Spirit = spirit;

    /// <summary>污浊缩短可存日数，开封不得将过期日向后延。</summary>
    internal double Limit(in Serving dish) => Math.Min(dish.Made + sealedLife * dish.Purity,
        dish.Open ? dish.Opened + openedLife * dish.Purity : double.PositiveInfinity);

    /// <summary>鲜食后半期失味，陈酿三年封顶。只读输入也供并行对照。</summary>
    internal float Strength(Serving dish, double day)
    {
        if (day >= Limit(dish)) return 0;
        double age = Math.Max(0, (dish.Open ? dish.Opened : day) - dish.Made);
        if (Maturity <= 0) return dish.Quality * (day - dish.Made <= sealedLife * dish.Purity * .5 ? 1 : .65f);
        return dish.Quality * (age < Maturity ? .25f : 1 + .25f * Math.Min(2, (int)(age / Maturity) - 1));
    }
}

/// <summary>随身行灶与封坛。先选批，等足工时，再核验主料、辅料与支付。每次实收只扣一份。</summary>
internal sealed partial class TableArt(TableRecipe recipe, PracticeArt.Hand cue) : ArtPractice
{
    internal override ActorTrait Consent => ActorTraits.SharedTable;
    private static double Today(Actor actor) => WorldCalendar.DayAt(ModClass.I.SubWorldManager.TimeOf(actor));

    /// <summary>穿门只平移日历基准。读档本身不发生平移。</summary>
    internal static void Shift(ActorExtend owner, double delta)
    {
        foreach (var item in owner.GetItems())
        {
            if (!item.HasComponent<Serving>()) continue;
            ref var meal = ref item.GetComponent<Serving>();
            meal.Made += delta;
            meal.Next += delta;
            if (meal.Open) meal.Opened += delta;
        }
    }

    /// <summary>同门只新做一批，先将上一批用完或交出。</summary>
    private static Entity Find(ActorExtend owner, string key) => owner.GetItems().FirstOrDefault(
        item => !item.IsNull && item.TryGetComponent(out Serving dish) && dish.Method == key);

    private static bool Free(Entity item) => item.IsAvailable() && !item.HasComponent<SectTreasureLoan>() &&
        !Autonomy.SupplyOrders.Reserved(item) && !Skills.ConstructedInventoryInputs.IsBorrowed(item);

    /// <summary>备料只找未占用的整批，先定原果。若用背包辅料则也要认原批。</summary>
    private static Entity Ingredient(ActorExtend owner, ItemShapeAsset shape, string batch)
    {
        foreach (var item in owner.GetItems())
        {
            if (!MaterialWorkshop.Available(item) || !Free(item) || item.GetComponent<ItemShape>().Type != shape ||
                !item.TryGetComponent(out MaterialLot lot) || lot.Form != "Whole" || lot.Units < 20 ||
                string.IsNullOrEmpty(lot.Batch) || batch != null && lot.Batch != batch) continue;
            return item;
        }
        return default;
    }

    /// <summary>开席给愿同食的近邻，自己也须确有缺口才会动用。附体尝鲜优先本人。</summary>
    private int Need(ActorExtend guest)
    {
        var a = guest.Base;
        if (a.isFighting() || a.is_unconscious || a.isBaby()) return 0;
        int value = recipe.Heal > 0 && a.getHealth() < a.getMaxHealth() ? 4 : 0;
        if (recipe.Food > 0 && a.needsFood() && a.getNutrition() < a.getMaxNutrition()) value += 2;
        if (recipe.Spirit > 0 && guest.HasCultisys<Xian>() && guest.GetWakanRestoreLimit() - guest.GetCultisys<Xian>().wakan >= 1) value++;
        return value;
    }

    /// <summary>从本人现有口粮和批号开始，不能在换世界前后接错同形材料。</summary>
    internal bool Work(ActorExtend owner, ArtStudy page, int rank, bool commit)
    {
        if (CultivateMethods.Active(owner)?.Course is not ArtCourse art || art.Tradition != this ||
            CraftSessionService.HasActiveCraft(owner.Base)) return false;
        var venue = Counter(owner.Base);
        bool full = false;
        if (venue != null && AtCounter(owner,page,art.Key,venue,commit,out full)) return true;
        var dish = Find(owner, art.Key);
        if (!dish.IsNull)
        {
            if (commit && page.Target > 0) { page.Missed++; page.Clear(); }
            return Serve(owner, page, dish, false, commit);
        }
        if (venue != null && full) return false;
        var actor = owner.Base;
        var fruit = Ingredient(owner, recipe.Main, page.Batch);
        bool start = page.Target == 0;
        // 只在开工时买原料。实际交钱后实物入本人行囊，失去辅料也不自动退款。
        bool buying = start && fruit.IsNull && venue != null && actor.money > 0;
        if (buying) fruit = FromMarket(actor);
        bool native = start ? actor.inventory.getResource(recipe.Supply) > 0 : string.IsNullOrEmpty(page.Formula);
        var side = native ? default : Ingredient(owner, recipe.Alternative(), start ? null : page.Formula);
        if (fruit.IsNull || (native ? actor.inventory.getResource(recipe.Supply) < 1 : side.IsNull))
        {
            if (commit && !start) { page.Missed++; page.Clear(); page.Formula = null; }
            return false;
        }
        var lot = fruit.GetComponent<MaterialLot>();
        if (start)
        {
            if (!commit) return true;
            if (buying)
            {
                if (Autonomy.SettlementStock.Deposit(actor.city,"gold",1) != 1) return false;
                actor.spendMoney(1);
                owner.AddSpecialItem(fruit);
                fruit.GetComponent<MaterialLot>().ConsignedCity = 0;
            }
            page.Target = actor.id;
            page.Batch = lot.Batch;
            page.Formula = native ? null : side.GetComponent<MaterialLot>().Batch;
            page.Begun++;
            page.Due = page.Days + recipe.Days + Workload.Days(actor, fruit.GetComponent<ItemLevel>(), 0, false, 0);
            ResultArt.Show(cue.Study, actor);
            return true;
        }
        const float cost = 5;
        if (owner.GetCultisys<Xian>().wakan < cost) return false;
        if (!commit) return true;
        using var payment = WakanResourceService.BeginAbility(owner, cost);
        if (payment == null) return false;
        double day = Today(actor);
        float impurity = Math.Clamp(lot.Impurity, 0, 1);
        if (!ModClass.I.SubWorldManager.IsAway(actor))
        {
            int cell = actor.current_tile.tile_id;
            float dirty = WorldWakanService.GetDirty(cell);
            impurity = Math.Max(impurity, dirty / (1 + dirty + WorldWakanService.GetClean(cell)));
        }
        int count = Math.Min(1 + rank, Math.Min(5, lot.Units / 20));
        var batch = new Serving
        {
            Venue = venue?.id ?? 0,
            Method = art.Key,
            Batch = lot.Batch,
            Maker = actor.id,
            MakerName = actor.getName(),
            Supply = native ? recipe.Supply : side.GetComponent<MaterialLot>().Batch,
            Made = day,
            Next = day,
            Portions = count,
            Left = count,
            Purity = 1 - .5f * impurity,
            Quality = (.85f + .35f * Math.Clamp(lot.Activity, 0, 1) + .2f * Math.Min(rank, 4)) * (1 - .5f * impurity)
        };
        var ingredients = new CraftIngredients { Inputs = native ? [lot] : [lot, side.GetComponent<MaterialLot>()] };
        var title = (art.Key + ".Dish").Localize();
        var item = SpecialItemUtils.StartBuild(recipe.Vessel(), World.world.getCurWorldTime(), actor.getName(), 1e6f)
            .AddComponent(batch).AddComponent(ingredients).AddComponent(fruit.GetComponent<ItemLevel>())
            .AddComponent(new EntityName(title)).Build();
        if (native)
        {
            int before = actor.inventory.getResource(recipe.Supply);
            actor.takeFromInventory(recipe.Supply, 1);
            if (actor.inventory.getResource(recipe.Supply) != before - 1) { item.DeleteEntity(); return false; }
        }
        else side.DeleteEntity();
        fruit.DeleteEntity();
        if (venue == null) owner.AddSpecialItem(item);
        else
        {
            actor.city.GetExtend().AddSpecialItem(item);
            venue.data.set("cw.table.maker",actor.id);
            venue.data.set("cw.table.dish",title);
        }
        payment.Commit();
        page.Clear(); page.Formula = null; page.Subject = title; page.Paid += cost; page.Completed++;
        HistoryFacts.Item(actor, item, "Craft");
        ResultArt.Show(cue, actor);
        return true;
    }

    /// <summary>附体明确要求时允许提前打开。即使有人想喝也不倒掉没有实收的一盏。</summary>
    internal static bool Taste(ActorExtend owner, bool commit)
    {
        if (!GeneralSettings.EnableCultibookSystems || owner?.Base == null || !owner.HasCultisys<Xian>() ||
            owner.Base.isFighting() || !OpportunityWorld.Station(owner.Base, out _, out _) ||
            CultivateMethods.Active(owner)?.Course is not ArtCourse { Tradition: TableArt table } art ||
            ArtCourse.Read(owner, art.Key) is not { } page) return false;
        var item = Find(owner, art.Key);
        return !item.IsNull && table.Serve(owner, page, item, true, commit);
    }

    /// <summary>旧食先清理，封坛先看年份。领取时以实际恢复值记账，开封和冷却随实物走。</summary>
    private bool Serve(ActorExtend owner, ArtStudy page, Entity item, bool early, bool commit,
        Building venue = null, long previous = 0)
    {
        if (!Free(item)) return false;
        var dish = item.GetComponent<Serving>();
        double today = Today(owner.Base);
        float factor = recipe.Strength(dish, today);
        if (factor <= 0)
        {
            if (!commit) return true;
            ActorChronicle.Add(owner.Base, "FoodLost", item.Name.value, rank: dish.Left);
            item.DeleteEntity();
            page.Missed++;
            ResultArt.Show(cue.Lost, owner.Base);
            return true;
        }
        if (previous == 0 && today < dish.Next || !early && !dish.Open && today - dish.Made < recipe.Maturity) return false;
        ActorExtend guest = early && Need(owner) > 0 ? owner : WayInsight.Near(owner,
            p => p.Base.hasTrait(Consent.id) && Need(p) > 0 && (venue == null ||
                p.Base.id != previous && p != owner && p.Base.money > 0 && owner.Base.money < 99999 &&
                !p.Base.isInsideSomething() && p.Base.current_tile?.zone?.city == owner.Base.city), Need);
        if (venue == null && guest == null && Need(owner) > 0) guest = owner;
        if (guest == null) return false;
        if (!commit) return true;
        var person = guest.Base;
        item.AddTag<TagOccupied>();
        try
        {
            int before = person.getNutrition();
            if (recipe.Food > 0 && person.needsFood() && before < person.getMaxNutrition())
                person.setNutrition(Math.Min(person.getMaxNutrition(), before + Math.Max(1, (int)(recipe.Food * factor))));
            int fed = Math.Max(0, person.getNutrition() - before);
            float healed = recipe.Heal > 0 ? SpellOperations.Heal(person, recipe.Heal * factor) : 0;
            float mana = guest.HasCultisys<Xian>() ? Math.Min(guest.GetWakanRestoreLimit() - guest.GetCultisys<Xian>().wakan, recipe.Spirit * factor) : 0;
            float gain = mana > 0 ? CombatResourceEffects.RestoreWakan(person, mana) : 0;
            if (fed + healed + gain <= 0) return false;
            if (venue != null)
            {
                person.spendMoney(1);
                owner.Base.addMoney(1);
                venue.data.get("cw.table.served",out int seats,0);
                venue.data.set("cw.table.served",seats+1);
                venue.data.set("cw.table.maker",owner.Base.id);
                venue.data.set("cw.table.dish",item.Name.value);
                if (recipe.Food>0) person.restoreStamina(6);
                page.Sales++;
                if (previous != 0) page.Feasts++;
                ResultArt.Show(PracticeArt.Receipt,owner.Base,person);
            }
            if (!dish.Open) { dish.Open = true; dish.Opened = today; }
            dish.Next = today + 2;
            dish.LastGuest = person.id;
            dish.Left--;
            page.Reviewed++;
            if (guest != owner) page.Effective++;
            page.Benefit += healed; page.Aftercare += fed; page.Last = gain;
            page.Subject = person.getName();
            page.Next = page.Days + 2;
            HistoryFacts.Item(person, item, "Consume");
            if (guest != owner) ActorChronicle.Add(person, "ReceiveTable", item.Name.value, person: owner.Base);
            if (dish.Left == 0) item.DeleteEntity();
            else item.GetComponent<Serving>() = dish;
            ResultArt.Show(cue.Use, person, owner.Base);
            return true;
        }
        finally { if (!item.IsNull) item.RemoveTag<TagOccupied>(); }
    }

    /// <summary>交出正在用的原件，剩余份额、原料、年份和最后一次领取都不变。</summary>
    internal override bool Entrust(ActorExtend owner, ArtCourse course, bool commit)
    {
        var item = Find(owner, course.Key);
        if (item.IsNull || !Free(item) || recipe.Strength(item.GetComponent<Serving>(), Today(owner.Base)) <= 0) return false;
        var pupil = Successor(owner, course, p => Find(p, course.Key).IsNull && ArtCourse.Read(p, course.Key) is { Target: 0 });
        if (pupil == null) return false;
        if (!commit) return true;
        pupil.AddSpecialItem(item);
        ref var dish = ref item.GetComponent<Serving>();
        dish.Previous = owner.Base.id; dish.Passed++;
        HistoryFacts.Item(owner.Base, item, "Give", recipient: pupil.Base);
        ResultArt.Show(course.Gesture.Pass, pupil.Base, owner.Base);
        return true;
    }

    /// <summary>人物志取当前年份与剩余份，不因翻页结算。</summary>
    internal override string Describe(ActorExtend owner, string key)
    {
        var item = Find(owner, key);
        var page = ArtCourse.Read(owner, key);
        var venue = Counter(owner.Base);
        if (venue != null && page != null && page.Target == 0)
        {
            var stock = owner.Base.city.GetExtend().GetItems().FirstOrDefault(e => e.TryGetComponent(out Serving v) &&
                v.Method == key && v.Venue == venue.id);
            if (!stock.IsNull) item = stock;
        }
        if (item.IsNull) return page?.Target > 0 ? string.Format("Cultiway.Table.Work".Localize(), Math.Max(0, page.Due - page.Days)) :
            string.Format((key + ".Need").Localize(), page?.Aftercare ?? 0, page?.Benefit ?? 0, page?.Last ?? 0);
        var dish = item.GetComponent<Serving>();
        double now = Today(owner.Base);
        string state = now >= recipe.Limit(dish) ? "Lost" : dish.Open ? "Open" : now - dish.Made < recipe.Maturity ? "Wait" : "Ready";
        return (dish.Venue > 0 ? "店中 · 售"+page?.Sales+"盏 · 合席"+page?.Feasts+"回 · " : "") +
            string.Format("Cultiway.Table.Stock".Localize(), item.Name.value, dish.MakerName,
            ("Cultiway.Table." + state).Localize(), dish.Left, dish.Portions,
            Math.Max(0, (dish.Open ? dish.Opened : now) - dish.Made), dish.Passed, Math.Max(0, recipe.Limit(dish) - now));
    }
}
