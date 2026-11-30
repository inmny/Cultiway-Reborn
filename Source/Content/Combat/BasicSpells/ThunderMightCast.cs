using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>短暂聚势，给本人或阵位选中的友军加上普通攻击伤害倍率。</summary>
/// <param name="order">正式受理后的施放请求。</param>
/// <param name="appearance">电弧的大小与增长时长。</param>
/// <param name="transferTo">由正式阵位选中的受术者。</param>
internal sealed class ThunderMightCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    Actor transferTo = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThunderMight", "artifact_atoms/thunder_pattern",
        Cost, 0f, 0f, target => new ThunderMightCast(target), ActiveAbilityTargetMode.Self)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        Ready = CanStart,
        AiWeight = static (_, _) => 5,
        Role = BasicSpellRole.Support,
        Pattern = new("#A5B9FF")
        {
            Power = true,
            Release = GatherTime,
            Effect = GatherTime,
            VisualScale = true,
            VisualGrowth = true,
            TransferReach = TransferRange,
            CanTransfer = CanTransfer,
            Create = (input, aim, _, look, _) => new ThunderMightCast(aim, look,
                aim.Object is Actor recipient && recipient != input.Source ? recipient : null),
            Results = [SpellResultKind.GroundContact, SpellResultKind.Arrived],
        },
    };

    /// <summary>基础法术登记使用的编号和灵力消耗。</summary>
    internal const string AbilityId = "basic.thunder_might";
    internal const float Cost = 5f;

    /// <summary>转施的最大距离，以地图格为单位。</summary>
    internal const float TransferRange = 11f;

    /// <summary>普通攻击伤害倍率加成与状态持续的世界秒数。</summary>
    internal const float DamageBonus = .15f, Duration = 1.8f;

    /// <summary>聚势、成功收势、空收的世界秒数。</summary>
    internal const float GatherTime = .16f, ReleaseTime = .17f, EmptyTime = .09f;

    /// <summary>聚势期间稳站和前移的位移界限，以地图格为单位。</summary>
    internal const float BraceDistance = .06f, AdvanceDistance = .35f;

    /// <summary>本次经过的时间、实际结算时点及状态是否成功加入。</summary>
    private float time, resolvedAt = -1f;
    private bool applied;

    /// <summary>当前受术者，普通雷励读取施术者本人。</summary>
    private Actor Recipient => transferTo ?? Source;

    /// <summary>聚势起点与过程中离起点的最大距离，用来区分站定与前移。</summary>
    private Vector2 gatherFoot;
    private float farthestStep;
    private bool lostFooting;
    private Vector2 releaseFoot;
    private bool releaseFlip;
    private ThunderMightDrawing drawing;

    /// <summary>本人已有战意祝福时，保留其强度和剩余时间。</summary>
    /// <param name="actor">准备施法的人物。</param>
    internal static bool CanStart(Actor actor) => !CombatStatusEffects.HasStatus(actor, StatusEffects.BattleBlessing);

    /// <summary>同一份战意仅能传给仍在范围内且未受祝福的友军。</summary>
    /// <param name="caster">发出雷励的人。</param>
    /// <param name="actor">拟接过战意的人。</param>
    /// <param name="aim">带有世界许可的施放请求。</param>
    private static bool CanTransfer(Actor caster, Actor actor, ActiveAbilityTarget aim) =>
        actor != null && actor != caster && actor.isAlive() && actor.current_tile != null &&
        SkillTargetRelationResolver.IsFriendly(caster, actor) &&
        (actor.current_position - caster.current_position).sqrMagnitude <= TransferRange * TransferRange &&
        aim.WorldScope?.Allows(AbilityId, actor.current_tile) != false && CanStart(actor);

    /// <summary>在原版人物两侧起势，人物仍由原版绘制。</summary>
    /// <param name="input">共用入口确认的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        gatherFoot = Recipient.current_position;
        lostFooting = !HasFooting(Recipient);
        drawing = Own(new ThunderMightDrawing(Root, appearance));
        Note("雷励聚势", EffectEventKind.Preparing);
        Draw(0f);
    }

    /// <summary>聚势到点结算一次，按结果收势，由共用状态继续计时。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (transferTo != null && !transferTo.isAlive())
        {
            Cancel();
            return;
        }
        if (resolvedAt < 0f)
        {
            farthestStep = Mathf.Max(farthestStep, Vector2.Distance(gatherFoot, Recipient.current_position));
            lostFooting |= !HasFooting(Recipient);
            if ((transferTo != null && !CanTransfer(Source, transferTo, order)) ||
                (order.WorldScope is { } scope &&
                (!scope.IsValid() || Source.current_tile == null || !scope.Allows(AbilityId, Source.current_tile))))
            {
                Note("雷励中止", EffectEventKind.Interrupted);
                Cancel();
                return;
            }

            if (time >= GatherTime)
            {
                resolvedAt = time;
                ApplyBattleBlessing();
            }
        }

        float after = resolvedAt < 0f ? 0f : time - resolvedAt;
        float recovery = appearance.Target > 1f ? ThunderMightDrawing.CrownReleaseTime : ReleaseTime;
        if (!applied) recovery = EmptyTime;
        if (resolvedAt >= 0f && after >= recovery)
        {
            Note("雷励收势", EffectEventKind.Completed);
            Complete();
            return;
        }

        Draw(after);
    }

    /// <summary>重新检查同类状态，成功后记下实际脚位并提交生效记录。</summary>
    private void ApplyBattleBlessing()
    {
        if (!CanStart(Recipient))
        {
            Note("雷励保留原战意", EffectEventKind.WorldResult);
            return;
        }

        var blessing = StatusEffects.BattleBlessing;
        float bonus = DamageBonus * order.RuntimeData.ResolveEffectScale();
        applied = GiveMight(Source, Recipient, bonus);
        if (!applied)
        {
            Note("雷励未生效", EffectEventKind.WorldResult);
            return;
        }

        releaseFoot = Recipient.current_position;
        releaseFlip = Recipient.flip;
        Note("雷励生效", EffectEventKind.WorldResult, CombatStatusEffects.GetStatusRemaining(Recipient, blessing));
        Note("雷励普攻加成", EffectEventKind.WorldResult, bonus);
        ReportFootwork();
    }

    internal static bool GiveMight(Actor source, Actor receiver, float bonus) =>
        CombatStatusEffects.ApplyStrongestStatus(receiver, StatusEffects.BattleBlessing, Duration, bonus,
            source, new BaseStats { [S.multiplier_damage] = bonus });

    private void Draw(float after) => drawing.Draw(SpatialActorPose.Foot(Recipient),
        Recipient.move_jump_offset + Recipient.shake_offset, Recipient.flip, SpatialActorPose.Height(Recipient), releaseFoot,
        releaseFlip, time, resolvedAt < 0f ? -1f : after, applied);

    /// <summary>确认当下是人物自己踩在干地上。</summary>
    internal static bool HasFooting(Actor receiver) =>
        !receiver.isInAir() && !receiver.isFlying() && !receiver.under_forces &&
        receiver.position_height <= .0001f && receiver.current_tile?.Type.ground == true &&
        !receiver.isAffectedByLiquid();

    /// <summary>只在战意真正生效后，从站定的脚点或实际步向接出后续。</summary>
    private void ReportFootwork()
    {
        if (lostFooting) return;

        Vector2 step = releaseFoot - gatherFoot;
        if (step.sqrMagnitude >= AdvanceDistance * AdvanceDistance)
        {
            Vector2 direction = step.normalized;
            Report("雷励进步", releaseFoot, time, direction, Recipient.id,
                kind: EffectEventKind.WorldResult, strength: step.magnitude, height: Recipient.position_height);
            ReportResult(SpellResultKind.Arrived, releaseFoot, direction, Recipient.id, step.magnitude);
        }
        else if (farthestStep <= BraceDistance)
        {
            Note("雷励立足", EffectEventKind.WorldResult);
            ReportResult(SpellResultKind.GroundContact, releaseFoot, releaseFlip ? Vector2.right : Vector2.left, Recipient.id);
        }
    }

    /// <summary>用实际脚位、人物编号与世界时钟记录本次动作。</summary>
    /// <param name="phase">录制事件名称。</param>
    /// <param name="kind">事件阶段。</param>
    /// <param name="value">实际状态剩余秒数或已经写入的普攻加成。</param>
    private void Note(string phase, EffectEventKind kind, float? value = null) =>
        Report(phase, Recipient.current_position, time, Vector2.zero, Recipient.id,
            kind: kind, strength: value, height: Recipient.position_height);
}
