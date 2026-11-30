using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短暂聚风为自己加速，转施阵位可以把疾行递给身边友军。</summary>
/// <param name="order">正式受理后的自身施放请求。</param>
/// <param name="appearance">施放画面的大小与生长时长。</param>
/// <param name="transferTo">由友军转施阵位选中的受术者。</param>
internal sealed class TailwindCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    Actor transferTo = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.Tailwind", "skills/haste_blessing",
        4f, 0f, 0f, target => new TailwindCast(target), ActiveAbilityTargetMode.Self)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        Ready = caster => !(CombatStatusEffects.GetStatusRemaining(caster, StatusEffects.HasteBlessing) > 0f),
        AiWeight = static (_, _) => 5,
        Role = BasicSpellRole.Support,
        Pattern = new("#A9DACC")
        {
            Power = true,
            Release = GatherTime,
            Effect = GatherTime,
            Results = [SpellResultKind.Arrived],
            VisualScale = true,
            VisualGrowth = true,
            TransferReach = TransferReach,
            CanTransfer = CanReceiveWind,
            Create = (_, aim, _, look, _) => new TailwindCast(aim, look, aim.Object as Actor),
        },
    };

    /// <summary>由基础法术入口登记的编号。</summary>
    internal const string AbilityId = "basic.tailwind";

    /// <summary>本术转施友军的最大地块距离。</summary>
    internal const float TransferReach = 8f;

    /// <summary>聚风、成功收势和空收的时长，单位为世界秒。</summary>
    internal const float GatherTime = .10f, ReleaseTime = .24f, EmptyTime = .09f;

    /// <summary>疾行的世界秒数及单项移动速度倍率加成。</summary>
    internal const float HasteTime = 2f, MoveBonus = .20f;

    /// <summary>停步后旧风尾最多留下的世界秒数。</summary>
    internal const float StepMemory = .12f;

    /// <summary>疾行生效后实际走出这段距离，才允许从新的脚点接出下一招。</summary>
    internal const float FollowupStep = .25f;

    /// <summary>接续在脚风收完后仍可等一小段时间，让实际步伐赶上。</summary>
    internal const float FollowupWindow = .85f;

    /// <summary>最近一次实际脚点、步向和已走的距离，供起落的风痕使用。</summary>
    private Vector2 previousFoot, stepDirection;
    private float stepAt = -1f, stepDistance;

    /// <summary>最近一次绘制的时间、实际结算的时间及结算结果。</summary>
    private float time, resolvedAt = -1f;
    private bool applied;

    /// <summary>疾行起点，以及本次是否已经报告迈步到位。</summary>
    private Vector2 hasteFoot;
    private bool reportedStep;

    /// <summary>顺风真正作用的人物。基础施放仍以施术者自己为目标。</summary>
    private Actor recipient;
    private TailwindDrawing drawing;
    private Vector2 grandOrigin, grandForward;

    /// <summary>只能递给射程内、仍未获得疾行的友军。</summary>
    /// <param name="caster">施术者。</param>
    /// <param name="actor">拟接风的友军。</param>
    /// <param name="aim">本次施放的地图许可。</param>
    private static bool CanReceiveWind(Actor caster, Actor actor, ActiveAbilityTarget aim) =>
        actor != null && actor != caster && actor.isAlive() && actor.current_tile != null &&
        SkillTargetRelationResolver.IsFriendly(caster, actor) &&
        (actor.current_position - caster.current_position).sqrMagnitude <= TransferReach * TransferReach &&
        aim.WorldScope?.Allows(AbilityId, actor.current_tile) != false &&
        !CombatStatusEffects.HasStatus(actor, StatusEffects.HasteBlessing);

    /// <summary>先从原版脚位起风，人物继续由原版控制。</summary>
    /// <param name="input">上游确认的自身施放请求。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        recipient = transferTo ?? Source;
        previousFoot = recipient.current_position;
        drawing = Own(new TailwindDrawing(Root, appearance, SpatialActorPose.Height(recipient), recipient.flip));
        Note("顺风起势", EffectEventKind.Preparing);
        DrawWind(0f);
    }

    /// <summary>先读真实步向，到点结算一次，再按结果收尽画层。</summary>
    /// <param name="elapsed">从本次施放开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (!recipient.isAlive())
        {
            Cancel();
            return;
        }
        Vector2 lastFoot = previousFoot;
        ReadStep();
        float after = elapsed - resolvedAt;
        if (applied && ObservesResults && !reportedStep && after <= FollowupWindow)
            ReportHasteStep(lastFoot);
        if (resolvedAt < 0f)
        {
            if (order.WorldScope is { } scope &&
                (!scope.IsValid() || recipient.current_tile == null || !scope.Allows(AbilityId, recipient.current_tile)))
            {
                Note("顺风中止", EffectEventKind.Interrupted);
                Cancel();
                return;
            }

            if (elapsed >= GatherTime)
            {
                resolvedAt = elapsed;
                ApplyHaste();
                after = 0f;
            }
        }

        float showTime = drawing.HasGrandWake ? TailwindDrawing.GrandWakeTime : ReleaseTime;
        bool awaitingStep = applied && ObservesResults && !reportedStep && after < FollowupWindow;
        if (resolvedAt >= 0f && after >= (applied ? showTime : EmptyTime) && !awaitingStep)
        {
            Note("顺风收势", EffectEventKind.Completed);
            Complete();
            return;
        }

        DrawWind(resolvedAt < 0f ? 0f : after);
        if (applied && drawing.HasGrandWake) DrawGrandWake(after);
    }

    /// <summary>记录实际行进的方向；停步和急转后让旧风尾缩短。</summary>
    private void ReadStep() =>
        ReadStep(recipient, time, ref previousFoot, ref stepDirection, ref stepAt, ref stepDistance);

    internal static void ReadStep(Actor actor, float time, ref Vector2 previousFoot, ref Vector2 stepDirection,
        ref float stepAt, ref float stepDistance)
    {
        Vector2 foot = actor.current_position;
        Vector2 step = foot - previousFoot;
        previousFoot = foot;
        if (step.sqrMagnitude < .000001f || actor.under_forces) return;

        Vector2 direction = step.normalized;
        if (time - stepAt >= StepMemory || Vector2.Dot(stepDirection, direction) < .5f)
            stepDistance = 0f;
        stepDistance = Mathf.Min(1.6f, stepDistance + step.magnitude);
        stepDirection = direction;
        stepAt = time;
    }

    /// <summary>保留已有疾行；成功时只提交一份移动速度加成。</summary>
    private void ApplyHaste()
    {
        var blessing = StatusEffects.HasteBlessing;
        if (CombatStatusEffects.HasStatus(recipient, blessing) ||
            recipient != Source && !CanReceiveWind(Source, recipient, order))
        {
            Note("顺风已有疾行", EffectEventKind.WorldResult);
            return;
        }

        float bonus = MoveBonus * order.RuntimeData.ResolveEffectScale();
        Entity status = GiveHaste(Source, recipient, bonus);
        if (status.IsNull)
        {
            Note("顺风未生效", EffectEventKind.WorldResult);
            return;
        }

        applied = true;
        hasteFoot = recipient.current_position;
        Note("顺风疾行", EffectEventKind.WorldResult, status.GetComponent<AliveTimeLimit>().value);
        Note("顺风移速加成", EffectEventKind.WorldResult, status.GetComponent<StatusPotency>().Value);
    }

    internal static Entity GiveHaste(Actor caster, Actor recipient, float bonus)
    {
        Entity status = CombatStatusEffects.ApplyContactStatus(recipient, StatusEffects.HasteBlessing, HasteTime,
            caster, caster.GetExtend().GetPowerLevel(), ConstructionStatusApplication.Refresh,
            new BaseStats { [S.multiplier_speed] = bonus });
        if (!status.IsNull) status.GetComponent<StatusPotency>().Value = bonus;
        return status;
    }

    private void DrawWind(float after) => drawing.DrawWind(SpatialActorPose.Foot(recipient), time, after, applied,
        stepDirection, time - stepAt, stepDistance);

    private void DrawGrandWake(float after)
    {
        if (grandForward == Vector2.zero)
        {
            grandOrigin = recipient.current_position;
            grandForward = recipient == Source ? Vector2.zero : (grandOrigin - (Vector2)Source.current_position).normalized;
            if (grandForward == Vector2.zero)
                grandForward = time - stepAt < StepMemory ? stepDirection : Vector2.right * (recipient.flip ? 1f : -1f);
            Report("顺风风脊翻开", grandOrigin, time, grandForward, recipient.id, kind: EffectEventKind.Active);
        }
        drawing.DrawGrandWake(grandOrigin, grandForward, after);
    }

    /// <summary>只从仍在疾行且由自己走到的真实脚点接续，停步和受外力时不发后招。</summary>
    /// <param name="lastFoot">上一拍的脚点，用来确认当前确实还在迈步。</param>
    private void ReportHasteStep(Vector2 lastFoot)
    {
        if (recipient.under_forces || recipient.isInAir())
        {
            hasteFoot = previousFoot;
            return;
        }
        Vector2 delta = previousFoot - lastFoot;
        float distance = Vector2.Distance(previousFoot, hasteFoot);
        if (recipient.current_tile == null || delta.sqrMagnitude < .000001f ||
            distance < FollowupStep ||
            order.WorldScope is { } scope && (!scope.IsValid() || !scope.Allows(AbilityId, recipient.current_tile)) ||
            !CombatStatusEffects.HasStatus(recipient, StatusEffects.HasteBlessing)) return;

        reportedStep = true;
        Note("顺风疾行到位", EffectEventKind.WorldResult, distance);
        ReportResult(SpellResultKind.Arrived, previousFoot, delta.normalized, recipient.id, distance,
            height: recipient.position_height);
    }

    /// <summary>在实际脚位记录施放和结算，疾行成功时附上实际时长与移速加成。</summary>
    /// <param name="phase">事件名称。</param>
    /// <param name="kind">事件类别。</param>
    /// <param name="value">实际持续的世界秒数或移速加成。</param>
    private void Note(string phase, EffectEventKind kind, float? value = null) =>
        Report(phase, recipient.current_position, time, time - stepAt < StepMemory ? stepDirection : Vector2.zero,
            recipient.id, kind: kind, strength: value, height: recipient.position_height);
}
