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

/// <summary>给选中的友方送一股短泉，到脚边时只清除当时仍有效的人物燃烧。</summary>
/// <param name="order">正式入口选中的人物、阵营和任务边界。</param>
/// <param name="paymentCost">配方在实际清火后应支付的灵力，普通施放已预付。</param>
/// <param name="tendBurn">主阵位在确实熄火后是否照护伤员。</param>
/// <param name="appearance">本次短泉外观的增长方式。</param>
internal sealed partial class QuenchAllyCast(ActiveAbilityTarget order, float paymentCost = 0f, bool tendBurn = false,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.QuenchAlly", "element_root/water",
        Cost, Range, 0f, target => new QuenchAllyCast(target), ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareTarget = (caster, target) => target.isActor() && SkillTargetRelationResolver.IsFriendly(caster, target) &&
            HasActiveBurning(target.a),
        Role = BasicSpellRole.Support,
        Pattern = new("#77C5CF")
        {
            Power = true,
            PayOnEffect = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Healed],
            Release = GatherTime,
            Effect = GatherTime + TravelTime,
            Create = (_, aim, part, look, _) => new QuenchAllyCast(aim, Cost * part.Slot.Power,
                part.Slot.Primary && part.Slot.Power >= 2f, look),
        },
    };

    /// <summary>登记与实录编号、灵力消耗和最大施放距离。</summary>
    internal const string AbilityId = "basic.quench_ally";
    internal const float Cost = 5f, Range = 4.5f;

    /// <summary>聚水、离手飞行、散沫和散汽分别需要的世界秒数。</summary>
    internal const float GatherTime = .12f, TravelTime = .20f, SplashTime = .28f, SteamTime = .48f;

    /// <summary>巨相在确实熄火后继续翻卷和回落的时间。</summary>
    internal const float GrandSettleTime = 1.26f;

    /// <summary>锁定受理时的人物，避免原版回收对象后换了目标。</summary>
    private Actor recipient;
    private ActorData recipientData;

    /// <summary>出手时两点、实际接触脚点、来向和受术者的显示尺度。</summary>
    private Vector3 sourceFoot, hand, foot;
    private Vector2 incoming;
    private float recipientHeight;

    /// <summary>本次动作经过的时间、实际离手与结算的时点，以及确认清掉的状态数。</summary>
    private float time, releasedAt = -1f, resolvedAt = -1f;
    private int removed;

    /// <summary>回读确认恢复的生命，用来决定是否画出贴身冷流。</summary>
    private float restored;
    private QuenchAllyDrawing drawing;

    /// <summary>供正式入口在支付前检查两套人物燃烧。</summary>
    /// <param name="target">点选的活人，可以是施术者本人。</param>
    internal static bool HasActiveBurning(Actor target) =>
        target?.data != null && !target.isRekt() && target.isAlive() &&
        (HasModBurn(target) || FindNativeBurn(target) != null);

    /// <summary>检查模组的燃烧是否仍挂在人物身上且未到期。</summary>
    /// <param name="target">实际受术人物。</param>
    private static bool HasModBurn(Actor target) =>
        StatusEffects.Burn != null && CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Burn, out _);

    /// <summary>原版已标为结束的状态可能还在表里，只有未结束且有剩余时间的燃烧才算。</summary>
    /// <param name="target">实际受术人物。</param>
    private static Status FindNativeBurn(Actor target)
    {
        StatusAsset burning = WorldboxGame.StatusEffects.Burning;
        foreach (Status status in target.getStatuses())
            if (status.asset == burning && !status.is_finished && status.getRemainingTime() > 0d) return status;
        return null;
    }

    /// <summary>固定原目标，在施术者掌前聚水。</summary>
    /// <param name="input">正式入口确认的施术者和点选位置。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        recipient = order.Object as Actor;
        recipientData = recipient?.data;
        foot = SpatialActorPose.Foot(Source);
        if (CanReach()) TrackFoot();
        AimHand();
        drawing = Own(new QuenchAllyDrawing(Root, unchecked((int)Id), appearance));
        Note("凉泉聚水", hand, 0f, EffectEventKind.Preparing);
        Draw(0f, -1f, -1f);
    }

    /// <summary>水束跟随原目标的脚点，抵达时结算一次，余势结束后回收。</summary>
    /// <param name="elapsed">从正式受理经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;

        if (resolvedAt < 0f && !CanReach())
        {
            resolvedAt = elapsed;
            Vector3 stop = releasedAt < 0f ? hand : WaterPoint(Mathf.Clamp01((elapsed - releasedAt) / TravelTime));
            Note("凉泉空收", stop, elapsed, EffectEventKind.WorldResult);
            Complete();
            return;
        }

        if (resolvedAt < 0f)
        {
            TrackFoot();
            if (releasedAt < 0f)
            {
                AimHand();
                if (elapsed >= GatherTime)
                {
                    releasedAt = elapsed;
                    Note("凉泉送水", hand, elapsed, EffectEventKind.Released);
                }
            }
            else
            {
                UpdateIncoming();
                if (elapsed - releasedAt >= TravelTime) ResolveAtFoot(elapsed);
            }
        }

        float after = resolvedAt < 0f ? -1f : elapsed - resolvedAt;
        if (after >= (removed > 0 ? appearance.Target > 1f ? GrandSettleTime : SteamTime : SplashTime))
        {
            Note("凉泉收尽", foot, elapsed, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw(Mathf.Clamp01(elapsed / GatherTime), releasedAt < 0f ? -1f : (elapsed - releasedAt) / TravelTime, after);
    }

    /// <summary>抵达前核对原受术者、敌我关系、距离及任务边界。</summary>
    private bool CanReach() =>
        recipientData != null && recipient.data == recipientData && CanReach(Source, recipient, order);

    internal static bool CanReach(Actor source, Actor receiver, in ActiveAbilityTarget order) =>
        source?.data != null && receiver?.data != null && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(source, receiver, order.AttackKingdom) &&
        (receiver.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (order.WorldScope == null || order.WorldScope.IsValid() && order.WorldScope.Allows(AbilityId, tile));

    /// <summary>读取原版实际脚点和身体尺度，接触后将它们留在落水处。</summary>
    private void TrackFoot()
    {
        foot = SpatialActorPose.Foot(recipient);
        recipientHeight = SpatialActorPose.Height(recipient);
    }

    /// <summary>按目标方向取掌前位置。给自己施放时，水从身前落回脚边。</summary>
    private void AimHand()
    {
        sourceFoot = SpatialActorPose.Foot(Source);
        Vector2 toward = (Vector2)(foot - sourceFoot);
        Vector2 facing = toward.sqrMagnitude > .0001f ? toward.normalized : Source.flip ? Vector2.right : Vector2.left;
        hand = ReadHand(Source, facing);
        incoming = facing;
        UpdateIncoming();
    }

    internal static Vector3 ReadHand(Actor source, Vector2 facing) =>
        SpatialActorPose.Hand(source, facing, Mathf.Clamp(SpatialActorPose.Height(source) * .24f, .18f, .5f));

    /// <summary>沿离手点到当前脚点的地图方向送水，原地重合时沿用上一方向。</summary>
    private void UpdateIncoming()
    {
        Vector2 offset = (Vector2)(foot - hand);
        if (offset.sqrMagnitude > .0001f) incoming = offset.normalized;
    }

    /// <summary>接触时分别清掉两套现有燃烧，回读确认后才记入清火结果。</summary>
    /// <param name="elapsed">水束实际抵达的时点。</param>
    private void ResolveAtFoot(float elapsed)
    {
        resolvedAt = elapsed;
        Note("凉泉抵达", foot, elapsed, EffectEventKind.Contact);

        using var payment = paymentCost > 0f && HasActiveBurning(recipient)
            ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
        if (paymentCost > 0f && payment == null)
        {
            Note("凉泉空收", foot, elapsed, EffectEventKind.WorldResult);
            return;
        }

        var (mod, native) = PutOut(recipient);
        removed = mod + (native ? 1 : 0);
        if (mod > 0) Note("凉泉清除模组燃烧", foot, elapsed, EffectEventKind.WorldResult, mod);
        if (native) Note("凉泉清除原版燃烧", foot, elapsed, EffectEventKind.WorldResult, 1);

        if (removed > 0) payment?.Commit();
        Note(removed > 0 ? "凉泉清火" : "凉泉空收", foot, elapsed, EffectEventKind.WorldResult, removed);
        if (removed > 0 && tendBurn) TendBurn(elapsed);
    }

    internal static (int Mod, bool Native) PutOut(Actor receiver)
    {
        int count = HasModBurn(receiver) ? CombatStatusEffects.RemoveStatus(receiver, StatusEffects.Burn) : 0;
        if (count > 0 && HasModBurn(receiver)) count = 0;
        Status native = FindNativeBurn(receiver);
        if (native == null) return (count, false);
        receiver.finishStatusEffect(native.asset.id);
        return (count, native.is_finished && FindNativeBurn(receiver) == null);
    }

    /// <summary>熄火后小幅恢复受术者缺失的生命，只记录实际增加的部分。</summary>
    /// <param name="elapsed">熄火的实际时点。</param>
    private void TendBurn(float elapsed)
    {
        var life = SpringHealCast.ReadLife(recipient);
        float amount = Mathf.Min(life.Maximum * .05f * order.RuntimeData.ResolveEffectScale(), life.Maximum - life.Current);
        if (amount <= 0f) return;
        CombatResourceEffects.RestoreHealth(recipient, amount);
        restored = SpringHealCast.ReadLife(recipient).Current - life.Current;
        if (restored > 0f)
        {
            Report("凉泉缓伤", foot, elapsed, incoming, recipientData.id, kind: EffectEventKind.WorldResult,
                strength: restored, height: foot.z);
            ReportResult(SpellResultKind.Healed, foot, incoming, recipientData.id, restored, height: foot.z);
        }
    }

    /// <summary>按实际轨迹取水束的位置，离地高度独立于地图来向。</summary>
    /// <param name="progress">水束从掌前到脚边的行进比例。</param>
    private Vector3 WaterPoint(float progress) => WaterPoint(hand, foot, progress);

    internal static Vector3 WaterPoint(Vector3 hand, Vector3 foot, float progress) =>
        Vector3.Lerp(hand, foot, progress) + Vector3.forward * (.72f * progress * (1f - progress));

    private void Draw(float gather, float travel, float after) =>
        drawing.Draw(sourceFoot, hand, foot, incoming, recipientHeight, time, gather, travel, after,
            removed > 0, restored > 0f);

    /// <summary>把世界位置、实际来向和结算结果写进施放记录。</summary>
    /// <param name="phase">可供实录核对的阶段名称。</param>
    /// <param name="point">阶段发生的实际地图点及高度。</param>
    /// <param name="elapsed">自受理经过的世界秒数。</param>
    /// <param name="kind">阶段在实录中的类别。</param>
    /// <param name="count">实际清除的状态数。</param>
    private void Note(string phase, Vector3 point, float elapsed, EffectEventKind kind, int count = 0) =>
        Report(phase, point, elapsed, incoming, recipientData?.id ?? 0L, kind: kind, strength: count, height: point.z);
}
