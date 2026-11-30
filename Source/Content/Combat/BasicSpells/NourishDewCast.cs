using System;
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

/// <summary>把一簇凝露送到一名友方脚边，补一次原版营养。</summary>
internal sealed class NourishDewCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.NourishDew", "element_root/wood",
        Cost, Range, 0f, (input, target) => Create(input, target), ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#DDB46A")
        {
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            PayOnEffect = true,
            Release = GatherTime,
            Effect = GatherTime + TravelTime,
            Results = [SpellResultKind.Healed],
            Create = (input, aim, part, look, _) => Create(input, aim, Cost * part.Slot.Power,
                part.Slot.Primary && part.Slot.Power >= 2f, look),
        },
    };

    /// <summary>基础法术登记与实录使用的编号。</summary>
    internal const string AbilityId = "basic.nourish_dew";

    /// <summary>每次灵力消耗、最远选人距离和最多补充的营养点数。</summary>
    internal const float Cost = 4f, Range = 3f;
    internal const int MaxNutritionGain = 12;

    /// <summary>聚露、飞行、成功余势与空收各自的世界秒数。</summary>
    internal const float GatherTime = .10f, TravelTime = .24f, SplashTime = .28f, FadeTime = .13f;

    /// <summary>巨相谷穗的翻落与回拢时间。</summary>
    private const float GrandSplashTime = .93f, GrandFadeTime = .35f;

    /// <summary>本次点选请求，以及受术者和原始身份。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;

    /// <summary>本阵位在实际补足营养后应支付的灵力。</summary>
    private readonly float paymentCost;

    /// <summary>饱后回劲的配方允许把未吃下的谷露转成少量体力。</summary>
    private readonly bool restoreStaminaWithRemainder;

    /// <summary>谷穗的目标大小与长成时间。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>各画法对应的触脚余势时长。</summary>
    private float SettleDuration => appearance.NeedsScaleDrawing
        ? gained > 0 ? GrandSplashTime : GrandFadeTime
        : gained > 0 ? SplashTime : FadeTime;

    /// <summary>出手脚点、凝露出手位置和当前真实位置。</summary>
    private Vector2 origin;
    private Vector3 hand, dew;

    /// <summary>出手与接触使用的原版显示偏移，以及当前来向。</summary>
    private Vector2 handOffset, dewOffset, direction;

    /// <summary>当前世界时点、离手时点、停飞时点和飞行进度。</summary>
    private float time, releasedAt = -1f, settledAt = -1f, travel;

    /// <summary>接触后回读的营养增加量。</summary>
    private int gained, staminaGained;

    /// <summary>凝露主体与脚边余势的画层。</summary>
    private NourishDewDrawing drawing;

    /// <summary>保留原目标与世界边界，避免途中换人。</summary>
    /// <param name="order">本次点选请求。</param>
    /// <param name="recipient">通过受理检查的人物。</param>
    /// <param name="paymentCost">配方在实际补充后应支付的灵力，普通施放已预付。</param>
    /// <param name="restoreStaminaWithRemainder">实际补营养后，是否用剩余谷露恢复体力。</param>
    /// <param name="appearance">配方传入的谷穗大小和生长时间。</param>
    private NourishDewCast(in ActiveAbilityTarget order, Actor recipient, float paymentCost, bool restoreStaminaWithRemainder,
        SpellAppearance appearance)
    {
        this.order = order;
        this.recipient = recipient;
        this.paymentCost = paymentCost;
        this.restoreStaminaWithRemainder = restoreStaminaWithRemainder;
        this.appearance = appearance;
        recipientData = recipient.data;
        recipientId = recipientData.id;
    }

    /// <summary>支付前检查附近的另一名友方是否需要食物且能补营养。</summary>
    /// <param name="caster">准备施放的人物。</param>
    /// <param name="target">本次点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        caster?.data != null && !caster.isRekt() && caster.isAlive() &&
        target.Object is Actor receiver && CanReach(caster, receiver, caster.current_position, target) &&
        receiver.needsFood() && receiver.getNutrition() < receiver.getMaxNutrition();

    /// <summary>供基础法术表登记，复核目标后才建立施放。</summary>
    /// <param name="input">世界入口传来的施放资料。</param>
    /// <param name="target">本次点选的人物、阵营和范围。</param>
    /// <param name="paymentCost">配方实际补充营养时的消耗。</param>
    /// <param name="restoreStaminaWithRemainder">实际补营养后，是否用剩余谷露恢复体力。</param>
    /// <param name="appearance">配方传入的谷穗大小和生长时间。</param>
    internal static NourishDewCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float paymentCost = 0f,
        bool restoreStaminaWithRemainder = false, SpellAppearance appearance = default) =>
        CanTarget(input.Source, target)
            ? new NourishDewCast(target, (Actor)target.Object, paymentCost, restoreStaminaWithRemainder, appearance) : null;

    /// <summary>检查友方、距离和当前所在格。是否还有营养缺口另在受理和触脚时检查。</summary>
    /// <param name="caster">本次施术者。</param>
    /// <param name="receiver">本次受术者。</param>
    /// <param name="from">当前出手脚点。凝露离手后固定。</param>
    /// <param name="target">本次施放的阵营和世界边界。</param>
    internal static bool CanReach(Actor caster, Actor receiver, Vector2 from, in ActiveAbilityTarget target) =>
        receiver.data != null && receiver != caster && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - from).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>在掌前开始聚露，沿用两个人的原版整身动作。</summary>
    /// <param name="input">世界入口交来的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        AimHand();
        drawing = Own(new NourishDewDrawing(Root, unchecked((int)Id), appearance.NeedsScaleDrawing));
        Note("谷露聚露", EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>推进一次送露，停飞后按实际结算结果收尾。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (settledAt < 0f) Deliver();

        if (settledAt >= 0f && time - settledAt >= SettleDuration)
        {
            Note("谷露收尽", EffectEventKind.Completed);
            Complete();
            return;
        }

        Draw();
    }

    /// <summary>离手前跟随掌前，离手后每帧以原目标的实际脚点更新短弧终点。</summary>
    private void Deliver()
    {
        if (recipient.data != recipientData || Map.units.get(recipientId) != recipient ||
            !CanReach(Source, recipient, releasedAt < 0f ? Source.current_position : origin, order))
        {
            settledAt = time;
            Note("谷露空收", EffectEventKind.Interrupted);
            return;
        }

        if (releasedAt < 0f)
        {
            AimHand();
            if (time < GatherTime) return;
            releasedAt = time;
            Note("谷露送出", EffectEventKind.Released);
        }

        Vector3 foot = SpatialActorPose.Foot(recipient);
        Vector2 separation = (Vector2)foot - origin;
        if (separation.sqrMagnitude > .0001f) direction = separation.normalized;
        travel = Mathf.Clamp01((time - releasedAt) / TravelTime);
        dew = Vector3.Lerp(hand, foot, travel) + Vector3.forward * (.92f * travel * (1f - travel));
        dewOffset = Vector2.Lerp(handOffset, DisplayOffset(recipient), travel);
        if (travel >= 1f) Settle();
    }

    /// <summary>从实际掌前定位凝露，并记下出手时使用的地面起点。</summary>
    private void AimHand()
    {
        origin = Source.current_position;
        Vector2 separation = recipient.current_position - origin;
        direction = separation.sqrMagnitude > .0001f ? separation.normalized :
            Source.flip ? Vector2.right : Vector2.left;
        dew = hand = SpatialActorPose.Hand(Source, direction, Mathf.Min(.26f, separation.magnitude * .30f));
        dewOffset = handOffset = DisplayOffset(Source);
    }

    /// <summary>取原版人物绘制的步跳和抖动偏移，仅用于贴合画面。</summary>
    /// <param name="actor">需要读取显示位置的人物。</param>
    private static Vector2 DisplayOffset(Actor actor) => actor.move_jump_offset + actor.shake_offset;

    /// <summary>抵达只写一次原版营养，再读回实际增量决定是否画出水光。</summary>
    private void Settle()
    {
        settledAt = time;
        Note("谷露触脚", EffectEventKind.Contact);
        if (recipient.needsFood())
        {
            int before = recipient.getNutrition();
            int amount = Mathf.Max(1, Mathf.RoundToInt(MaxNutritionGain * order.RuntimeData.ResolveEffectScale()));
            int after = (int)Math.Min(recipient.getMaxNutrition(), (long)before + amount);
            if (after >= 0 && after > before)
            {
                using var payment = paymentCost > 0f
                    ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
                if (paymentCost == 0f || payment != null)
                {
                    recipient.setNutrition(after);
                    gained = recipient.getNutrition() - before;
                    if (gained > 0)
                    {
                        payment?.Commit();
                        if (restoreStaminaWithRemainder) RestoreStamina(amount - gained);
                    }
                }
            }
        }

        Note(gained > 0 ? "谷露实际补充" : "谷露空收", EffectEventKind.WorldResult, gained);
        if (gained > 0)
        {
            ReportResult(SpellResultKind.Healed, dew, direction, recipientId, gained, height: dew.z);
            if (appearance.NeedsScaleDrawing) Note("谷露巨穗落脚", EffectEventKind.WorldResult, gained);
        }
        if (staminaGained > 0) Note("谷露余露回劲", EffectEventKind.WorldResult, staminaGained);
    }

    /// <summary>每四点未吃下的谷露换一点体力，受原版体力上限约束。</summary>
    /// <param name="remainder">没有被受术者吃下的营养点数。</param>
    private void RestoreStamina(int remainder)
    {
        int before = recipient.getStamina();
        int amount = Math.Min(remainder / 4, recipient.getMaxStamina() - before);
        if (amount <= 0) return;
        recipient.restoreStamina(amount);
        staminaGained = recipient.getStamina() - before;
    }

    /// <summary>将当前凝露或确认后的脚边余势交给画层。</summary>
    private void Draw()
    {
        float age = time - settledAt;
        if (appearance.NeedsScaleDrawing)
        {
            drawing.DrawGrand(dew, dewOffset, direction,
                Mathf.Min(12f, appearance.At(settledAt < 0f ? time : settledAt, appearance.Seconds)),
                travel, settledAt < 0f ? 0f : Mathf.Clamp01(age / SettleDuration), gained > 0);
            return;
        }
        if (gained > 0)
            drawing.DrawContact(dew, dewOffset, direction, age, age / SplashTime, staminaGained > 0);
        else
            drawing.DrawDew(dew, dewOffset, direction, Mathf.Clamp01(time / GatherTime), travel,
                settledAt < 0f ? 0f : age / FadeTime);
    }

    /// <summary>按真实位置、脚高、对象编号和营养增量记录实录时点。</summary>
    /// <param name="phase">实录显示的阶段名。</param>
    /// <param name="kind">实录事件类别。</param>
    /// <param name="strength">本次实读的营养增加量。</param>
    private void Note(string phase, EffectEventKind kind, int strength = 0) =>
        Report(phase, dew, time, direction, recipientId, kind: kind, strength: strength, height: dew.z);
}
