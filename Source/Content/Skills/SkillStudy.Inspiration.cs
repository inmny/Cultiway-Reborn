using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Persistence;
using Cultiway.Core.Semantics;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>一次创作受理时固定的数值倾向；不持有人物、技能实体或图形资源。</summary>
public sealed class StudyInspiration
{
    /// <summary>角色已有资料形成的八维元素倾向。</summary>
    [JsonProperty(Required = Required.Always)]
    public readonly ElementComposition Elements;

    /// <summary>原版实际性格资料中的进攻倾向。</summary>
    [JsonProperty(Required = Required.Always)]
    public readonly float Aggression;

    /// <summary>原版理性及管理倾向形成的控制偏好。</summary>
    [JsonProperty(Required = Required.Always)]
    public readonly float Control;

    /// <summary>固定可保存的创作输入，在读取边界拒绝损坏数值。</summary>
    /// <param name="elements">八维元素相对权重；空倾向允许自由探索。</param>
    /// <param name="aggression">零至一的进攻偏好。</param>
    /// <param name="control">零至一的控制偏好。</param>
    [JsonConstructor]
    public StudyInspiration(ElementComposition elements, float aggression, float control)
    {
        for (int i = 0; i < ElementIndex.Count; i++)
            if (float.IsNaN(elements[i]) || float.IsInfinity(elements[i]) || elements[i] < 0f || elements[i] > 1.001f)
                throw new ArgumentException("创法元素倾向无效", nameof(elements));
        if (!Valid(aggression) || !Valid(control)) throw new ArgumentException("创法性格倾向需要零至一的有限数值");
        Elements = elements;
        Aggression = aggression;
        Control = control;
    }

    private static bool Valid(float value) =>
        !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f && value <= 1f;
}

/// <summary>新构造实际付费开始后的有限使用记录，每次施放只记录一次。</summary>
public struct SkillExperience : IComponent
{
    /// <summary>最近与长期实际使用共同形成的平均元素组成。</summary>
    public ElementComposition Elements;

    /// <summary>用于形成平均值和经验强度的使用数量，最多4096。</summary>
    public int Uses;
}

/// <summary>把既有角色语义和实际使用经历接入共同创作。</summary>
public static partial class SkillStudy
{
    /// <summary>读取已有贡献器合成的灵根、功法、知识、经历与性格。</summary>
    internal static StudyInspiration ReadSpellInspiration(ActorExtend actor)
    {
        if (actor?.Base?.data == null) throw new ArgumentException("缺少真实创造者", nameof(actor));
        SemanticProfile profile = SemanticContributorService.Build(actor);
        var elements = new ElementComposition();
        float total = 0f;
        for (int i = 0; i < ElementIndex.Count; i++)
        {
            float evidence = Mathf.Max(0f,
                profile.GetScore(ElementSemanticProfileService.GetIndexedSemantic(i), SemanticQueryPolicy.Default).Net);
            elements[i] = 2f * (1f - Mathf.Exp(-evidence / 2f));
            total += elements[i];
        }

        if (total > 0f)
            for (int i = 0; i < ElementIndex.Count; i++)
                elements[i] /= total;
        float offensive = Mathf.Max(0f,
            profile.GetScore(SkillSemantics.Role.Offensive, SemanticQueryPolicy.Default).Net);
        float controlEvidence = Mathf.Max(0f,
            profile.GetScore(SkillSemantics.Effect.Control, SemanticQueryPolicy.Default).Net);
        float aggression =
            Mathf.Clamp01(actor.Base.stats["personality_aggression"] + .2f * (1f - Mathf.Exp(-offensive)));
        float control = Mathf.Clamp01(.5f + actor.Base.stats["personality_rationality"] * .5f +
                                      actor.Base.stats["personality_administration"] * .4f - aggression * .2f +
                                      .15f * (1f - Mathf.Exp(-controlEvidence)));
        return new StudyInspiration(elements, aggression, control);
    }

    /// <summary>登记共同语义贡献和使用事实；画像自身按需重建，不复制到人物长期资料。</summary>
    private static void InitializeInspiration()
    {
        SemanticContributorService.Register(new SkillExperienceContributor());
        ModClass.I.WorldSaves.Actors.Register(new SaveSection<ActorExtend, InspirationHistorySave>(
            "ability_use_history", "构造法术使用经历", 1,
            actor => actor.E.TryGetComponent(out SkillExperience state)
                ? new InspirationHistorySave { Uses = state.Uses, Elements = state.Elements }
                : null,
            (actor, data) =>
            {
                if (data.Uses > 0)
                    actor.E.AddComponent(new SkillExperience { Uses = data.Uses, Elements = data.Elements });
            }, data =>
            {
                if (data.Uses < 0 || data.Uses > 4096) throw new InvalidDataException("构造使用数量无效");
                for (int i = 0; i < ElementIndex.Count; i++)
                    if (float.IsNaN(data.Elements[i]) || float.IsInfinity(data.Elements[i]) || data.Elements[i] < 0f ||
                        data.Elements[i] > 1.001f)
                        throw new InvalidDataException("构造使用元素组成无效");
            }));
    }

    /// <summary>实际使用事实的正式保存，不为没有使用记录的人物创建空区段。</summary>
    private sealed class InspirationHistorySave
    {
        /// <summary>平均材料元素组成。</summary>
        public ElementComposition Elements;

        /// <summary>有限使用数量。</summary>
        public int Uses;
    }

    /// <summary>真正开始并支付后的施放才积累经历，不按投射物、命中或显示帧增加。</summary>
    /// <param name="actor">实际付款并施放的人物。</param>
    /// <param name="plan">该次使用的确定构造。</param>
    internal static void RecordInspirationUse(ActorExtend actor, CompiledAbility plan) =>
        RecordSpellUse(actor, PlanElements(plan));

    /// <summary>已实际出手的灵力法术写入共用的有限使用记录。</summary>
    internal static void RecordSpellUse(ActorExtend actor, ElementComposition elements)
    {
        actor.E.TryGetComponent(out SkillExperience state);
        state.Uses = Math.Min(4096, state.Uses + 1);
        for (int i = 0; i < ElementIndex.Count; i++)
            state.Elements[i] += (elements[i] - state.Elements[i]) / state.Uses;
        actor.E.AddComponent(state);
        if (actor.TryGetComponent(out Xian user))
            Knowledge.Inquiry.Observe(actor, user.wakan < actor.Base.stats[BaseStatses.MaxWakan.id] * .2f ?
                Knowledge.Motive.Exhaustion : Knowledge.Motive.Practice);
    }

    /// <summary>不同部位和物态共用计划里的真实材料，不读取显示染色。</summary>
    /// <param name="plan">当前确定计划。</param>
    private static ElementComposition PlanElements(CompiledAbility plan)
    {
        var value = new ElementComposition();
        foreach (string matter in plan.Matters)
        {
            ElementComposition material = ActionSimulation.Composition(matter);
            for (int i = 0; i < ElementIndex.Count; i++) value[i] += Mathf.Max(0f, material[i]);
        }

        value.Normalize();
        return value;
    }

    /// <summary>补充新构造知识、真实构造使用及已有魔法使用记录，不重复实现旧贡献器。</summary>
    private sealed class SkillExperienceContributor : IActorSemanticContributor
    {
        /// <summary>稳定贡献编号。</summary>
        public string Id => "content.skill_experience";

        /// <summary>在既有角色资料之后补充。</summary>
        public int Priority => 650;

        /// <summary>只读取确定的知识和使用事实，不因采样增加熟练或改写资料。</summary>
        /// <param name="actor">实际生灵。</param>
        /// <param name="builder">共同语义资料构建器。</param>
        public void Contribute(ActorExtend actor, SemanticProfileBuilder builder)
        {
            if (ActionLessons.TryKnown(actor, out var known) && known.Ids.Length > 0)
                foreach (string id in known.Ids)
                    if (ActionLessons.Contains(id))
                        ElementSemanticProfileService.Contribute(builder, PlanElements(ActionLessons.PlanFor(id)),
                            1f / known.Ids.Length,
                            SemanticScope.Learned, new SemanticSourceRef(Id, id));
            if (actor.E.TryGetComponent(out SkillExperience history) && history.Uses > 0)
                ElementSemanticProfileService.Contribute(builder, history.Elements,
                    3f * (1f - Mathf.Exp(-history.Uses / 20f)),
                    SemanticScope.Historical, new SemanticSourceRef(Id + ".used"));
            foreach (MagicSpellKnowledgeRelation use in actor.E.GetRelations<MagicSpellKnowledgeRelation>())
                if (use.TotalCastCount > 0 && !use.SkillContainer.IsNull && actor.OwnsLearnedSkill(use.SkillContainer))
                    SkillSemanticCollector.ContributeProfile(use.SkillContainer, builder,
                        3f * (1f - Mathf.Exp(-Mathf.Min(use.TotalCastCount, 4096) / 20f)),
                        SemanticScope.Historical, Id + ".magic_use");
        }
    }
}
