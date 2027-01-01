using Cultiway.Content.Components;
using Cultiway.Content.CreatureCompositions.Services;
using Cultiway.Core;
using Cultiway.Core.Progression;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.YaoBeasts;

/// <summary>化形劫的挑战阶段：检验妖丹、灵智和身体重构。</summary>
public sealed class YaoHumanTransformationStage : IProgressionStage
{
    /// <summary>化形劫进行期间保持挑战在运行状态。</summary>
    public ProgressionGateResult Evaluate(ProgressionStageContext context)
    {
        if (!context.Actor.E.TryGetComponent(out Yao yao)) return ProgressionGateResult.Blocked("yao.not_yao");
        if (!string.IsNullOrEmpty(yao.CorePreparationPatternId))
            return ProgressionGateResult.Blocked("yao.core_preparing");

        // 化形劫沿袭天劫流程：给妖兽挂上过程组件并按波次结算。
        return YaoTribulationService.Evaluate(context.Actor);
    }

    /// <summary>开始化形劫。</summary>
    public void Start(ProgressionStageContext context)
    {
        YaoHumanFormService.TryStartTransformation(context.Actor);
    }
}

/// <summary>化形与人形方案的服务入口。</summary>
public static class YaoHumanFormService
{
    /// <summary>人形固定形态编号。</summary>
    public const string HumanMorphId = "yao.human.base";

    /// <summary>人形身体结构编号。</summary>
    public const string HumanBodyPlanId = "yao.human";

    private static readonly System.Collections.Generic.Dictionary<long, bool> transformationSucceeded = new();

    /// <summary>开始化形劫：化形劫沿用凝丹天劫的运行流程。</summary>
    public static bool TryStartTransformation(ActorExtend actor)
    {
        if (!YaoTribulationService.CanStart(actor)) return false;
        ref Yao yao = ref actor.GetCultisys<Yao>();
        if (!string.IsNullOrEmpty(yao.CorePreparationPatternId)) return false;
        if (!actor.E.TryGetComponent(out YaoCore core) || core.Cracks > 0 || core.Quality < 40f) return false;

        // 化形劫不消耗凝丹资源，直接以妖丹稳定度对峙劫伤。
        YaoTribulationService.Begin(actor, 3, 120f);
        return true;
    }

    /// <summary>化形劫成功：建立人形方案、写入身体总表并切换活动形态。</summary>
    public static void CommitHumanForm(ActorExtend actor, ref Yao yao)
    {
        if (!actor.E.TryGetComponent(out YaoBody body)) return;
        if (body.TryGetForm(YaoFormIds.HumanForm, out _)) return;
        if (!body.TryGetActiveForm(out YaoFormRecord trueForm)) return;

        // 人形的总强度不能超过真身、境界和转换规则允许的上限：
        // 人形只保留兼容器官，属性由共用身体重新整理得出。
        var humanForm = new YaoFormRecord
        {
            FormId = YaoFormIds.HumanForm,
            Kind = YaoFormKind.HumanForm,
            BodyPlanId = HumanBodyPlanId,
            MorphId = HumanMorphId,
            Organs = RetainCompatibleOrgans(trueForm),
            RequiredRealm = 4,
            Cooldown = 60f,
        };

        if (humanForm.Organs.Length==0) return;
        var forms = new YaoFormRecord[body.Forms.Length + 1];
        body.Forms.CopyTo(forms, 0);
        forms[^1] = humanForm;
        body.Forms = forms;
        actor.E.GetComponent<YaoBody>() = body;

        // 化形成功只代表获得人形，不会自动加入城市、文化、宗门或人类文明。
        YaoFormPlanService.TrySwitchForm(actor, YaoFormIds.HumanForm);
        YaoWorldLog.HumanTransformation(actor);
    }

    /// <summary>人形保留兼容器官：按共用身体定义判断兼容性，不兼容的自然休眠。</summary>
    internal static YaoOrganRecord[] RetainCompatibleOrgans(YaoFormRecord trueForm)
    {
        var retained = new System.Collections.Generic.List<YaoOrganRecord>();
        var choices = new System.Collections.Generic.List<YaoOrganRecord>();
        var bodyPlan = Libraries.Manager.CreatureBodyPlanLibrary.get(HumanBodyPlanId);
        var morph = Libraries.Manager.CreatureMorphLibrary.get(HumanMorphId);
        if (bodyPlan == null || morph == null) return System.Array.Empty<YaoOrganRecord>();
        foreach (var organ in trueForm.Organs)
        {
            if (organ.SlotId is YaoContent.Slots.Limbs or YaoContent.Slots.Tail) continue;
            var asset = Libraries.Manager.CreatureOrganLibrary.get(organ.OrganId);
            if (asset != null && MatchesTags(asset.AllowedBodyPlanTags, bodyPlan.Tags) &&
                MatchesTags(asset.AllowedMorphTags, morph.Tags)) choices.Add(organ);
        }

        bool Fits()
        {
            var probe = new YaoFormRecord { FormId = YaoFormIds.HumanForm, Kind = YaoFormKind.HumanForm,
                MorphId = HumanMorphId, BodyPlanId = HumanBodyPlanId, Organs = retained.ToArray() };
            return CreaturePhenotypeCompiler.TryGetOrCompile(YaoFormPlanService.CreatePlan(probe), out _);
        }

        // 先组成拥有全部必需位置的最小身体，再逐件试排。不能把一只眼或一片鳞当成整具真身。
        bool Foundation(int index)
        {
            if (index == bodyPlan.SlotIds.Length) return Fits();
            string slot = bodyPlan.SlotIds[index];
            if (Libraries.Manager.CreatureBodySlotLibrary.get(slot)?.Required != true) return Foundation(index+1);
            foreach (var part in choices)
            {
                if (part.SlotId != slot) continue;
                for (int rank=part.Rank;rank>=1;rank--)
                {
                    var seed=part;seed.Rank=rank;
                    retained.Add(seed);
                    if (Foundation(index+1)) return true;
                    retained.RemoveAt(retained.Count-1);
                }
            }
            return false;
        }
        if (!Foundation(0)) return System.Array.Empty<YaoOrganRecord>();
        foreach (var organ in choices)
        {
            if (retained.Exists(o=>o.SlotId==organ.SlotId && o.OrganId==organ.OrganId)) continue;
            retained.Add(organ);
            if (!Fits()) retained.RemoveAt(retained.Count-1);
        }
        return retained.ToArray();
    }

    private static bool MatchesTags(string[] allowedTags, string[] actualTags)
    {
        if (allowedTags == null || allowedTags.Length == 0) return true;
        if (actualTags == null || actualTags.Length == 0) return false;
        foreach (string allowed in allowedTags)
        {
            foreach (string actual in actualTags)
            {
                if (string.Equals(allowed, actual, System.StringComparison.Ordinal)) return true;
            }
        }

        return false;
    }

    /// <summary>清理世界时丢弃化形成败记录。</summary>
    public static void ClearWorldState()
    {
        transformationSucceeded.Clear();
    }
}
