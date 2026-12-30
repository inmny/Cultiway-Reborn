using System;
using System.Collections.Generic;
using System.IO;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>同一实伤按原有控制框架实际给出的位移分支。</summary>
internal enum StageCondition { Always, Lifted, Grounded, Pushed, GuardHeld, GuardBroken }

/// <summary>从一次真实事件引出的后续术，引用成品就能继续深入。</summary>
internal sealed class SpellStage
{
    /// <summary>登记的基础术或成品。世界存档仅收集公开字段，三项共同决定阶段身份。</summary>
    public string Spell;
    /// <summary>等待的单一事件。</summary>
    public SpellEventKind On;
    /// <summary>真实命中或格挡满足的附加条件。</summary>
    public StageCondition Condition;

    /// <summary>判定受力使用战技接招相同的有效量。</summary>
    internal bool Matches(SpellEvent result)
    {
        if (On == SpellEventKind.Damage && !SpellDamageGate.IsDamage(result)) return false;
        return Condition switch
        {
            StageCondition.Lifted => result.AppliedVelocity.z > .04f,
            StageCondition.Grounded => result.AppliedVelocity.z <= .04f,
            StageCondition.Pushed => ((Vector2)result.AppliedVelocity).sqrMagnitude > .01f,
            StageCondition.GuardHeld => result.GuardHeld == true,
            StageCondition.GuardBroken => result.GuardHeld == false,
            _ => true
        };
    }
    /// <summary>首发和重复之间的等待，单位为毫秒。</summary>
    public int Delay = 0, Interval = 0;
    /// <summary>指定能发动本段的成员序号，负一表示任意实际提供该结果的成员。</summary>
    public int Member = -1;
    /// <summary>整批结束后最低参与数，零表示逐次响应。</summary>
    public int Gather = 0;
    /// <summary>同一组可响应的事件数和每次响应的份数。</summary>
    public int Limit = 1, Repeat = 1;

    /// <summary>派生新术时保留原参数。</summary>
    internal SpellStage Copy() => (SpellStage)MemberwiseClone();
}

internal static partial class SpellV4Catalog
{
    /// <summary>仅在登记时解释阶段，分支共用原术时钟、支付和世界许可。</summary>
    internal static SpellRecipe CompileStages(SpellV4Design design, SpellRecipe recipe, ref float cost)
    {
        if (!CanReference(design)) throw new InvalidDataException("阶段引用缺失、过深或重复引用自身");
        var available = design.IsKnight ? recipe.ExternalResults : FormationEvents(design, recipe);
        var added = new List<EffectRule>();
        var seen = new HashSet<(string, SpellEventKind, int, StageCondition, int)>();
        foreach (var stage in design.Stages)
        {
            if (stage.Limit is < 1 or > 32 || stage.Repeat is < 1 or > 12 || stage.Delay is < 0 or > 5000 ||
                stage.Interval is < 0 or > 3000 || stage.Repeat > 1 && stage.Interval < 80 ||
                stage.Delay + (stage.Repeat - 1) * stage.Interval > 8000 || (available & stage.On) == 0 ||
                (uint)stage.Condition > (uint)StageCondition.GuardBroken ||
                stage.Condition is StageCondition.Lifted or StageCondition.Grounded or StageCondition.Pushed &&
                    (!design.IsKnight || stage.On != SpellEventKind.Damage) ||
                stage.Condition is StageCondition.GuardHeld or StageCondition.GuardBroken && stage.On != SpellEventKind.Blocked ||
                stage.Member < -1 || stage.Member >= 0 && (design.Companions == null || stage.Member > design.Companions.Length) ||
                !seen.Add((stage.Spell, stage.On, stage.Delay, stage.Condition, stage.Member)) || !TryGet(stage.Spell, out var next))
                throw new InvalidDataException("无法按指定节拍或事件发动下一阶段");
            var child = RecipeFor(stage.Spell);
            CheckResource(recipe, child);
            SpellV4Follow link;
            if (stage.Gather != 0)
            {
                if (stage.Gather < 2 || stage.Gather > recipe.Count || stage.Limit != 1 || stage.Repeat != 1 ||
                    stage.On is not (SpellEventKind.Damage or SpellEventKind.Ground or SpellEventKind.Arrived) ||
                    child.Count != 1 || !AllowsSlots(next) || child.Shape is IWorldSpellBody || !UsesSlot(child))
                    throw new InvalidDataException("汇聚需要多个独立触点和可在落点布置的单体");
                link = SpellV4Follow.AtGround(stage.Spell, stage.On);
            }
            else if (stage.On is SpellEventKind.Released or SpellEventKind.Expired or SpellEventKind.Travelled)
            {
                if (next.TargetMode != ActiveAbilityTargetMode.Point || next.PrepareTarget != null || next.PrepareWithAim ||
                    child.Shape is IWorldSpellBody or IWorldSpellResolvedAim || child.Source?.Kind == SpellSourceKind.Imprint ||
                    child.Arrangement?.GroundPattern == SpellGroundPattern.HitSites)
                    throw new InvalidDataException("这一阶段需要明确的点位作用");
                bool parallel = stage.On == SpellEventKind.Released;
                link = new SpellV4Follow { Spell = stage.Spell, On = stage.On, Origin = FollowPoint.Result,
                    Aim = parallel ? FollowPoint.ParentAim : FollowPoint.Result, Direction = FollowDirection.ToAim };
            }
            else if (AllowsSlots(next) && UsesSlot(child) && child.Shape is IWorldSpellContactFollow &&
                     stage.On is SpellEventKind.Damage or SpellEventKind.Arrived or SpellEventKind.Ground or SpellEventKind.Blocked)
                link = SpellV4Follow.AtGround(stage.Spell, stage.On);
            else link = ResultFollow(stage.Spell, stage.On);
            if (stage.On == SpellEventKind.Travelled && design.IsKnight)
                throw new InvalidDataException("沿途分支需要实际移动的法体或身法");
            if (link == null || OwnsMotion(next, child) &&
                (stage.Repeat > 1 || stage.Limit > 1 || design.Stages.Length > 1 || design.Follow != null))
                throw new InvalidDataException("当前作用无法交接给这一阶段");
            var rule = new EffectRule(stage.On, Run, cooldown: stage.On == SpellEventKind.Travelled ? .16f : 0f,
                matches: stage.Matches,
                decorations: SpellV4Decorations.ForFollow(child))
                { AtGround = link.Aim == FollowPoint.Ground, StageLimit = stage.Gather == 0 ? stage.Limit : 0, StageBatches = stage.Repeat, Continuation = child,
                    UsesFormationGround = stage.Gather > 0, GatherMinimum = stage.Gather };
            added.Add(rule);
            recipe.HasEffectPayment |= child.HasEffectPayment;
            cost += next.Cost * stage.Repeat * stage.Limit;

            void Run(SpellEffectContext context)
            {
                for (int i = 0; i < stage.Repeat; i++)
                {
                    float delay = (stage.Delay + i * stage.Interval) * .001f;
                    if (delay > 0f) context.Delay(delay, Start);
                    else Start(context);
                }
            }
            void Start(SpellEffectContext context)
            {
                SpellRecipe payload = child;
                if (stage.Gather > 0)
                {
                    payload = child.Copy();
                    payload.Gathering = context.GroundHits();
                    float scale = Mathf.Min(3.6f, Mathf.Sqrt(payload.Gathering.Count));
                    // 有效阵位贡献面积，和后招自身的聚势一起分摊，避免整组重复相乘。
                    payload.Concentration = SpellScale.Combine(payload.Concentration, scale);
                    payload.Windup = Mathf.Max(.48f, payload.Windup);
                    payload.UpfrontCost *= scale;
                    payload.EffectCost *= scale;
                }
                link.TryCast(context, payload, next, null, payOnSchedule: true);
            }
        }
        var compiled = RecipeComposer.ComposeGroup(recipe, available, new SpellAffix { AddEffects = added });
        EstimateParts(compiled);
        return compiled;
    }

    // 逐笔实伤的目标数只在实战中可知，按每份一次估算；最终上限仍由施放实例检查。
    private static int EstimateParts(SpellRecipe recipe)
    {
        int parts = recipe.Count;
        foreach (var rule in recipe.Effects)
        {
            if (rule.Continuation == null) continue;
            int times = rule.StageLimit > 0 ? rule.StageLimit : rule.GatherMinimum > 0 ||
                rule.Repeat == SpellRepeat.OncePerCast && rule.DamageFrequency is SpellDamageFrequency.Legacy or SpellDamageFrequency.First
                    ? 1 : recipe.Count;
            parts += times * rule.StageBatches * EstimateParts(rule.Continuation);
            if (parts > SpellRunner.MaxParts) throw new InvalidDataException("重复和分支展开超出施放容量");
        }
        return parts;
    }
}
