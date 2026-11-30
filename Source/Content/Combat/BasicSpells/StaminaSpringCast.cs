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

/// <summary>在一名友方脚边引出短泉，触脚时恢复一次原版体力。</summary>
internal sealed class StaminaSpringCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.StaminaSpring", "element_root/water",
        Cost, Range, 0f,
        (input, target) => Create(input, target), ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#8BE7D8")
        {
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Healed],
            PayOnEffect = true,
            Release = GatherTime,
            Effect = ContactTime,
            Create = (input, aim, part, appearance, _) => Create(input, aim, Cost * part.Slot.Power,
                part.Slot.Primary, appearance),
        },
    };

    /// <summary>正式能力和实录共用的编号。</summary>
    internal const string AbilityId = "basic.stamina_spring";

    /// <summary>消耗的灵力和最远点选距离。</summary>
    internal const float Cost = 4f, Range = 3f;

    /// <summary>一次最多恢复的原版体力点数。</summary>
    internal const int MaxStaminaGain = 8;

    /// <summary>水芽聚成、泉水触脚以及收尾所用的世界秒数。</summary>
    internal const float GatherTime = .16f, ContactTime = .42f, DrainTime = .34f, EmptyTime = .18f;

    /// <summary>巨相水脊收下后，浅池还要沿三道水槽退去。</summary>
    private const float GrandDrainTime = .79f;

    /// <summary>当前施放实际收尾的时间，空收沿用原术的短退水。</summary>
    private float DrainDuration => gained <= 0 ? EmptyTime : grand != null ? GrandDrainTime : DrainTime;

    /// <summary>泉水送到脚位时可达到的离地高度。画面用相同的高度画出水尖。</summary>
    internal const float ReachHeight = .40f;
    private const float RaisedReachHeight = .85f;

    /// <summary>当前水舌能实际触及的高度。</summary>
    private readonly float reachHeight;

    /// <summary>本次点选及原目标身份，用来认出被游戏复用的人物对象。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;

    /// <summary>本阵位在实际恢复体力后应支付的灵力。</summary>
    private readonly float paymentCost;

    /// <summary>最近一次有效脚位、来向和出水侧别。</summary>
    private Vector3 foot;
    private Vector2 direction;
    private bool mirror;

    /// <summary>施放时间、结算时点和当前成形进度。</summary>
    private float time, settledAt = -1f, gather, rise;

    /// <summary>水面是否已开始抬起，以及触脚实际增加的体力。</summary>
    private bool lifting;
    private int gained;

    /// <summary>小蓄池与上抬水面的画布。</summary>
    private StaminaSpringDrawing drawing;

    /// <summary>远景泉脊由词条决定，普通小泉沿用原画法。</summary>
    private readonly SpellAppearance appearance;
    private StaminaSpringGrandDrawing grand;

    /// <summary>保留正式点选请求和已通过检查的受术者。</summary>
    /// <param name="order">本次点选请求。</param>
    /// <param name="recipient">将要受术的人物。</param>
    /// <param name="paymentCost">配方在实际恢复后应支付的灵力，普通施放已预付。</param>
    /// <param name="raised">主阵位是否将水舌抬向低空。</param>
    /// <param name="appearance">远景泉水的大小与长成速度。</param>
    private StaminaSpringCast(in ActiveAbilityTarget order, Actor recipient, float paymentCost, bool raised,
        SpellAppearance appearance)
    {
        this.order = order;
        this.recipient = recipient;
        this.paymentCost = paymentCost;
        this.appearance = appearance;
        reachHeight = raised ? RaisedReachHeight : ReachHeight;
        recipientData = recipient.data;
        recipientId = recipientData.id;
    }

    /// <summary>付费前检查活着的施术者是否点选了附近缺体力的友方。</summary>
    /// <param name="caster">准备施放的人物。</param>
    /// <param name="target">本次点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && !caster.isRekt() &&
        target.Object is Actor receiver && CanReach(caster, receiver, target) && NeedsStamina(receiver);

    /// <summary>供基础法术表建立本次正式施放。</summary>
    /// <param name="input">正式入口交来的施术资料。</param>
    /// <param name="target">本次点选请求。</param>
    /// <param name="paymentCost">配方实际恢复体力时的消耗。</param>
    /// <param name="raised">主阵位是否将水舌抬向低空。</param>
    /// <param name="appearance">远景泉水的大小与长成速度。</param>
    internal static StaminaSpringCast Create(PixelWorldCastInput input, ActiveAbilityTarget target,
        float paymentCost = 0f, bool raised = false, SpellAppearance appearance = default) =>
        CanTarget(input.Source, target) ? new StaminaSpringCast(target, (Actor)target.Object, paymentCost, raised, appearance) : null;

    /// <summary>检查距离、敌我以及受术者是否还在可作用的格子内。</summary>
    /// <param name="caster">本次施术者。</param>
    /// <param name="receiver">本次受术者。</param>
    /// <param name="target">本次请求的阵营和世界边界。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        receiver != caster && receiver.data != null && receiver.isAlive() && !receiver.isRekt() &&
        !receiver.isInsideSomething() &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        receiver.current_tile is { } tile &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>读取人物当前的普通体力缺口。</summary>
    /// <param name="receiver">要检查体力的人物。</param>
    private static bool NeedsStamina(Actor receiver) => receiver.getStamina() < receiver.getMaxStamina();

    /// <summary>按实际脚位开始聚水芽，确定水面抬向哪一侧。</summary>
    /// <param name="input">正式入口交来的施术资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        foot = SpatialActorPose.Foot(recipient);
        direction = ((Vector2)foot - Source.current_position).normalized;
        mirror = direction.x < 0f;
        drawing = Own(new StaminaSpringDrawing(Root, unchecked((int)Id), reachHeight));
        if (appearance.Target > 1f) grand = Own(new StaminaSpringGrandDrawing(Root, direction));
        Note("饮泉聚芽", EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>先更新脚位与触脚结果，再按实收情况播放退水并回收画层。</summary>
    /// <param name="elapsed">自受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (settledAt < 0f) AdvanceSpring();

        if (settledAt >= 0f && time - settledAt >= DrainDuration)
        {
            Note("饮泉收尽", EffectEventKind.Completed);
            Complete();
            return;
        }

        Draw();
    }

    /// <summary>跟随原目标脚下成形，并在满体力、离距或无法触脚时就地收水。</summary>
    private void AdvanceSpring()
    {
        if (recipient.data != recipientData || Map.units.get(recipientId) != recipient ||
            !CanReach(Source, recipient, order) || !NeedsStamina(recipient))
        {
            settledAt = time;
            Note("饮泉空收", EffectEventKind.WorldResult);
            return;
        }

        foot = SpatialActorPose.Foot(recipient);
        gather = Mathf.Clamp01(time / GatherTime);
        rise = Mathf.Clamp01((time - GatherTime) / (ContactTime - GatherTime));
        if (!lifting && time >= GatherTime)
        {
            lifting = true;
            Note("饮泉起水", EffectEventKind.Released);
        }

        if (time < ContactTime) return;
        settledAt = time;
        if (foot.z <= reachHeight) RestoreAtFoot();
        Note(gained > 0 ? "饮泉实际恢复" : "饮泉空收", EffectEventKind.WorldResult, gained);
    }

    /// <summary>触脚时走一次原版恢复，再从人物身上回读前后数值。</summary>
    private void RestoreAtFoot()
    {
        int before = recipient.getStamina();
        int maximum = recipient.getMaxStamina();
        direction = ((Vector2)foot - Source.current_position).normalized;
        Note("饮泉触脚", EffectEventKind.Contact);
        Note("饮泉体力上限", EffectEventKind.Active, maximum);
        Note("饮泉恢复前", EffectEventKind.Active, before);
        using var payment = paymentCost > 0f
            ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
        if (paymentCost == 0f || payment != null)
        {
            int amount = Mathf.Max(1, Mathf.RoundToInt(MaxStaminaGain * order.RuntimeData.ResolveEffectScale()));
            recipient.restoreStamina(Mathf.Min(amount, maximum - before));
        }
        int after = recipient.getStamina();
        gained = Mathf.Max(0, after - before);
        if (gained > 0)
        {
            payment?.Commit();
            ReportResult(SpellResultKind.Healed, foot, direction, recipientId, gained, height: foot.z);
            if (grand != null) Note("饮泉巨脊合脚", EffectEventKind.WorldResult, gained);
        }
        Note("饮泉恢复后", EffectEventKind.WorldResult, after);
    }

    /// <summary>将结算时固定的脚位和实际回复结果交给画面。</summary>
    private void Draw()
    {
        float drain = settledAt < 0f ? 0f : (time - settledAt) / DrainDuration;
        drawing.Draw(foot, mirror, gather, rise, drain, gained > 0);
        grand?.Draw(foot, appearance.At(time, appearance.Seconds), gather, rise, drain, gained > 0);
    }

    /// <summary>记录实际受术者、位置、高度和体力数值，供实录读取。</summary>
    /// <param name="phase">实录中的阶段名。</param>
    /// <param name="kind">本条事件的类别。</param>
    /// <param name="amount">本条事件对应的实际体力读数。</param>
    private void Note(string phase, EffectEventKind kind, int amount = 0) =>
        Report(phase, foot, time, direction, recipientId, kind: kind, strength: amount, height: foot.z);
}
