using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>贴低送风，到友方的实际脚边只解除仍然生效的减速。</summary>
internal sealed partial class LoosenWindCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LoosenWind", "skills/purification_wave",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#a3d8c8")
        {
            Release = GatherTime,
            Effect = GatherTime + TravelTime,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Arrived],
            Create = (input, target, _, look, _) => Create(input, target, look),
        },
    };

    /// <summary>公共施放表和实录使用的编号。</summary>
    internal const string AbilityId = "basic.loosen_wind";

    /// <summary>一次受理消耗的灵力与可选目标的最大地面距离。</summary>
    internal const float Cost = 3f, Range = 3.25f;

    /// <summary>起风、飞行、解缓收势与空收各用的世界秒数。</summary>
    internal const float GatherTime = .10f, TravelTime = .24f, LoosenTime = .43f, EmptyTime = .13f,
        GrandRecovery = .86f;

    /// <summary>巨相的大小和增长时间，只用于作画。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>普通风带与巨相各自的解缓收势时长。</summary>
    private float RecoveryTime => appearance.Target > 1f ? GrandRecovery : LoosenTime;
    private LoosenWindDrawing drawing;

    /// <summary>原始点选请求和目标身份，用于抵达前检查。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;

    /// <summary>施术者脚点、目标脚点和气流的最后实际位置，均保留高度。</summary>
    private Vector3 origin, foot, head;

    /// <summary>气流来向，脚点重合时沿用已有方向。</summary>
    private Vector2 incoming;

    /// <summary>接触当时的人物尺寸，用来限制脚边风带。</summary>
    private float footScale;

    /// <summary>从受理经过的时间、实际出手时点和实际结算时点。</summary>
    private float time, releasedAt = -1f, resolvedAt = -1f;

    /// <summary>实际清除的有效减速层数。</summary>
    private int removed;

    /// <summary>记录本次点选和通过检查的受术者。</summary>
    /// <param name="order">正式受理的点选请求。</param>
    /// <param name="recipient">已经通过友方、距离和减速检查的人物。</param>
    /// <param name="appearance">该阵位的外观大小和增长时间。</param>
    private LoosenWindCast(in ActiveAbilityTarget order, Actor recipient, SpellAppearance appearance)
    {
        this.order = order;
        this.recipient = recipient;
        this.appearance = appearance;
        recipientData = recipient.data;
        recipientId = recipientData.id;
    }

    /// <summary>支付前确认点选了可达且仍在受减速的友方。</summary>
    /// <param name="caster">准备施法的人物。</param>
    /// <param name="target">点选的对象、阵营和作用区域。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && StatusEffects.Slow != null &&
        CombatStatusEffects.TryGetActiveStatus(receiver, StatusEffects.Slow, out _);

    /// <summary>接入公共施放表后，由此建立通过检查的施放。</summary>
    /// <param name="input">共用入口传入的实际施法者与世界位置。</param>
    /// <param name="target">本次受理的点选请求。</param>
    internal static LoosenWindCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, default);

    /// <summary>普通和巨相共同检查射程与仍然有效的减速。</summary>
    /// <param name="input">本次正式施放的来源。</param>
    /// <param name="target">已选的友方目标。</param>
    /// <param name="look">本阵位的外观大小和增长时间。</param>
    private static LoosenWindCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, SpellAppearance look) =>
        CanTarget(input.Source, target) ? new LoosenWindCast(target, (Actor)target.Object, look) : null;

    /// <summary>按当前阵营、地面距离和任务边界确认能否触到指定人物。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">本次指定的人物。</param>
    /// <param name="target">本次使用的阵营和区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && !caster.isRekt() && caster.isAlive() &&
        receiver.data != null && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    /// <summary>在两名人物的实际脚点之间起风，沿用原版整身绘制。</summary>
    /// <param name="input">共用世界施放入口交来的输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        incoming = Source.flip ? Vector2.right : Vector2.left;
        TrackFeet();
        drawing = Own(new LoosenWindDrawing(Root, appearance));
        Note("疏风起风", head, EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>追随原目标的脚点，等风抵达才检查减速，再按实际结果收势。</summary>
    /// <param name="elapsed">自正式受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            if (recipient.data != recipientData || recipientData.id != recipientId || !CanReach(Source, recipient, order))
            {
                Resolve(false);
            }
            else
            {
                TrackFeet();
                if (releasedAt < 0f && time >= GatherTime)
                {
                    releasedAt = time;
                    Note("疏风送出", origin, EffectEventKind.Released);
                }
                if (releasedAt >= 0f && time - releasedAt >= TravelTime) Resolve(true);
            }
        }

        if (resolvedAt >= 0f && time - resolvedAt >= (removed > 0 ? RecoveryTime : EmptyTime))
        {
            Note("疏风收尽", head, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>出手前更新起点，送出后只更新受术者的真实脚点。</summary>
    private void TrackFeet()
    {
        if (releasedAt < 0f) origin = SpatialActorPose.Foot(Source);
        foot = SpatialActorPose.Foot(recipient);
        Vector2 offset = (Vector2)(foot - origin);
        if (offset.sqrMagnitude > .0001f) incoming = offset.normalized;
        head = releasedAt < 0f ? origin : FlightPoint(TravelProgress);
    }

    /// <summary>从实际出手时点计算气流的飞行进度。</summary>
    private float TravelProgress => Mathf.Clamp01((time - releasedAt) / TravelTime);

    /// <summary>气流贴着两人脚点之间的短弧送达。</summary>
    /// <param name="progress">从出手到触脚的进度。</param>
    private Vector3 FlightPoint(float progress) =>
        Vector3.Lerp(origin, foot, progress) + Vector3.forward * (.72f * progress * (1f - progress));

    private void Draw() => drawing.Draw(head, incoming, footScale, time, releasedAt >= 0f, TravelProgress,
        resolvedAt < 0f ? -1f : time - resolvedAt, removed > 0);

    /// <summary>抵达时逐层移除仍有效的减速；空收留在气流停下的位置。</summary>
    /// <param name="arrived">是否接触到原目标当前的脚点。</param>
    private void Resolve(bool arrived)
    {
        resolvedAt = time;
        if (arrived)
        {
            head = foot;
            Note("疏风触脚", head, EffectEventKind.Contact);
            removed = RemoveSlow(recipient);
            if (removed > 0) footScale = FootScale(recipient);
        }
        Note(removed > 0 ? "疏风解缓" : "疏风空收", head, EffectEventKind.WorldResult, removed);
        if (removed > 0)
            ReportResult(SpellResultKind.Arrived, head, incoming, recipientId, removed, height: head.z);
    }

    internal static float FootScale(Actor actor) => Mathf.Clamp(SpatialActorPose.Height(actor) * .70f, .68f, 1.10f);

    internal static int RemoveSlow(Actor actor)
    {
        var receiver = actor.GetExtend();
        int count = 0;
        while (CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Slow, out var slow))
        {
            receiver.RemoveSharedStatus(slow);
            ModClass.I.CommandBuffer.AddTag<TagRecycle>(slow.Id);
            count++;
        }
        return count;
    }

    /// <summary>本次施放在原世界被取消时记录最后位置。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world && SourceAlive)
            Note("疏风中止", head, EffectEventKind.Interrupted);
    }

    /// <summary>把动作、目标、来向与含高度的实际位置写进实录。</summary>
    /// <param name="phase">实录里的事件名。</param>
    /// <param name="point">当前世界位置和高度。</param>
    /// <param name="kind">事件所属的动作阶段。</param>
    /// <param name="strength">结算实际清除的层数。</param>
    private void Note(string phase, Vector3 point, EffectEventKind kind, float strength = 0f) =>
        Report(phase, point, time, incoming, recipientId, kind: kind, strength: strength, height: point.z);
}
