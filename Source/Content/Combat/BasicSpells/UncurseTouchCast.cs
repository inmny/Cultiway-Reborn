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

/// <summary>在近处友人的前胸合上一片暖光，只结束本次点选确认的原版诅咒。</summary>
internal sealed class UncurseTouchCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.UncurseTouch", "element_root/pos",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#EDB27A")
        {
            Effect = ContactTime,
            PayOnEffect = true,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Healed],
            Create = (input, aim, part, appearance, _) => Create(input, aim, Cost * Mathf.Min(1f, part.Slot.Power),
                Mathf.Max(0f, part.Slot.Power - 1f), appearance),
        },
    };

    /// <summary>能力登记和游戏实录使用的编号。</summary>
    internal const string AbilityId = "basic.uncurse_touch";

    /// <summary>一次施放的灵力花费与最远点选距离。</summary>
    internal const float Cost = 4f, Range = 3.6f;

    /// <summary>原版持续诅咒在状态库里的编号。</summary>
    internal const string CurseId = "cursed";

    /// <summary>碰合、分开与空收所用的世界秒数。</summary>
    internal const float ContactTime = .23f, PeelTime = .24f, EmptyTime = .12f;

    /// <summary>受理时的点选请求、原人物及当时那份诅咒的资料。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;
    private readonly StatusData curseData;
    private UncurseTouchDrawing drawing;
    private Vector2 sourceFoot;
    /// <summary>阵法在实际解除诅咒时支付的灵力。</summary>
    private readonly float paymentCost;
    /// <summary>强于普通散咒的部分用来补伤，实际补伤才另扣灵力。</summary>
    private readonly float mendingPower;
    /// <summary>大折片的生长曲线，只用来画已经选中的受术者。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>最近一次有效的前胸触点、人物尺度和胸前朝向。</summary>
    private Vector3 chest;
    private float scale, facing;

    /// <summary>本次经过的时间、确认结果时点、碰合进度和解除结果。</summary>
    private float time, resolvedAt = -1f, closing;
    /// <summary>实际补回的生命或元神完整度。</summary>
    private float mended;
    private bool cleared;

    /// <summary>保留人物与状态资料，避免对象回收再用时碰到新状态。</summary>
    /// <param name="order">受理时的点选请求。</param>
    /// <param name="recipient">实际受术者。</param>
    /// <param name="curse">受理时有效的原版诅咒。</param>
    /// <param name="paymentCost">分位应付的灵力，原术已预付。</param>
    /// <param name="mendingPower">可用来补伤的额外作用量。</param>
    /// <param name="appearance">大折片的生长曲线。</param>
    private UncurseTouchCast(in ActiveAbilityTarget order, Actor recipient, Status curse, float paymentCost,
        float mendingPower, SpellAppearance appearance)
    {
        this.paymentCost = paymentCost;
        this.mendingPower = mendingPower;
        this.appearance = appearance;
        this.order = order;
        this.recipient = recipient;
        recipientData = recipient.data;
        recipientId = recipientData.id;
        curseData = curse.data;
    }

    /// <summary>支付前检查附近友人身上是否确有尚未结束的原版诅咒。</summary>
    /// <param name="caster">准备施放的人物。</param>
    /// <param name="target">正式入口接到的点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && FindCurse(receiver) != null;

    /// <summary>正式施放开始时锁定受术者和此刻的诅咒。</summary>
    /// <param name="input">共用入口交来的施放资料。</param>
    /// <param name="target">本次点选请求。</param>
    internal static UncurseTouchCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 0f, 0f, default);

    /// <summary>按原诅咒和本次费用建立施放。</summary>
    /// <param name="input">共用入口交来的施放资料。</param>
    /// <param name="target">本次点选请求。</param>
    /// <param name="paymentCost">分位应付的灵力。</param>
    /// <param name="mendingPower">可用来补伤的额外作用量。</param>
    /// <param name="appearance">大折片的生长曲线。</param>
    private static UncurseTouchCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float paymentCost,
        float mendingPower, SpellAppearance appearance)
    {
        if (target.Object is not Actor receiver || !CanReach(input.Source, receiver, target)) return null;
        Status curse = FindCurse(receiver);
        return curse != null ? new UncurseTouchCast(target, receiver, curse, paymentCost, mendingPower, appearance) : null;
    }

    /// <summary>检查双方存活、实际距离、友方关系和点选区域。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">点选的另一名人物。</param>
    /// <param name="target">施放所用的阵营和区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver != caster &&
        receiver.data != null && receiver.isAlive() && !receiver.isRekt() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>从原版状态表读取真正仍在生效的持续诅咒。</summary>
    /// <param name="receiver">已确认身份的受术者。</param>
    internal static Status FindCurse(Actor receiver) =>
        receiver.getStatusesDict().TryGetValue(CurseId, out Status curse) &&
        curse.asset == AssetManager.status.get(CurseId) && !curse.is_finished && curse.getRemainingTime() > 0d
            ? curse : null;

    /// <summary>在人物当前的前胸外侧起片。</summary>
    /// <param name="input">共用入口交来的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        TrackChest();
        sourceFoot = SpatialActorPose.Foot(Source);
        drawing = Own(new UncurseTouchDrawing(Root));
        Note("散咒起片", EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>合片期间跟住原人物，只在触点合拢时结束受理的那份诅咒。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            Status curse = recipient.data == recipientData && Map.units.get(recipientId) == recipient &&
                CanReach(Source, recipient, order) ? FindCurse(recipient) : null;
            if (curse == null || curse.data != curseData)
            {
                Resolve(false);
            }
            else
            {
                TrackChest();
                closing = Mathf.Clamp01(time / ContactTime);
                if (closing >= 1f)
                {
                    Note("散咒触胸", EffectEventKind.Contact);
                    using var payment = paymentCost > 0f
                        ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
                    bool ended = false;
                    if (paymentCost == 0f || payment != null)
                    {
                        ended = ClearCurse(recipient, curse);
                        if (ended) payment?.Commit();
                    }
                    Resolve(ended);
                    if (ended && mendingPower > 0f) Mend();
                }
            }
        }

        float recovery = appearance.Target > 1f ? UncurseTouchDrawing.GrandPeelTime : PeelTime;
        if (resolvedAt >= 0f && time - resolvedAt >= (cleared ? recovery : EmptyTime))
        {
            Note("散咒收尽", EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>确认散咒后按恢复的生命上限补伤，只有实际增加才扣除额外灵力。</summary>
    private void Mend()
    {
        recipient.setStatsDirty();
        recipient.updateStats();
        var before = SpringHealCast.ReadLife(recipient);
        float amount = Mathf.Min(before.Maximum - before.Current, before.Maximum * .12f * mendingPower);
        if (!(amount > 0f)) return;
        using var payment = ConstructionResources.TryBegin(Source.GetExtend(), "wakan", Cost * mendingPower);
        if (payment == null) return;

        CombatResourceEffects.RestoreHealth(recipient, amount);
        mended = SpringHealCast.ReadLife(recipient).Current - before.Current;
        if (!(mended > 0f)) return;
        payment.Commit();
        Note("散咒补伤", EffectEventKind.WorldResult, mended);
        Vector2 foot = SpatialActorPose.Foot(recipient);
        ReportResult(SpellResultKind.Healed, foot, (foot - (Vector2)Source.current_position).normalized,
            recipientId, mended, height: chest.z);
    }

    /// <summary>从当前画出的身体原点和头部挂点取胸口高度，前沿随人物朝向翻转。</summary>
    internal static bool ClearCurse(Actor actor, Status curse)
    {
        actor.finishStatusEffect(CurseId);
        return curse.is_finished;
    }

    private void Draw() =>
        drawing.Draw(chest, sourceFoot, facing, scale, closing, resolvedAt < 0f ? -1f : time - resolvedAt,
            cleared, mended > 0f, appearance.Target, appearance.Target > 1f
                ? appearance.At(Mathf.Min(time, ContactTime), appearance.Seconds) : 1f);

    private void TrackChest() => chest = ChestAt(recipient, out scale, out facing);

    internal static Vector3 ChestAt(Actor recipient, out float scale, out float facing)
    {
        float height = SpatialActorPose.Height(recipient);
        scale = Mathf.Clamp(height, .52f, 1.45f);
        facing = recipient.flip ? 1f : -1f;
        if (recipient.is_visible && recipient.getAnimationFrameData() != null)
        {
            Vector3 body = recipient.cur_transform_position;
            Vector3 head = recipient.getHeadOffsetPositionForFunRendering();
            float groundY = recipient.current_shadow_position.y;
            return new Vector3(Mathf.Lerp(body.x, head.x, .52f) + facing * height * .17f,
                groundY, Mathf.Lerp(body.y, head.y, .57f) - groundY);
        }

        return SpatialActorPose.Foot(recipient) +
            new Vector3(facing * height * .17f, 0f, height * .49f);
    }

    /// <summary>记录原版状态的结束结果，供之后的散边或空收使用。</summary>
    /// <param name="ended">原来那份诅咒是否已由原版结束入口标记结束。</param>
    private void Resolve(bool ended)
    {
        resolvedAt = time;
        cleared = ended;
        Note(cleared ? "散咒解除" : "散咒空收", EffectEventKind.WorldResult, cleared ? 1f : 0f);
    }

    /// <summary>记录实际触点及本次动作的结果。</summary>
    /// <param name="phase">实录使用的阶段名。</param>
    /// <param name="kind">事件所属阶段。</param>
    /// <param name="value">原版状态结束的确认值。</param>
    private void Note(string phase, EffectEventKind kind, float value = 0f) =>
        Report(phase, chest, time, Vector2.left * facing, recipientId, kind: kind, strength: value, height: chest.z);
}
