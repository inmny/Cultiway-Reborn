using System;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Artifacts.ActiveAbilities;
using Cultiway.Content.Behaviours;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Crafting;

/// <summary>随原件行走的器谱。物主以背包关系为准。只记首铸、最近一次补缀和交接，人数再多也不追加名单。</summary>
public struct Heirloom : IComponent
{
    public string Method, Origin, MakerName, LastHand;
    public long Maker, Smith, From;
    public int Uses, Wear, Mended, Passed;
    public float Guard;
    internal const int Life = 6;
    public readonly int Depth => Math.Min(4, Uses / 3);
}

/// <summary>一门手艺只配器形、用法和起手式。实物仍是原来的法宝或装置，温养消耗的是附加灵纹。</summary>
internal sealed class CraftTradition(Func<ArtifactShapeAsset> mold, bool mobile, bool needsSpell,
    PracticeArt.Hand cue, CraftTradition.Apply use, CraftTradition.Supply stockRule = null) : ArtPractice
{
    internal override ActorTrait Consent => ActorTraits.Artisan;
    internal delegate float Apply(ActorExtend owner, Entity item, int strength, bool commit);

    /// <summary>从成材或原料按需取料。转换中的物件仍在背包，不能直接当成品用。</summary>
    internal delegate Entity Supply(ActorExtend owner, bool prepare, out bool ready);

    private Entity Select(ActorExtend owner, bool prepare, out bool ready)
    {
        if (stockRule != null) return stockRule(owner, prepare, out ready);
        var item = InscribedDevices.Stock(owner);
        if (item.IsNull) item = prepare ? InscribedDevices.PrepareSupply(owner, false) : owner.GetItems().FirstOrDefault(InscribedDevices.Suitable);
        ready = !item.IsNull && item.GetComponent<MaterialLot>().Form == "Tempered";
        return item;
    }

    /// <summary>优先用布，其次纱，再次纤维。抽丝织布各走一次工坊，损耗和母批由原工坊记录。</summary>
    internal static Entity Textile(ActorExtend owner, bool prepare, out bool ready)
    {
        ready = false;
        Entity thread = default, fibre = default;
        foreach (var item in owner.GetItems())
        {
            if (!MaterialWorkshop.Available(item) || !Free(item) || !item.TryGetComponent(out MaterialLot lot) ||
                string.IsNullOrEmpty(lot.Batch)) continue;
            if (lot.Form == "Cloth" && lot.Supports(MaterialStructure.Cloth, 16)) { ready = true; return item; }
            if (thread.IsNull && lot.Form == "Thread" && lot.Supports(MaterialStructure.Thread, 18)) thread = item;
            if (fibre.IsNull && lot.Form == "Whole" && lot.Supports(MaterialStructure.Fibre, 21)) fibre = item;
        }
        var input = thread.IsNull ? fibre : thread;
        if (!prepare || input.IsNull) return input;
        return MaterialWorkshop.TryProcess(owner.Base, input, thread.IsNull ? "Thread" : "Cloth", out var result) ? result : default;
    }

    /// <summary>下一道仍须另外实练，不能用同一张回执连做几道。</summary>
    private bool Prepare(ActorExtend owner, ArtStudy note)
    {
        if (Select(owner, true, out _).IsNull) return false;
        note.Next = note.Days + 3;
        ResultArt.Show(cue.Study, owner.Base);
        return true;
    }

    private static Entity Find(ActorExtend owner, string key) => owner.GetItems().FirstOrDefault(i =>
        !i.IsNull && i.TryGetComponent(out Heirloom record) && record.Method == key);

    internal override string Describe(ActorExtend owner, string key)
    {
        var item = Find(owner, key);
        if (item.IsNull)
        {
            var page = ArtCourse.Read(owner, key);
            return page?.Target > 0 ? string.Format("Cultiway.Art.Blank".Localize(), Math.Max(0, page.Due - page.Days)) + (key + ".Need").Localize()
                : (key + ".Need").Localize();
        }
        var book = item.GetComponent<Heirloom>();
        var title = string.Format((key + ".Piece").Localize(), item.Name.value, book.Guard);
        return string.Format("Cultiway.Art.Heirloom".Localize(), title, book.MakerName, book.Depth, book.Uses,
            Heirloom.Life - book.Wear, book.Mended, book.Passed, book.LastHand ?? "—");
    }

    /// <summary>只封本人已会且可预付的术。装置须能装载，不能借技能名称猜用途。</summary>
    private static Entity Spell(ActorExtend owner, bool mounted, float reserve)
    {
        float left = owner.GetCultisys<Xian>().wakan - reserve;
        foreach (var skill in owner.GetLearnedSkillsInOrder())
            if (BehCraftTalisman.CanEngrave(owner, skill, left) && (!mounted ||
                SpellPort.For(ConsumableSpellSnapshot.Recipe(skill, false)).Mounted)) return skill;
        return default;
    }

    private static bool Free(Entity item) => item.IsAvailable() && !item.HasComponent<SectTreasureLoan>() &&
        !Autonomy.SupplyOrders.Reserved(item) && !item.HasComponent<DeviceAttachment>();

    /// <summary>先定料，待本人实练足日再核对批次。未取料时不锁背包，不隔界在主图落阵。</summary>
    internal bool Work(ActorExtend owner, ArtStudy note, int rank, bool commit)
    {
        var actor = owner.Base;
        if (CraftSessionService.HasActiveCraft(actor) || CultivateMethods.Active(owner)?.Course is not ArtCourse art ||
            art.Tradition != this || mold == null && ModClass.I.SubWorldManager.IsAway(actor)) return false;
        var item = Find(owner, art.Key);
        if (!item.IsNull)
        {
            if (commit && note.Target > 0) { note.Clear(); note.Missed++; }
            if (!Free(item)) return false;
            return Tend(owner, note, item, rank, commit);
        }
        if (note.Target == 0)
        {
            var blank = Select(owner, commit, out bool ready);
            if (blank.IsNull) return false;
            if (!commit) return true;
            if (!ready)
            {
                note.Next = note.Days + 3;
                ResultArt.Show(cue.Study, actor);
                return true;
            }
            note.Target = actor.id;
            note.Batch = blank.GetComponent<MaterialLot>().Batch;
            note.Due = note.Days + Workload.Days(actor, blank.GetComponent<ItemLevel>(), 0, true, 0);
            note.Begun++;
            ResultArt.Show(cue.Study, actor);
            return true;
        }
        var stock = Select(owner, false, out bool finished);
        if (!finished || stock.IsNull || stock.GetComponent<MaterialLot>().Batch != note.Batch)
        {
            if (commit) { note.Clear(); note.Missed++; }
            return false;
        }
        const float cost = 4;
        if (owner.GetCultisys<Xian>().wakan < cost || mold == null && !GroundCoverageV4.OpenGround(actor.current_tile)) return false;
        var skill = needsSpell ? Spell(owner, mold == null, cost) : default;
        if (needsSpell && skill.IsNull) return false;
        if (!commit) return true;
        using var payment = WakanResourceService.BeginAbility(owner, cost);
        if (payment == null) return false;
        if (mold != null)
        {
            if (!CraftSessionService.TryForge(actor, new[] { stock }, 0, mold(), null, out item, out _)) return false;
            BehCraftArtifact.Work(actor, item);
            if (!item.IsAvailable() || !item.HasComponent<Artifact>()) return false;
        }
        else
        {
            BehCraftTalisman.Engrave(actor, skill, true, out item);
            if (item.IsNull) return false;
            // 落地失败仍是已经实付的普通符，不重复刻同一批。
            if (!InscribedDevices.Place(owner, item, stock, mobile))
            {
                // 不能回滚到封符之前的余额，否则会留下免费的预付符。
                payment.Commit();
                note.Paid += cost;
                note.Clear();
                note.Missed++;
                return false;
            }
        }
        payment.Commit();
        item.AddComponent(new Heirloom { Method = art.Key, Origin = note.Batch, Maker = actor.id, MakerName = actor.getName() });
        // 作为器心的符沿用器物寿限，普通单次符的寿限不变。
        if (mold == null && item.HasComponent<AliveTimeLimit>())
        {
            ref var limit = ref item.GetComponent<AliveTimeLimit>();
            limit.value = Math.Max(limit.value, 300 * TimeScales.SecPerYear);
        }
        note.Completed++; note.Paid += cost; note.Clear();
        ResultArt.Show(cue, actor);
        return true;
    }

    /// <summary>先修实损，再展开，再温养。一次只办一事。没有收益就不扣气也不计养成。</summary>
    private bool Tend(ActorExtend owner, ArtStudy note, Entity item, int rank, bool commit)
    {
        var book = item.GetComponent<Heirloom>();
        bool device = item.TryGetComponent(out InscribedDevice d);
        if (device && (d.Autonomous || d.Owner != 0 && d.Owner != owner.Base.id)) return false;
        bool broken = device && (d.DamageIndex >= 0 || d.Mobile && d.Health <= 0);
        bool repair = broken || book.Wear >= Heirloom.Life;
        if (!repair && device && d.Owner == 0)
            return GroundCoverageV4.OpenGround(owner.Base.current_tile) && (!commit || InscribedDevices.Place(owner, item, default, d.Mobile));
        int power = 1 + Math.Min(book.Depth, rank);
        float cost = repair ? 3 : 6;
        if (owner.GetCultisys<Xian>().wakan < cost) return false;
        if (repair)
        {
            if (Select(owner, false, out bool ready).IsNull) return false;
            if (!ready && stockRule != null) return !commit || Prepare(owner, note);
        }
        if (!commit) return repair || use(owner, item, power, false) > 0;
        using var pay = WakanResourceService.BeginAbility(owner, cost);
        if (pay == null) return false;
        if (repair)
        {
            var stock = Select(owner, true, out bool complete);
            if (!complete || stock.IsNull) return false;
            if (broken)
            {
                InscribedDevices.Recall(item);
                if (!InscribedDevices.Repair(owner, item, stock)) return false;
            }
            else stock.DeleteEntity();
            ref var fixedUp = ref item.GetComponent<Heirloom>();
            fixedUp.Smith = owner.Base.id; fixedUp.LastHand = owner.Base.getName();
            fixedUp.Mended++; fixedUp.Wear = 0;
            note.Effective++;
            if (!broken) HistoryFacts.Item(owner.Base, item, "Repair");
        }
        else
        {
            float effect = use(owner, item, power, true);
            if (!(effect > 0)) return false;
            ref var grown = ref item.GetComponent<Heirloom>();
            grown.Wear++; grown.Uses++;
            note.Last = effect; note.Benefit += effect; note.Reviewed++;
        }
        pay.Commit(); note.Paid += cost;
        note.Next = note.Days + Math.Max(3, 9 - rank);
        ResultArt.Show(repair ? cue.Repair : cue.Use, owner.Base);
        return true;
    }

    /// <summary>开灵后养的是器灵本身，随正式法宝参与斗法。</summary>
    internal static float Temper(ActorExtend owner, Entity item, int strength, bool commit)
    {
        if (!item.TryGetComponent(out ArtifactSpiritState spirit) || spirit.level >= 100) return 0;
        if (!commit) return 1;
        if (!spirit.awakened) ArtifactSpiritService.Awaken(item);
        ArtifactSpiritService.AddExperience(item, strength * 3, .02f * strength);
        return strength * 3;
    }

    /// <summary>朱印为母，子符仍须预付，身边留一张备用就停笔。</summary>
    internal static float Print(ActorExtend owner, Entity item, int strength, bool commit)
    {
        if (owner.GetItems().Any(i => i.HasComponent<Talisman>() && !i.HasComponent<InscribedDevice>())) return 0;
        var skill = Spell(owner, false, commit ? 0 : 6);
        if (skill.IsNull) return 0;
        if (!commit) return 1;
        BehCraftTalisman.Engrave(owner.Base, skill, true, out var paper);
        if (paper.IsNull) return 0;
        ref var seal = ref paper.GetComponent<Talisman>();
        seal.Strength *= 1 + .06f * strength;
        return 1;
    }

    /// <summary>人供阵眼，入土的灵气可被旁人汲走。离开阵眼后不能隔山供养。</summary>
    internal static float ReturnFlow(ActorExtend owner, Entity item, int strength, bool commit)
    {
        var root = item.GetComponent<InscribedDevice>().Nodes[0];
        var pos = owner.Base.current_tile;
        int id = WorldWakanService.GetTileId(root.x, root.y);
        if (id < 0 || WorldWakanService.GetClean(id) >= WorldWakanService.MaximumValue || Math.Abs(root.x - pos.x) + Math.Abs(root.y - pos.y) > 5 || !GroundCoverageV4.OpenGround(World.world.GetTile(root.x, root.y))) return 0;
        return commit ? WorldWakanService.AddClean(id, strength) : strength;
    }

    /// <summary>机心中预存替身之力，须有活傀近身才能替主挡灾。</summary>
    internal static float Wind(ActorExtend owner, Entity item, int strength, bool commit)
    {
        if (!Close(owner, item)) return 0;
        ref var book = ref item.GetComponent<Heirloom>();
        float gain = Math.Min(36 - book.Guard, 2 + strength);
        if (commit && gain > 0) book.Guard += gain;
        return gain;
    }

    /// <summary>只有实际装备、未外放的护身法器可织入护命线。随同一件实物交接。</summary>
    private static bool Worn(ActorExtend owner, Entity item) => item.HasComponent<Artifact>() &&
        owner.IsArtifactEquipped(item) && !item.HasComponent<ArtifactDeployment>() &&
        !item.HasComponent<ArtifactIndependentMotion>() && Free(item);

    internal static float Stitch(ActorExtend owner, Entity item, int strength, bool commit)
    {
        if (!Worn(owner, item)) return 0;
        ref var book = ref item.GetComponent<Heirloom>();
        float actual = Math.Min(48 - book.Guard, 3 + strength);
        if (commit && actual > 0) book.Guard += actual;
        return actual;
    }

    private static bool Close(ActorExtend owner, Entity item) =>
        item.TryGetComponent(out InscribedDevice d) && d.Owner == owner.Base.id && d.Mobile && !d.Broken(0) &&
        InscribedDevices.Carrier(item, d.Carrier) is { } body && body.isAlive() &&
        (body.current_position - owner.Base.current_position).sqrMagnitude <= 36;

    internal static void Intercept(ActorExtend owner, BaseSimObject source, ElementComposition composition, AttackType kind, ref float damage)
    {
        if (damage < 2 || DamageResolutionContext.IsReaction || kind is AttackType.Divine or AttackType.Age or AttackType.Metamorphosis ||
            !owner.TryGetComponent(out CultivationPracticeState page) || page.Arts == null) return;
        foreach (var item in owner.GetItems())
        {
            if (!item.TryGetComponent(out Heirloom record) || record.Guard < 1 ||
                !(Worn(owner, item) || !ModClass.I.SubWorldManager.IsAway(owner.Base) && Close(owner, item))) continue;
            float stop = Math.Min(record.Guard, (float)Math.Floor(damage * .5f));
            item.GetComponent<Heirloom>().Guard -= stop;
            damage -= stop;
            ResultArt.Show(PracticeArt.Protected, owner.Base);
            return;
        }
    }

    /// <summary>传给同界近处愿意承接的同道。禁止转交本命、在役附属物与已有同器的对象。</summary>
    internal override bool Entrust(ActorExtend owner, ArtCourse art, bool commit)
    {
        var item = Find(owner, art.Key);
        if (item.IsNull || !Free(item) || item.HasComponent<ArtifactDeployment>() ||
            item.HasComponent<ArtifactIndependentMotion>() || Skills.ConstructedInventoryInputs.IsBorrowed(item) ||
            item.TryGetComponent(out ArtifactAttunement link) && link.life_bound ||
            item.TryGetComponent(out InscribedDevice d) && (d.Autonomous || d.Fittings?.Any(i => !i.IsNull) == true)) return false;
        var pupil = Successor(owner, art, p => Find(p, art.Key).IsNull);
        if (pupil == null) return false;
        if (!commit) return true;
        InscribedDevices.Recall(item);
        if (owner.IsArtifactEquipped(item) && !owner.UnequipArtifact(item, true)) return false;
        pupil.AddSpecialItem(item);
        ref var record = ref item.GetComponent<Heirloom>();
        record.From = owner.Base.id; record.Passed++;
        if (item.HasComponent<Artifact>()) pupil.EquipArtifact(item);
        HistoryFacts.Item(owner.Base, item, "Give", recipient: pupil.Base);
        ResultArt.Show(art.Gesture.Pass, pupil.Base, owner.Base);
        return true;
    }
}
