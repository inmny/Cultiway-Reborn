using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Core;
using Cultiway.Core.Progression;
using Cultiway.Utils.Extension;
using UnityEngine;
using NeoModLoader.api.attributes;

namespace Cultiway.Content.YaoBeasts;

/// <summary>
///     凡兽启灵的唯一入口。启灵积累只由真实事件产生；
///     满足条件后按固定顺序建立妖修体系、身体总表与血脉表达。
/// </summary>
public static class YaoAwakeningService
{
    private static bool hooksRegistered;

    /// <summary>出生和零积累旧档共用物种资格。只读预览不补建组件。</summary>
    internal static bool HasAffinity(Actor animal) =>
        animal?.asset != null && System.Array.IndexOf(YaoSetting.AwakeningSpeciesIds, animal.asset.id) >= 0;

    /// <summary>注册启灵积累的全局钩子；只允许模块初始化调用一次。</summary>
    public static void Initialize()
    {
        if (hooksRegistered) return;
        hooksRegistered = true;

        // 新生物：允许启灵的物种才记录启灵积累。
        ActorExtend.RegisterActionOnNewCreature(actor =>
        {
            if (actor.Base == null || actor.HasComponent<YaoAwakeningPotential>()) return;
            if (!HasAffinity(actor.Base) || actor.HasCultisys<Yao>()) return;
            actor.AddComponent(new YaoAwakeningPotential());
        });

        // 真实捕食：击杀一次加一大截总分。
        ActorExtend.RegisterActionOnKill((self, _, _) =>
        {
            if (!self.TryGetComponent(out YaoAwakeningPotential potential)) return;
            potential.TotalScore += YaoSetting.HuntScoreGain;
            self.E.GetComponent<YaoAwakeningPotential>() = potential;
        });

        // 真实濒死幸存：重伤脱离后积累生存分，并有冷却防止连续刷分。
        ActorExtend.RegisterActionOnDamageResolved((self, _, _, _, _) =>
        {
            if (!self.TryGetComponent(out YaoAwakeningPotential potential)) return;
            if (self.Base.isRekt() || self.Base.getHealthRatio() > 0.2f) return;
            if (YaoTime.Now < potential.NextSurvivalEligibleAt) return;
            potential.TotalScore += YaoSetting.SurvivalScoreGain;
            potential.NextSurvivalEligibleAt = YaoTime.Now + YaoSetting.SurvivalScoreCooldown;
            self.E.GetComponent<YaoAwakeningPotential>() = potential;
        });
    }

    /// <summary>
    ///     按所在地块的灵气浓度积累启灵总分；由低频系统定期调用，不要求地块存在灵脉。
    /// </summary>
    [Hotfixable]
    public static void AccrueExposure(ActorExtend actor, ref YaoAwakeningPotential potential)
    {
        WorldTile tile = actor.Base.current_tile;
        if (tile?.data == null) return;

        float clean = WorldWakanService.GetClean(tile);
        if (clean <= 0f || WorldWakanService.MaximumValue <= 0f) return;

        float ratio = Mathf.Clamp01(clean / WorldWakanService.MaximumValue);
        potential.TotalScore += ratio * YaoSetting.ExposureMaxGainPerEvaluation * Testing.SimulationLab.Rate("growth", actor.Base);
    }

    /// <summary>判断启灵总分是否达标；只读，不修改角色。</summary>
    public static bool MeetsAwakeningThresholds(ActorExtend actor, ref YaoAwakeningPotential potential)
    {
        return potential.TotalScore >= YaoSetting.AwakeningMinScore && CanAwaken(actor);
    }

    /// <summary>普通启灵只接纳未入其他体系且没有独占修法的个体。承血同修另由契约授业。</summary>
    /// <param name="actor">准备建立真身的个体。</param>
    private static bool CanAwaken(ActorExtend actor) => actor?.Base != null && !actor.Base.isRekt() &&
        ProgressionService.CanPractice(actor) && !actor.HasComponent<YaoBody>() && !Cultisyses.HasAnyCultisys(actor);

    /// <summary>自然启灵须达到门槛并拥有本族模板。</summary>
    /// <param name="actor">积累足够的生灵。</param>
    public static bool TryAwaken(ActorExtend actor)
    {
        if (actor == null || actor.E.IsNull || !actor.E.TryGetComponent(out YaoAwakeningPotential potential) ||
            !MeetsAwakeningThresholds(actor, ref potential)) return false;
        if (!Awaken(actor, adapted: false, announce: true)) return false;
        Testing.SimulationLab.Active?.Session.Record("yao.awakened", actor.Base.id);
        return true;
    }

    /// <summary>启灵雨允许按现有物种适配真身。</summary>
    /// <param name="actor">受雨的生灵。</param>
    public static bool TryAwakenByRain(ActorExtend actor) =>
        CanAwaken(actor) && Awaken(actor, adapted: true, announce: true);

    /// <summary>天生妖兽沿用启灵流程，出生不计作后天启灵机缘。</summary>
    /// <param name="actor">初生个体。</param>
    internal static bool TryAwakenAtBirth(ActorExtend actor) =>
        CanAwaken(actor) && Awaken(actor, adapted: true, announce: false);

    /// <summary>先建立真身，再写入境界、血脉和实际发生的启灵事件。</summary>
    /// <param name="actor">已通过准入的个体。</param>
    /// <param name="adapted">是否允许适配未单列的物种。</param>
    /// <param name="announce">是否为后天启灵。</param>
    private static bool Awaken(ActorExtend actor, bool adapted, bool announce)
    {
        string species = actor.Base.asset.id;
        bool created = adapted
            ? YaoContent.YaoSpeciesTemplates.TryCreateAdaptedTrueForm(species, actor)
            : YaoContent.YaoSpeciesTemplates.TryCreateTrueForm(species, actor);
        if (!created)
        {
            if (actor.HasComponent<YaoBody>()) actor.E.RemoveComponent<YaoBody>();
            ModClass.LogError($"启灵：物种 {species} 建立真身失败");
            return false;
        }

        actor.NewCultisys(Cultisyses.Yao);
        YaoBloodlineService.Awaken(actor);
        if (actor.HasComponent<YaoAwakeningPotential>()) actor.E.RemoveComponent<YaoAwakeningPotential>();
        if (announce)
        {
            YaoWorldLog.Awakened(actor, species);
            OpportunityWorld.Current.Awakening(actor);
        }
        return true;
    }
}
