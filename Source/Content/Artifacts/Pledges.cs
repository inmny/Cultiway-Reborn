using System;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Chronicles;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Artifacts;

/// <summary>寄念只记在实物上。亲授和死后遗念共用供养、驾驭、应招和释放。</summary>
internal static class Pledges
{
    /// <summary>待回生期间只留故人确实学过的一招，不保留人物对象。</summary>
    internal sealed class Memory
    {
        /// <summary>原主的永久编号。</summary>
        public long Source;
        /// <summary>原主称谓、实有术式和发起申请的书版。</summary>
        public string Name, Spell, Edition;
        /// <summary>故人生前的神识。</summary>
        public float Resistance;
    }

    /// <summary>取个人已学且可一次付清的原术，先护身再还击。</summary>
    private static Memory Remember(ActorExtend source, CultibookAsset book)
    {
        var port = StoredSpell.Known(source).OrderByDescending(p => p.Recipe.WornProtection)
            .ThenBy(p => p.Spell.Cost).ThenBy(p => p.Spell.Id, StringComparer.Ordinal).FirstOrDefault();
        return port == null ? null : new Memory
        {
            Source = source.Base.id, Name = source.Base.getName(), Spell = port.Spell.Id,
            Edition = book.id, Resistance = DivineSenseBudgetService.Resolve(source).TotalLoadCapacity
        };
    }

    /// <summary>先找已运转的空器。不可用的器身、托管人物和没有真实余量的驾驭者不能受托。</summary>
    private static Entity Vessel(ActorExtend owner)
    {
        if (!owner.TryGetComponent(out ArtifactLoadoutState load) ||
            load.used_threads >= DivineSenseBudgetService.Resolve(owner).AvailableArtifactThreads) return default;
        foreach (var item in owner.GetOperatingArtifacts())
            if ((!item.TryGetComponent(out SpellPledge old) || old.Uses == 0) &&
                owner.E.TryGetRelation<InventoryRelation, Entity>(item, out _)) return item;
        return default;
    }

    /// <summary>确有亲授进益才可护徒。一次传授只送一招，师父当面付清。</summary>
    internal static void Teach(ActorExtend teacher, ActorExtend student)
    {
        if (!GeneralSettings.EnableCultibookSystems || !student.HasCultisys<Xian>() ||
            !FormationSpace.Together(teacher.Base, student.Base, out _, out var from, out var to) ||
            Vector2.Distance(from, to) > 4 || !ManualTraining.TryFlow(teacher, out _, out var flow) ||
            flow.Teaching == null) return;
        var item = Vessel(student);
        if (!item.IsNull) Bind(teacher, student, item, Remember(teacher, flow.Teaching), PledgeRight.Teach);
    }

    /// <summary>只申请亡者的术念。遗体另由原有拆取规则处理。</summary>
    internal static Memory Prepare(ActorExtend source, ActorExtend taker)
    {
        if (!GeneralSettings.EnableCultibookSystems || !taker.HasEquippedArtifacts() ||
            !ManualTraining.TryFlow(taker, out _, out var flow) || flow.Capture == null ||
            !Core.Skills.Effects.SkillTargetRelationResolver.HasHostileRelation(taker.Base, source.Base) ||
            Vessel(taker).IsNull || source.HasComponent<ArtifactSummon>() || source.HasComponent<ArtifactSpiritAvatar>())
            return null;
        return Remember(source, flow.Capture);
    }

    /// <summary>回生已经放弃，按实际在场、仍在运转的原版和神识对抗决定能否拘念。</summary>
    internal static void Capture(ActorExtend owner, Memory echo)
    {
        if (!GeneralSettings.EnableCultibookSystems || !ManualTraining.TryFlow(owner, out _, out var flow) ||
            flow.Capture?.id != echo.Edition || DivineSenseBudgetService.Resolve(owner).TotalLoadCapacity < echo.Resistance)
            return;
        var item = Vessel(owner);
        if (!item.IsNull) Bind(owner, owner, item, echo, PledgeRight.Capture);
    }

    /// <summary>整招预付后随实物保存。强拘可借两次，第二次怨念加深。</summary>
    private static void Bind(ActorExtend payer, ActorExtend owner, Entity item, Memory echo, PledgeRight right)
    {
        if (echo == null || string.IsNullOrEmpty(echo.Spell) || !SpellV4Catalog.TryGet(echo.Spell, out var spell) ||
            !StoredSpell.Accepts(SpellPort.For(spell))) return;
        var pledge = new SpellPledge
        {
            Source = echo.Source, Name = echo.Name, Spell = echo.Spell, Edition = echo.Edition,
            Beneficiary = owner.Base.id, Holder = owner.Base.id, Price = spell.Cost, Right = right,
            Resistance = echo.Resistance, Uses = right == PledgeRight.Teach ? 1 : 2
        };
        if (!pledge.Valid() || !WakanResourceService.TrySpend(payer, pledge.Price * pledge.Uses)) return;
        item.AddComponent(pledge);
        ArtifactLoadoutPlanner.Refresh(owner, false, 0);
        Record(owner, pledge, right == PledgeRight.Teach ? "Entrust" : "BindEcho");
        Ways.Witness(payer,Libraries.Manager.CultibookLibrary.get(echo.Edition));
        ResultArt.Show(PracticeArt.Attach, owner.Base, payer.Base);
    }

    /// <summary>物件交接时原持有人失去权限，受益人不变。托管和读档不算易主。</summary>
    internal static void Receive(ActorExtend owner, Entity item)
    {
        if (!item.TryGetComponent(out SpellPledge pledge) || pledge.Uses == 0 || pledge.Holder == owner.Base.id) return;
        pledge.Holder = owner.Base.id;
        pledge.Transfers++;
        item.GetComponent<SpellPledge>() = pledge;
        Record(owner, pledge, pledge.Allows(pledge.Holder) ? "TakeEcho" : "SilentEcho");
    }

    /// <summary>山门只借已实际供奉的原物。沿用供奉上限，离殿、离宗或进洞天即失联。</summary>
    internal static Entity Nearby(ActorExtend owner)
    {
        var sect = owner.sect;
        if (sect == null || sect.isRekt() || ModClass.I.SubWorldManager.IsAway(owner.Base) ||
            sect.Treasures.SaveEntity.IsNull || sect.Treasures.SaveEntity.GetRelations<ArtifactSectInstallationRelation>().Length == 0 ||
            ArtifactSectService.ResolveInstallationBuilding(sect) is not { } hall ||
            Vector2.Distance(owner.Base.current_position, hall.current_position) > 4) return default;
        using ListPool<ArtifactSectService.SectAbilityCandidate> items = new();
        int count = ArtifactSectService.CollectActiveAbilities(sect, items);
        for (int i = 0; i < count; i++)
        {
            var item = items[i].artifact;
            if (item.TryGetComponent(out SpellPledge pledge) && pledge.Right == PledgeRight.Teach &&
                pledge.Beneficiary == owner.Base.id && pledge.Uses > 0) return item;
        }
        return default;
    }

    /// <summary>同一受击只交付所预约的那一约。施法未受理时原约与供养均保留。</summary>
    internal static void Borrow(ActorExtend owner, Entity item, Actor attacker, SpellPledge requested, bool installed)
    {
        if (!Ready(owner, item, out var pledge, installed) || !pledge.Equals(requested)) return;
        if (Revolt(owner, pledge)) { Finish(owner, item, pledge, true); return; }
        if (StoredSpell.Release(owner.Base, attacker, pledge.Spell, pledge.Price, OutletMotion.Orbit, reaction: true))
            Finish(owner, item, pledge, false);
    }

    /// <summary>所有已付维持费的器阵都可借同一份术念拓宽一轮法域。只有阵势受理后才消耗。</summary>
    internal static bool Support(ActorExtend owner, Entity item, out SpellPledge pledge)
    {
        if (!Ready(owner, item, out pledge)) return false;
        if (!Revolt(owner, pledge)) return true;
        Finish(owner, item, pledge, true);
        return false;
    }

    /// <summary>现场再次核对器主、有效调度、当地定神进度与原术资格。</summary>
    internal static bool Ready(ActorExtend owner, Entity item, out SpellPledge pledge, bool installed = false)
    {
        pledge = default;
        if (!item.IsAvailable() || !item.TryGetComponent(out pledge) || pledge.Uses == 0 || !owner.Base.isAlive() ||
            PracticeShares.Read(owner) is { Unsettled: > 0 } ||
            !SpellV4Catalog.TryGet(pledge.Spell, out var spell) || spell.Cost > pledge.Price ||
            !StoredSpell.Accepts(SpellPort.For(spell))) return false;
        int used = owner.TryGetComponent(out ArtifactLoadoutState load) ? load.used_threads : 0;
        int capacity = DivineSenseBudgetService.Resolve(owner).AvailableArtifactThreads;
        // 随身器已随调度锁住一份神识。供奉器只在实际借术时要求受益人还有余力。
        if (installed) return used < capacity && Nearby(owner) == item;
        return used <= capacity && pledge.Allows(owner.Base.id) &&
            owner.E.TryGetRelation<InventoryRelation, Entity>(item, out _) &&
            owner.TryGetArtifactEquipRelation(item, out var link) &&
            link.state is ArtifactControlState.Operating or ArtifactControlState.Overloaded;
    }

    /// <summary>拘来的旧念每多驱使一次或换手一次，抗拒增加一半。自愿者不反噬。</summary>
    private static bool Revolt(ActorExtend owner, SpellPledge pledge) => pledge.Right == PledgeRight.Capture &&
        DivineSenseBudgetService.Resolve(owner).TotalLoadCapacity <
        Math.Max(1, pledge.Resistance) * (1 + .5f * (pledge.Transfers + 2 - pledge.Uses));

    /// <summary>耗尽即送归，反噬则毁掉剩余供养并积杂。原器保留最后一次结果供查阅。</summary>
    internal static void Finish(ActorExtend owner, Entity item, SpellPledge pledge, bool recoil)
    {
        pledge.Uses = recoil ? 0 : pledge.Uses - 1;
        pledge.Recoiled = recoil;
        item.GetComponent<SpellPledge>() = pledge;
        var reserve = PracticeShares.Read(owner) ?? new PracticeReserve { Day = PracticeShares.Today(owner) };
        if (recoil) reserve.Burden = Math.Min(100, reserve.Burden + 30);
        else reserve.Unsettled = 2;
        owner.GetOrAddComponent<PracticeReserve>() = reserve;
        if (pledge.Uses == 0 && owner.IsArtifactEquipped(item)) ArtifactLoadoutPlanner.Refresh(owner, false, 0);
        Record(owner, pledge, recoil ? "EchoRecoil" : pledge.Uses == 0 ? "EchoReleased" : "EchoBorrowed");
        ResultArt.Show(recoil ? PracticeArt.Recoil : PracticeArt.Summon, owner.Base);
    }

    /// <summary>沿用原有装备表，只看当前确实承担的寄念。</summary>
    internal static int Occupied(ActorExtend owner)
    {
        if (!owner.HasComponent<ArtifactLoadoutState>()) return 0;
        int count = 0;
        var links = owner.E.GetRelations<EquippedArtifactRelation>();
        for (int i = 0; i < links.Length; i++)
            if (links[i].state is ArtifactControlState.Operating or ArtifactControlState.Overloaded &&
                links[i].artifact.TryGetComponent(out SpellPledge pledge) && pledge.Allows(owner.Base.id)) count++;
        return count;
    }

    /// <summary>按原主与当事人的永久号串起这道约定。读取历史不重放扣款。</summary>
    private static void Record(ActorExtend owner, SpellPledge pledge, string kind)
    {
        if (!WorldChronicle.CanWrite(owner.Base)) return;
        var parties = WorldChronicle.Context(owner.Base);
        parties.Add(new Witness(WorldChronicle.Person(pledge.Source), pledge.Name, "source"));
        WorldChronicle.Book.Append(new Fact(WorldChronicle.Stamp(owner.Base), kind, parties.ToArray(),
            pledge.Name, pledge.Uses, $"pledge/{pledge.Source}/{pledge.Beneficiary}/{pledge.Spell}", reason: pledge.Spell));
    }
}
