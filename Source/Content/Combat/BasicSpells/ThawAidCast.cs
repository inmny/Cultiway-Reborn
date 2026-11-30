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

/// <summary>把一口暖息送到另一名友方脚边，只解除抵达时仍有效的模组冻结。</summary>
/// <param name="order">正式入口选定的人物、阵营和本次施放的世界范围。</param>
/// <param name="paymentCost">配方在实际解冻后应支付的灵力，普通施放已预付。</param>
/// <param name="tendWound">是否在成功解冻后照护伤势。</param>
/// <param name="appearance">暖扇巨相的大小和增长速度。</param>
internal sealed partial class ThawAidCast(ActiveAbilityTarget order, float paymentCost = 0f, bool tendWound = false,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThawAid", "element_root/fire",
        Cost, Range, 0f, target => new ThawAidCast(target), ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#F2B957")
        {
            PayOnEffect = true,
            Release = GatherTime,
            Effect = GatherTime + TravelTime,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Healed],
            Create = (_, aim, part, look, _) => new ThawAidCast(aim, Cost * part.Slot.Power, part.Slot.Primary, look),
        },
    };

    /// <summary>登记和实录使用的编号。</summary>
    internal const string AbilityId = "basic.thaw_aid";

    /// <summary>一次受理的灵力消耗和允许点选的地块距离。</summary>
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>聚火、送息、消冰和空收的时长，单位为世界秒。</summary>
    internal const float GatherTime = .14f, TravelTime = .20f, MeltTime = .48f, EmptyTime = .12f;

    /// <summary>锁住受理时的目标身份，避免人物对象回收后换了目标。</summary>
    private Actor recipient;
    private ActorData recipientData;

    /// <summary>掌前起点、目标脚点、实际止点与送息来向。</summary>
    private Vector3 hand, foot, stop;
    private Vector2 incoming;

    /// <summary>接触时留下的人物显示尺度。</summary>
    private float footScale;

    /// <summary>本次经过的时间和实际出手、结算的时点。</summary>
    private float time, releasedAt = -1f, resolvedAt = -1f;

    /// <summary>通过状态回读确认目标已经解冻。</summary>
    private bool thawed;

    /// <summary>暖息解冻后实际恢复的生命，供后续画面使用。</summary>
    private float restored;

    /// <summary>支付前检查另一名实际可达的友方身上是否仍有模组冻结。</summary>
    /// <param name="caster">准备施放的人物。</param>
    /// <param name="target">正式入口提交的点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target)
    {
        Actor receiver = target.Object as Actor;
        return CanReach(caster, receiver, target) && HasActiveFreeze(receiver);
    }

    /// <summary>查询尚未到期的模组冻结，供点选和抵达时使用。</summary>
    /// <param name="target">候选受术人物。</param>
    internal static bool HasActiveFreeze(Actor target) =>
        target?.data != null && !target.isRekt() && target.isAlive() && StatusEffects.Freeze != null &&
        CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Freeze, out _);

    /// <summary>用同一套身份、阵营、距离和区域规则检查受理与抵达。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">点选的人物。</param>
    /// <param name="target">本次提交的阵营和区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        receiver?.data != null && receiver != caster && !receiver.isRekt() && receiver.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        receiver.current_tile is { } tile &&
        (target.WorldScope == null || target.WorldScope.IsValid() && target.WorldScope.Allows(AbilityId, tile));

    /// <summary>锁定选中的人，从施术者掌前开始聚火。</summary>
    /// <param name="input">正式受理交来的施放输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        recipient = order.Object as Actor;
        recipientData = recipient?.data;
        foot = SpatialActorPose.Foot(Source);
        if (CanReach(Source, recipient, order)) TrackFoot();
        AimHand();
        CreateDrawing();
        Note("暖息聚火", hand, EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>先跟住有效的脚点，出手后按世界时间抵达并结算，再收尽余势。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            if (recipientData == null || recipient.data != recipientData || !CanReach(Source, recipient, order))
            {
                Resolve(false, releasedAt < 0f ? hand : BreathPoint(TravelProgress));
            }
            else
            {
                TrackFoot();
                if (releasedAt < 0f)
                {
                    AimHand();
                    if (time >= GatherTime)
                    {
                        releasedAt = time;
                        Note("暖息送出", hand, EffectEventKind.Released);
                    }
                }
                else
                {
                    UpdateIncoming();
                    if (time - releasedAt >= TravelTime) Resolve(true, foot);
                }
            }
        }

        if (resolvedAt >= 0f && time - resolvedAt >= (thawed ? MeltTime : EmptyTime))
        {
            Note("暖息收尽", stop, EffectEventKind.Completed);
            Complete();
            return;
        }

        Draw();
    }

    /// <summary>读取真实脚点和身体尺度，便于接触后在原地消冰。</summary>
    private void TrackFoot()
    {
        foot = SpatialActorPose.Foot(recipient);
        footScale = Mathf.Clamp(SpatialActorPose.Height(recipient) * .70f, .68f, 1.12f);
    }

    /// <summary>聚火时按目标的当前位置取掌前起点。</summary>
    private void AimHand()
    {
        Vector2 offset = (Vector2)(foot - SpatialActorPose.Foot(Source));
        incoming = offset.sqrMagnitude > .0001f ? offset.normalized : Source.flip ? Vector2.right : Vector2.left;
        hand = ReadHand(Source, incoming, offset.magnitude);
        UpdateIncoming();
    }

    internal static Vector3 ReadHand(Actor caster, Vector2 direction, float distance)
    {
        float reach = Mathf.Min(SpatialActorPose.Height(caster) * .26f, Mathf.Min(.42f, distance * .42f));
        return SpatialActorPose.Hand(caster, direction, reach);
    }

    /// <summary>用离手点到脚点的地图方向，重合时保留上一拍的来向。</summary>
    private void UpdateIncoming()
    {
        Vector2 offset = (Vector2)(foot - hand);
        if (offset.sqrMagnitude > .0001f) incoming = offset.normalized;
    }

    /// <summary>从实际出手时点计算暖扇当前走到哪一段。</summary>
    private float TravelProgress => Mathf.Clamp01((time - releasedAt) / TravelTime);

    /// <summary>从实际掌前往脚边走一段低弧。</summary>
    /// <param name="progress">从离手到触脚的进度。</param>
    private Vector3 BreathPoint(float progress) => BreathPoint(hand, foot, progress);

    internal static Vector3 BreathPoint(Vector3 start, Vector3 end, float progress) =>
        Vector3.Lerp(start, end, progress) + Vector3.forward * (.60f * progress * (1f - progress));

    /// <summary>抵达后只走共用入口清除模组冻结，回读确认后才报解冻。</summary>
    /// <param name="arrived">是否触及原目标的脚点。</param>
    /// <param name="point">实际触点或暖息收住的位置。</param>
    private void Resolve(bool arrived, Vector3 point)
    {
        resolvedAt = time;
        stop = point;
        if (arrived)
        {
            Note("暖息抵达", stop, EffectEventKind.Contact);
            bool frozen = HasActiveFreeze(recipient);
            using var payment = paymentCost > 0f && frozen
                ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
            thawed = frozen && (paymentCost == 0f || payment != null) &&
                CombatStatusEffects.RemoveStatus(recipient, StatusEffects.Freeze) > 0 &&
                !HasActiveFreeze(recipient);
            if (thawed) payment?.Commit();
        }

        Note(thawed ? "暖息解冻" : "暖息空收", stop, EffectEventKind.WorldResult, thawed ? 1f : 0f);
        if (thawed && tendWound) TendWound();
    }

    /// <summary>在成功除冰后才回补伤势，按实际回补量记录结果。</summary>
    private void TendWound()
    {
        var life = SpringHealCast.ReadLife(recipient);
        float requested = Mathf.Min(life.Maximum * .08f, life.Maximum - life.Current);
        if (requested <= 0f) return;
        CombatResourceEffects.RestoreHealth(recipient, requested);
        restored = SpringHealCast.ReadLife(recipient).Current - life.Current;
        if (restored <= 0f) return;
        Note("暖息回暖", stop, EffectEventKind.WorldResult, restored);
        ReportResult(SpellResultKind.Healed, stop, incoming, recipientData.id, restored, height: stop.z);
    }

    /// <summary>当本次动作在原世界提前结束时留下中止记录。</summary>
    protected override void OnCancel()
    {
        if (Finished || Map != World.world || !SourceAlive) return;
        Vector3 point = resolvedAt >= 0f ? stop : releasedAt < 0f ? hand : BreathPoint(TravelProgress);
        Note("暖息中止", point, EffectEventKind.Interrupted);
    }

    /// <summary>把阶段、目标、来向和实际接触坐标写进实录。</summary>
    /// <param name="phase">实录里显示的事件名。</param>
    /// <param name="point">当时的世界坐标及离地高度。</param>
    /// <param name="kind">记录对应的动作阶段。</param>
    /// <param name="strength">解冻成功记一，空收记零。</param>
    private void Note(string phase, Vector3 point, EffectEventKind kind, float strength = 0f) =>
        Report(phase, point, time, incoming, recipientData?.id ?? 0L, kind: kind, strength: strength, height: point.z);
}
