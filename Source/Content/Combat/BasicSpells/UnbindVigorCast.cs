using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>将一条暖火压到指定友方的胸肩，摘下受理时确认的一份虚弱。</summary>
internal sealed partial class UnbindVigorCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.UnbindVigor", "element_root/fire",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#E7854D")
        {
            Release = GatherTime,
            Effect = GatherTime + TravelTime + PressTime,
            PayOnEffect = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Healed],
            Create = (input, aim, part, look, _) => Create(input, aim, Cost, part.Slot.Primary, look),
        },
    };

    /// <summary>基础法术登记和实录共用的编号。</summary>
    internal const string AbilityId = "basic.unbind_vigor";

    /// <summary>灵力消耗和以地块计的点选上限。</summary>
    internal const float Cost = 4f, Range = 3.6f;

    /// <summary>聚片、送片、贴压、折开和空收的世界秒数。</summary>
    internal const float GatherTime = .10f, TravelTime = .19f, PressTime = .11f, PeelTime = .32f, EmptyTime = .14f;

    /// <summary>原点选和人物身份，防止跟到被游戏复用的人物对象。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;

    /// <summary>受理时确认的状态实体和施加资料，用于识别已换手或重新施加的状态。</summary>
    private readonly HeldWeakness weaken;
    /// <summary>阵法在实际解除虚弱时支付的灵力。</summary>
    private readonly float paymentCost;
    /// <summary>主阵位在确实解除虚弱后可以给伤员恢复少量生命。</summary>
    private readonly bool tendWound;
    /// <summary>巨相独立使用的外观大小和展开时间。</summary>
    private readonly SpellAppearance appearance;
    /// <summary>实际恢复的生命，用来决定是否画出收拢的暖光。</summary>
    private float restored;

    /// <summary>出手处、行进前沿、实际胸肩和肩外方向。</summary>
    private Vector3 origin, tip, chest, shoulder, recipientFoot;
    private Vector2 incoming, outward;
    private float bodyHeight, side;

    /// <summary>本次时钟、各阶段实际起点和确认解除的结果。</summary>
    private float time, releasedAt = -1f, pressedAt = -1f, resolvedAt = -1f;
    private bool cleared;
    /// <summary>只在巨相翻到完整高度时留下一个标记。</summary>
    private bool unfolded;
    private UnbindVigorDrawing drawing;

    /// <summary>固定这次点选及共用状态查询实际选中的一份虚弱。</summary>
    /// <param name="order">本次点选、敌友关系和世界许可。</param>
    /// <param name="recipient">实际选中的友方人物。</param>
    /// <param name="weaken">受理时仍有效的原有状态。</param>
    /// <param name="paymentCost">分位应付的灵力，原术已预付。</param>
    /// <param name="tendWound">成功解除后是否为伤员恢复生命。</param>
    /// <param name="appearance">巨相外观，不参与实际解除与支付。</param>
    private UnbindVigorCast(in ActiveAbilityTarget order, Actor recipient, Entity weaken, float paymentCost,
        bool tendWound, SpellAppearance appearance)
    {
        this.paymentCost = paymentCost;
        this.tendWound = tendWound;
        this.appearance = appearance;
        this.order = order;
        this.recipient = recipient;
        recipientData = recipient.data;
        recipientId = recipientData.id;
        this.weaken = new HeldWeakness(weaken);
    }

    /// <summary>仅受理三点六格内确实虚弱的另一名活友方。</summary>
    /// <param name="caster">准备施放的人物。</param>
    /// <param name="target">共用入口取得的目标。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) &&
        CombatStatusEffects.TryGetActiveStatus(receiver, StatusEffects.Weaken, out _);

    /// <summary>在实际受理时再核对目标并记下原状态。</summary>
    /// <param name="input">实际施术者和瞄准资料。</param>
    /// <param name="target">共用入口取得的目标。</param>
    internal static UnbindVigorCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 0f);

    /// <summary>按原虚弱和本次费用建立施放。</summary>
    /// <param name="input">实际施术者和瞄准资料。</param>
    /// <param name="target">本次点选。</param>
    /// <param name="paymentCost">分位应付的灵力。</param>
    /// <param name="tendWound">主阵位是否照护受伤人物。</param>
    /// <param name="appearance">配方指定的巨相大小。</param>
    private static UnbindVigorCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float paymentCost,
        bool tendWound = false, SpellAppearance appearance = default) =>
        target.Object is Actor receiver && CanReach(input.Source, receiver, target) &&
        CombatStatusEffects.TryGetActiveStatus(receiver, StatusEffects.Weaken, out Entity active)
            ? new UnbindVigorCast(target, receiver, active, paymentCost, tendWound, appearance)
            : null;

    /// <summary>核对敌我、距离及原世界范围许可。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">受术者。</param>
    /// <param name="target">点选时采用的阵营和区域许可。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver != caster && receiver.data != null &&
        !receiver.isRekt() && receiver.isAlive() && receiver.current_tile is { } tile &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>查询原人物是否仍在这张地图存活。</summary>
    private bool SameRecipient => recipient.data == recipientData && recipientData.id == recipientId &&
        !recipient.isRekt() && recipient.isAlive() && Map.units.get(recipientId) == recipient;

    /// <summary>飞片行进的位置进度；只有离手后才开始计时。</summary>
    private float Travel => Mathf.Clamp01((time - releasedAt) / TravelTime);

    /// <summary>只查原链接；状态自然到期、被替换或从头计时后立即空收。</summary>
    internal sealed class HeldWeakness(Entity entity)
    {
        private readonly StatusComponent original = entity.GetComponent<StatusComponent>();
        private readonly float duration = entity.GetComponent<AliveTimeLimit>().value;
        private float lastAge = entity.GetComponent<AliveTimer>().value;

        internal bool StillActive(Actor actor)
        {
            if (entity.IsNull || entity.Tags.Has<TagRecycle>() ||
                !actor.GetExtend().E.TryGetRelation<StatusRelation, Entity>(entity, out _)) return false;
            StatusComponent current = entity.GetComponent<StatusComponent>();
            float age = entity.GetComponent<AliveTimer>().value;
            if (current.Type != StatusEffects.Weaken || current.Source != original.Source ||
                current.SourceActorId != original.SourceActorId ||
                entity.GetComponent<AliveTimeLimit>().value != duration || age < lastAge || age >= duration) return false;
            lastAge = age;
            return true;
        }

        internal bool Clear(Actor actor) => StillActive(actor) && CombatStatusEffects.DetachSharedStatus(actor, entity);
    }

    /// <summary>在实际来向的一侧起势，保留原版整身姿态。</summary>
    /// <param name="input">共用入口交付的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        incoming = input.Right ? Vector2.right : Vector2.left;
        Aim();
        TrackBody();
        tip = origin;
        drawing = Own(new UnbindVigorDrawing(Root));
        Note("展劲起势", tip, EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>先校验原状态，再送片贴压，最后按实际作用结果收势。</summary>
    /// <param name="elapsed">自本次受理经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            if (SameRecipient && CanReach(Source, recipient, order) && weaken.StillActive(recipient))
            {
                TrackBody();
                AdvanceStrip();
            }
            else
            {
                resolvedAt = time;
                Note("展劲空收", tip, EffectEventKind.WorldResult);
            }
        }
        else if (cleared && SameRecipient)
            TrackBody();

        if (cleared && appearance.Target > 1f && !unfolded && time - resolvedAt >= UnbindVigorDrawing.GrandTurnTime)
        {
            unfolded = true;
            Note("展劲巨相翻折", shoulder, EffectEventKind.Active);
        }

        float retreat = cleared ? (appearance.Target > 1f ? UnbindVigorDrawing.GrandPeelTime : PeelTime) : EmptyTime;
        if (resolvedAt >= 0f && time - resolvedAt >= retreat)
        {
            Note("展劲收尽", cleared ? shoulder : tip, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>从原版身体帧读取头部挂点与当拍转角，向下定位胸和靠来路的肩。</summary>
    private void TrackBody()
    {
        StripPose pose = ReadPose(recipient, incoming, pressedAt < 0f ? 0f : side);
        (recipientFoot, chest, shoulder, outward, bodyHeight, side) =
            (pose.Foot, pose.Chest, pose.Shoulder, pose.Outward, pose.Height, pose.Side);
    }

    internal readonly struct StripPose(Vector3 foot, Vector3 chest, Vector3 shoulder, Vector2 outward,
        float height, float side)
    {
        internal readonly Vector3 Foot = foot, Chest = chest, Shoulder = shoulder;
        internal readonly Vector2 Outward = outward;
        internal readonly float Height = height, Side = side;
    }

    internal static StripPose ReadPose(Actor recipient, Vector2 incoming, float side = 0f)
    {
        float bodyHeight = SpatialActorPose.Height(recipient);
        AnimationFrameData frame = recipient.getAnimationFrameData();
        Vector2 head = frame?.show_head == true ? (Vector2)recipient.current_scale * frame.pos_head :
            Vector2.up * (bodyHeight * .83f);
        if (recipient.flip) head.x = -head.x;
        Quaternion turn = Quaternion.Euler(0f, 0f, recipient.current_rotation.z);
        Vector2 across = turn * Vector3.right;
        if (side == 0f) side = Vector2.Dot(across, incoming) > 0f ? -1f : 1f;
        Vector2 outward = across * side;
        Vector2 center = turn * (head * .57f);
        Vector2 high = (Vector2)(turn * (head * .78f)) + outward * (bodyHeight * .22f);
        Vector2 motion = recipient.shake_offset + recipient.move_jump_offset;
        Vector3 foot = SpatialActorPose.Foot(recipient) + new Vector3(motion.x, 0f, motion.y);
        return new StripPose(foot, foot + new Vector3(center.x, 0f, center.y),
            foot + new Vector3(high.x, 0f, high.y), outward, bodyHeight, side);
    }

    /// <summary>向实际受术者定送片来向；离手后保留出手点。</summary>
    private void Aim()
    {
        Vector2 delta = recipient.current_position - Source.current_position;
        if (delta.sqrMagnitude > .0001f) incoming = delta.normalized;
        origin = ReadHand(Source, incoming, delta.magnitude);
    }

    internal static Vector3 ReadHand(Actor actor, Vector2 incoming, float reach) =>
        SpatialActorPose.Hand(actor, incoming, Mathf.Min(SpatialActorPose.Height(actor) * .26f, reach * .4f));

    internal static Vector3 StripPoint(Vector3 start, Vector3 chest, float travel) =>
        Vector3.Lerp(start, chest, PixelMotion.EaseOut(travel)) + Vector3.forward * (.62f * travel * (1f - travel));

    private void Draw() => drawing.Draw(tip, new StripPose(recipientFoot, chest, shoulder, outward, bodyHeight, side),
        incoming, releasedAt < 0f ? time / GatherTime : 1f, releasedAt < 0f ? 0f : Travel,
        pressedAt < 0f ? -1f : (time - pressedAt) / PressTime, resolvedAt < 0f ? -1f : time - resolvedAt,
        cleared, restored > 0f, appearance.Target > 1f ? appearance.At(time + GatherTime, appearance.Seconds) : 1f);

    /// <summary>沿途中位置送片，贴紧原人物后只移除之前检查的链接。</summary>
    private void AdvanceStrip()
    {
        if (releasedAt < 0f)
        {
            Aim();
            tip = origin;
            if (time < GatherTime) return;
            releasedAt = time;
            Note("展劲送条", origin, EffectEventKind.Released);
        }

        float travel = Travel;
        tip = StripPoint(origin, chest, travel);
        if (travel < 1f) return;
        if (pressedAt < 0f)
        {
            pressedAt = time;
            Note("展劲贴胸肩", chest, EffectEventKind.Contact);
        }
        if (time - pressedAt < PressTime) return;

        resolvedAt = time;
        using var payment = paymentCost > 0f
            ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
        if (paymentCost > 0f && payment == null)
        {
            Note("展劲空收", tip, EffectEventKind.WorldResult);
            return;
        }
        if (!weaken.Clear(recipient)) return;
        cleared = true;
        payment?.Commit();
        Note("展劲解除虚弱", shoulder, EffectEventKind.WorldResult, 1f);
        if (tendWound) TendWound();
    }

    /// <summary>贴肩解虚成功后才恢复生命，用实际增加量决定后续画面。</summary>
    private void TendWound()
    {
        var life = SpringHealCast.ReadLife(recipient);
        float requested = Mathf.Min(life.Maximum * .06f * order.RuntimeData.ResolveEffectScale(), life.Maximum - life.Current);
        if (requested <= 0f) return;
        CombatResourceEffects.RestoreHealth(recipient, requested);
        restored = SpringHealCast.ReadLife(recipient).Current - life.Current;
        if (restored <= 0f) return;
        Note("展劲回暖", chest, EffectEventKind.WorldResult, restored);
        Vector3 foot = SpatialActorPose.Foot(recipient);
        ReportResult(SpellResultKind.Healed, foot, incoming, recipientId, restored, height: foot.z);
    }

    /// <summary>共用施放中断时记录最后一拍，并让共用入口回收画层。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world && SourceAlive) Note("展劲中止", tip, EffectEventKind.Interrupted);
    }

    /// <summary>把实际胸肩、目标和时间交给实录。</summary>
    /// <param name="phase">实录阶段文字。</param>
    /// <param name="point">当拍世界位置及高度。</param>
    /// <param name="kind">事件所在阶段。</param>
    /// <param name="strength">确认移除的状态份数。</param>
    private void Note(string phase, Vector3 point, EffectEventKind kind, float strength = 0f) =>
        Report(phase, point, time, incoming, recipientId, kind: kind, strength: strength, height: point.z);
}
