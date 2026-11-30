using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>扫一片浅风到友方的脚侧，结束受理时的那次原版减速。</summary>
internal sealed partial class BrushStepCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BrushStep", "skills/purification_wave",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#8CB8B8")
        {
            Release = ReleaseTime,
            Effect = ContactTime,
            PayOnEffect = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Arrived],
            Create = (input, aim, _, appearance, _) => Create(input, aim, Cost, appearance),
        },
    };

    /// <summary>公共施法表使用的法术编号。</summary>
    internal const string AbilityId = "basic.brush_step";

    /// <summary>受理花费和最远点选距离。</summary>
    internal const float Cost = 4f, Range = 3.6f;

    /// <summary>原版状态库中实际降低走路速度的状态编号。</summary>
    private const string NativeSlowId = "slowness";

    /// <summary>出手、触脚以及成功和空收的世界秒数。</summary>
    internal const float ReleaseTime = .075f, ContactTime = .32f, FinishTime = .28f, EmptyTime = .14f;

    /// <summary>本次点选和接到它的原人物。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor receiver;
    private readonly long receiverId;

    /// <summary>点选时的原版状态。对象被游戏复用时，编号也必须相同。</summary>
    private readonly Status originalSlow;
    private readonly long originalSlowId;
    /// <summary>阵法在实际解除减速时支付的灵力。</summary>
    private readonly float paymentCost;

    /// <summary>本阵位的巨相大小及增长时间。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>风的起点、当前前缘和来向。</summary>
    private Vector2 origin, direction;
    private Vector3 edge;

    /// <summary>本次进度、脚边尺度、收势起点和真实结算结果。</summary>
    private float progress, footSize, settledAt = -1f;
    private bool released, removed;
    private BrushStepDrawing drawing;

    /// <summary>固定可触及的人物和已生效的原版状态。</summary>
    /// <param name="order">正式点选请求。</param>
    /// <param name="receiver">点选的友方。</param>
    /// <param name="slow">点选时有效的原版减速。</param>
    /// <param name="paymentCost">分位应付的灵力，原术已预付。</param>
    /// <param name="appearance">本阵位的风面增长设置。</param>
    private BrushStepCast(in ActiveAbilityTarget order, Actor receiver, Status slow, float paymentCost,
        SpellAppearance appearance)
    {
        this.paymentCost = paymentCost;
        this.appearance = appearance;
        this.order = order;
        this.receiver = receiver;
        receiverId = receiver.id;
        originalSlow = slow;
        originalSlowId = slow.id;
    }

    /// <summary>支付前检查受术者确实接地且有有效的原版减速。</summary>
    /// <param name="caster">准备施术的人物。</param>
    /// <param name="target">正式点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && ReadSlowness(receiver) != null;

    /// <summary>用支付前同样的条件建立一次独立施放。</summary>
    /// <param name="input">实际施术者和世界输入。</param>
    /// <param name="target">正式点选请求。</param>
    internal static BrushStepCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 0f);

    /// <summary>按原减速和本次费用建立施放。</summary>
    /// <param name="input">实际施术者和世界输入。</param>
    /// <param name="target">正式点选请求。</param>
    /// <param name="paymentCost">分位应付的灵力。</param>
    /// <param name="appearance">本次的风面增长设置。</param>
    private static BrushStepCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float paymentCost,
        SpellAppearance appearance = default) =>
        target.Object is Actor receiver && CanReach(input.Source, receiver, target) &&
        ReadSlowness(receiver) is { } slow ? new BrushStepCast(target, receiver, slow, paymentCost, appearance) : null;

    /// <summary>检查接地、敌我、当前距离与区域许可。</summary>
    /// <param name="caster">施术者。</param>
    /// <param name="receiver">受术者。</param>
    /// <param name="target">本次点选的阵营和区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver != caster && receiver.data != null && receiver.isAlive() &&
        receiver.current_tile is { } tile && !tile.is_liquid && !receiver.asset.is_boat &&
        receiver.position_height <= 0f && !receiver.isInAir() && !receiver.isInsideSomething() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>读取仍在生效的原版减速，已标记结束或到期的状态不受理。</summary>
    /// <param name="actor">当前受术者。</param>
    internal static Status ReadSlowness(Actor actor) =>
        actor.getStatusesDict().TryGetValue(NativeSlowId, out var slow) && !slow.is_finished &&
        slow.getRemainingTime() > 0 ? slow : null;

    internal static bool ClearSlowness(Actor actor, Status expected, long id)
    {
        if (expected == null || expected.id != id || ReadSlowness(actor) != expected) return false;
        actor.finishStatusEffect(NativeSlowId);
        return expected.is_finished;
    }

    /// <summary>在施术者脚边起风，复用原版完整人物画面。</summary>
    /// <param name="input">共用施法入口交来的输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        direction = Source.flip ? Vector2.right : Vector2.left;
        footSize = Mathf.Clamp(SpatialActorPose.Height(receiver), .72f, 1.3f);
        FollowFoot();
        drawing = Own(new BrushStepDrawing(Root, unchecked((int)Id), appearance));
        Note("扫履起风", 0f, EffectEventKind.Preparing);
        Draw(0f, 0f, 0f);
    }

    /// <summary>追到同一人的实际脚侧。途中失去原状态时，在上一处画到的位置空收。</summary>
    /// <param name="elapsed">从正式受理经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= 0f) return;
        if (settledAt < 0f)
        {
            if (receiver.data?.id != receiverId || Map.units.get(receiverId) != receiver ||
                !CanReach(Source, receiver, order) || ReadSlowness(receiver) is not { } slow ||
                slow != originalSlow || slow.id != originalSlowId)
            {
                settledAt = elapsed;
                Note("扫履空收", elapsed, EffectEventKind.WorldResult);
            }
            else
            {
                if (!released && elapsed >= ReleaseTime)
                {
                    released = true;
                    Note("扫履送风", elapsed, EffectEventKind.Released);
                }
                progress = Mathf.InverseLerp(ReleaseTime, ContactTime, elapsed);
                FollowFoot();
                if (progress >= 1f)
                {
                    using var payment = paymentCost > 0f
                        ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
                    if (paymentCost == 0f || payment != null)
                    {
                        removed = ClearSlowness(receiver, originalSlow, originalSlowId);
                        if (removed) payment?.Commit();
                    }
                    settledAt = elapsed;
                    if (removed)
                    {
                        Note("扫履触足", elapsed, EffectEventKind.Contact);
                        ReportResult(SpellResultKind.Arrived, receiver.current_position, direction, receiverId, 1f);
                    }
                    Note(removed ? "扫履解缓" : "扫履空收", elapsed, EffectEventKind.WorldResult, removed ? 1f : 0f);
                }
            }
        }

        float finish = removed ? (appearance.Target > 1f ? .86f : FinishTime) : EmptyTime;
        float retreat = settledAt < 0f ? 0f : (elapsed - settledAt) / finish;
        if (retreat >= 1f)
        {
            Note("扫履收尽", elapsed, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw(elapsed, Mathf.Clamp01(elapsed / ReleaseTime), retreat);
    }

    private void Draw(float elapsed, float gather, float retreat) =>
        drawing.Draw(origin, edge, direction, footSize, progress, removed,
            Mathf.Min(elapsed, settledAt < 0f ? ContactTime : settledAt), gather, retreat);

    /// <summary>按原版当前脚位更新落点，略偏向迎风一侧。</summary>
    private void FollowFoot()
    {
        Vector2 foot = receiver.current_position + receiver.shake_offset;
        foot.x += receiver.move_jump_offset.x;
        Vector2 offset = foot - origin;
        if (offset.sqrMagnitude > .0001f) direction = offset.normalized;
        foot -= direction * (.14f * footSize);
        float travel = progress * (1.65f - .65f * progress);
        Vector2 at = Vector2.Lerp(origin, foot, travel);
        float height = Mathf.Lerp(.025f, Mathf.Max(.015f, receiver.move_jump_offset.y), travel);
        edge = new Vector3(at.x, at.y, height);
    }

    /// <summary>把真实前缘、时点、接触人物和结束结果写进实录。</summary>
    /// <param name="phase">实录识别的阶段名称。</param>
    /// <param name="elapsed">自受理经过的世界秒数。</param>
    /// <param name="kind">阶段类别。</param>
    /// <param name="result">确认结束的原版状态数。</param>
    private void Note(string phase, float elapsed, EffectEventKind kind, float result = 0f) =>
        Report(phase, edge, elapsed, direction, receiverId, kind: kind, strength: result, height: edge.z);
}
