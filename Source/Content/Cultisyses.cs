using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using Cultiway.Core.Progression;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

[Dependency(typeof(BaseStatses), typeof(CoreFormationAtoms))]
public partial class Cultisyses : ExtendLibrary<BaseCultisysAsset, Cultisyses>
{
    private sealed class AcquisitionRule
    {
        public string CultisysId;
        public Func<ActorExtend, bool> TryAcquire;
        /// <summary>只响应物种明确声明的出生授予，普通灵根变化不能触发。</summary>
        public bool BirthOnly;
    }

    private static readonly List<AcquisitionRule> AcquisitionRules = new();

    protected override bool AutoRegisterAssets() => false;

    /// <summary>
    /// 查询生物所属种族可用的修炼体系 id 集合。
    /// 未配置（集合为空）时返回默认 {Xian}，保持向后兼容。
    /// </summary>
    public static HashSet<string> GetAvailableCultisysIds(ActorExtend ae)
    {
        var configured = ae.Base.asset.GetExtend<ActorAssetExtend>().available_cultisys_ids;
        return configured.Count > 0 ? configured : _default_xian;
    }

    /// <summary>地图、人物志和附体采用同一主路，四系均可居首。</summary>
    public static BaseCultisysAsset GetDisplayCultisys(ActorExtend ae) => Ways.Primary(ae);

    /// <summary>检查角色是否拥有任意一个已注册到统一进阶服务的修炼体系。</summary>
    public static bool HasAnyCultisys(ActorExtend actor)
    {
        if (actor == null) return false;
        var registered = ProgressionService.RegisteredCultisyses;
        for (var i = 0; i < registered.Count; i++)
        {
            if (registered[i].IsOwnedBy(actor)) return true;
        }
        return false;
    }

    /// <summary>
    /// 注册一个修炼体系的幂等准入规则。同一体系再次注册时替换规则但保留执行顺序。
    /// 规则必须自行检查角色是否已拥有该体系，并在成功接入后返回 true。
    /// </summary>
    /// <param name="cultisysId">体系编号。</param>
    /// <param name="tryAcquire">该体系既有的入门动作。</param>
    /// <param name="birthOnly">是否仅供指定天赋的物种初生时调用。</param>
    public static void RegisterAcquisitionRule(string cultisysId, Func<ActorExtend, bool> tryAcquire,
        bool birthOnly = false)
    {
        if (string.IsNullOrEmpty(cultisysId)) throw new ArgumentException("修炼体系 ID 不能为空。", nameof(cultisysId));
        if (tryAcquire == null) throw new ArgumentNullException(nameof(tryAcquire));

        for (var i = 0; i < AcquisitionRules.Count; i++)
        {
            if (AcquisitionRules[i].CultisysId != cultisysId) continue;
            AcquisitionRules[i].TryAcquire = tryAcquire;
            AcquisitionRules[i].BirthOnly = birthOnly;
            return;
        }
        AcquisitionRules.Add(new AcquisitionRule { CultisysId = cultisysId, TryAcquire = tryAcquire, BirthOnly = birthOnly });
    }

    /// <summary>
    /// 按注册顺序重新检查角色能够接入但尚未拥有的全部修炼体系。
    /// 用于角色初生，以及后续获得灵根等会改变体系准入结果的场景。
    /// </summary>
    public static bool RecheckAvailableCultisyses(ActorExtend actor)
    {
        if (actor?.Base == null || !ProgressionService.CanPractice(actor)) return false;
        // 复查能补上未曾入门的灵根，不能用换身后的候选给已有修为的人再开一门。
        if (actor.Base.asset.GetExtend<ActorAssetExtend>().birth_cultisys_id != null && HasAnyCultisys(actor))
            return false;
        var changed = false;
        foreach (var rule in AcquisitionRules)
            if (!rule.BirthOnly) changed |= rule.TryAcquire(actor);
        return changed;
    }

    /// <summary>物种只指定初生候选。已有修为、换身和读档均不重授，也不改写主路。</summary>
    /// <param name="actor">刚生成的生灵。</param>
    private static void InitializeTraining(ActorExtend actor)
    {
        var initial = actor.Base.asset.GetExtend<ActorAssetExtend>().birth_cultisys_id;
        if (initial == null)
        {
            RecheckAvailableCultisyses(actor);
            return;
        }

        if (HasAnyCultisys(actor) || !ProgressionService.CanPractice(actor)) return;
        foreach (var rule in AcquisitionRules)
        {
            if (rule.CultisysId != initial) continue;
            rule.TryAcquire(actor);
            return;
        }
    }

    protected override void OnInit()
    {
        InitXian();
        InitMagic();
        InitKnight();
        InitYao();
        Ways.Initialize();
        ActorExtend.RegisterActionOnNewCreature(InitializeTraining);
        ProgressionLifecycle.RegisterCommitted(Crafting.PlantEvolution.Breakthrough);
        ProgressionLifecycle.RegisterCommitted(ActorChronicle.OnProgression);
        ProgressionLifecycle.RegisterCommitted(Fortune.OnAdvance);
        ProgressionLifecycle.RegisterCommitted(BreakthroughVisualTrigger.OnProgressionCommitted);
    }

    public override void OnReload()
    {
        LoadStatsForXian();
        LoadStatsForMagic();
        LoadStatsForKnight();
    }
}
