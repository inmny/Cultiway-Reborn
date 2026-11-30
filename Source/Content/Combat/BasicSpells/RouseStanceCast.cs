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

/// <summary>给近处友方送一声贴耳轻响，只结束受理时附着的那一次原版昏眩。</summary>
internal sealed class RouseStanceCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RouseStance", "element_root/pos",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#C5B87D")
        {
            Release = GatherTime,
            Effect = GatherTime + TravelTime,
            PayOnEffect = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (input, aim, part, appearance, _) => Create(input, aim, Cost, part.Slot.Primary, appearance),
        },
    };

    /// <summary>统一登记及实录使用的法术编号。</summary>
    internal const string AbilityId = "basic.rouse_stance";

    /// <summary>一次受理的灵力花费及最远点选距离。</summary>
    internal const float Cost = 4f, Range = 3.7f;

    /// <summary>起势、送片、成功收光和提前空收的世界秒数。</summary>
    internal const float GatherTime = .14f, TravelTime = .21f, FoldTime = .36f, EmptyTime = .13f;

    /// <summary>主位触耳后稍顿，再将薄片落在友军前方的地面。</summary>
    internal const float DropStart = .08f, DropEnd = .30f;
    private const float DropReach = 1.65f;

    /// <summary>原点选、人物及本次昏眩的身份，防止追到已经替换的对象。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;
    private readonly Status stun;
    private readonly long stunId;
    /// <summary>阵法在实际解除昏眩时支付的灵力。</summary>
    private readonly float paymentCost;

    /// <summary>主阵位的余片可落地，实际触点可用于安排后续。</summary>
    private readonly bool dropsPlate;
    private Vector3 dropFrom, dropTo;
    private bool dropSettled;

    /// <summary>依阵位读取的外观倍率和增长时间。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>施术处、实际耳边、肩侧和当前薄片前沿。</summary>
    private Vector3 origin, ear, shoulder, tip;

    /// <summary>地图上的来向、靠近施术者的体侧以及受术者画面尺度。</summary>
    private Vector2 incoming;
    private float side, bodyHeight;

    /// <summary>本次时钟和实际出手、收片时点。</summary>
    private float time, releasedAt = -1f, resolvedAt = -1f, travel;

    /// <summary>从原版状态结束结果读回的成功标记。</summary>
    private bool roused;
    private RouseStanceDrawing drawing;

    /// <summary>在受理时固定原人物及那一次昏眩。</summary>
    /// <param name="order">原始点选及阵营与世界范围。</param>
    /// <param name="recipient">符合条件的友方人物。</param>
    /// <param name="stun">受理时实际存在的原版昏眩。</param>
    /// <param name="paymentCost">分位应付的灵力，原术已预付。</param>
    /// <param name="dropsPlate">是否为触耳后可落地的主阵位。</param>
    /// <param name="appearance">阵位的外观大小和增长时间。</param>
    private RouseStanceCast(in ActiveAbilityTarget order, Actor recipient, Status stun, float paymentCost,
        bool dropsPlate, SpellAppearance appearance)
    {
        this.paymentCost = paymentCost;
        this.dropsPlate = dropsPlate;
        this.appearance = appearance;
        this.order = order;
        this.recipient = recipient;
        this.stun = stun;
        recipientData = recipient.data;
        recipientId = recipient.id;
        stunId = stun.id;
    }

    /// <summary>只受理近处接地且此刻仍有原版昏眩的友方。</summary>
    /// <param name="caster">实际准备施放的人物。</param>
    /// <param name="target">共用入口的点选请求。</param>
    internal static bool CanTarget(Actor caster, in ActiveAbilityTarget target) =>
        target.Object is Actor receiver && CanReach(caster, receiver, target) && FindStun(receiver) != null;

    /// <summary>创建一次有限的贴耳送片；共用入口在受理后扣费。</summary>
    /// <param name="input">共用入口给出的实际施术者和朝向。</param>
    /// <param name="target">原始点选请求。</param>
    internal static RouseStanceCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 0f);

    /// <summary>按原昏眩和本次费用建立施放。</summary>
    /// <param name="input">实际施术者和朝向。</param>
    /// <param name="target">本次点选。</param>
    /// <param name="paymentCost">分位应付的灵力。</param>
    /// <param name="dropsPlate">成功后是否追加落片动作。</param>
    /// <param name="appearance">本阵位交来的外观大小和增长时间。</param>
    private static RouseStanceCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float paymentCost,
        bool dropsPlate = false, SpellAppearance appearance = default) =>
        target.Object is Actor receiver && CanReach(input.Source, receiver, target) &&
        FindStun(receiver) is { } active
            ? new RouseStanceCast(target, receiver, active, paymentCost, dropsPlate, appearance) : null;

    /// <summary>检查此刻的敌友、脚下位置和任务许可。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="receiver">被点选的友方。</param>
    /// <param name="target">受理时的阵营和允许区域。</param>
    internal static bool CanReach(Actor caster, Actor receiver, in ActiveAbilityTarget target) =>
        caster?.data != null && caster.isAlive() && receiver != caster && OnGround(receiver) &&
        SkillTargetRelationResolver.IsFriendly(caster, receiver, target.AttackKingdom) &&
        (receiver.current_position - caster.current_position).sqrMagnitude <= Range * Range &&
        (target.WorldScope is not { } scope || scope.IsValid() && scope.Allows(AbilityId, receiver.current_tile));

    /// <summary>常规接地人物可用原版身体挂点，交给原版处理特殊运动。</summary>
    /// <param name="receiver">本次准备读取身位的人物。</param>
    private static bool OnGround(Actor receiver) =>
        receiver.data != null && !receiver.isRekt() && receiver.isAlive() &&
        receiver.current_tile is { } tile && !tile.Type.liquid && !receiver.isInAir() && !receiver.isFlying() &&
        !receiver.isInsideSomething() && !receiver.is_in_magnet && !receiver.under_forces;

    /// <summary>仿照醒雷只读取尚未结束的原版昏眩条目。</summary>
    /// <param name="receiver">已核对身份的受术者。</param>
    internal static Status FindStun(Actor receiver)
    {
        StatusAsset asset = WorldboxGame.StatusEffects.Stunned;
        return asset != null && receiver.getStatusesDict().TryGetValue(asset.id, out Status active) &&
            active.asset == asset && active.sim_object == receiver && !active.is_finished &&
            active.getRemainingTime() > 0d ? active : null;
    }

    /// <summary>核对人物仍是原来这一位。</summary>
    private bool SameRecipient => recipient.data == recipientData && recipientData.id == recipientId &&
        Map.units.get(recipientId) == recipient;

    /// <summary>从施术者身侧起势，记录当前倒姿的受术者耳边。</summary>
    /// <param name="input">共用入口交来的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        incoming = input.Right ? Vector2.right : Vector2.left;
        bodyHeight = SpatialActorPose.Height(recipient);
        Track();
        drawing = Own(new RouseStanceDrawing(Root, appearance));
        Note("挺身起势", EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>从当拍身位逐步靠近，触耳结束一次昏眩，再跟随肩侧收光。</summary>
    /// <param name="elapsed">自本次受理经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (resolvedAt < 0f)
        {
            if (!SameRecipient || !CanReach(Source, recipient, order) ||
                FindStun(recipient) != stun || stun.id != stunId)
                Resolve(false);
            else
            {
                Track();
                if (releasedAt < 0f && time >= GatherTime)
                {
                    releasedAt = time;
                    Note("挺身送片", EffectEventKind.Released);
                }
                if (travel >= 1f) Resolve(true);
            }
        }
        else if (roused)
        {
            if (SameRecipient && OnGround(recipient)) shoulder = BodyPoint(recipient, .67f, side, bodyHeight);
            if (dropsPlate) AdvanceDrop();
        }

        if (resolvedAt >= 0f && time - resolvedAt >= (roused ? FoldTime : EmptyTime))
        {
            Note("挺身收尽", EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>耳边使用当拍整身角度；离手后固定来源并跟踪受术者的实际身位。</summary>
    private void Track()
    {
        Vector2 offset = recipient.current_position - Source.current_position;
        if (releasedAt < 0f)
        {
            if (offset.sqrMagnitude > .0001f) incoming = offset.normalized;
            side = incoming.x < 0f ? 1f : -1f;
            origin = BodyPoint(Source, .64f, -side, SpatialActorPose.Height(Source));
        }
        ear = BodyPoint(recipient, .93f, side, bodyHeight);
        shoulder = BodyPoint(recipient, .67f, side, bodyHeight);
        travel = releasedAt < 0f ? 0f : Mathf.Clamp01((time - releasedAt) / TravelTime);
        tip = Vector3.Lerp(origin, ear, PixelMotion.EaseOut(travel)) +
            Vector3.forward * (.44f * travel * (1f - travel));
    }

    /// <summary>将原版当前整身帧的头部挂点绕脚点旋转，取耳边或肩侧的投影。</summary>
    /// <param name="actor">要读取身位的实际人物。</param>
    /// <param name="level">在脚点到头部之间取点的位置。</param>
    /// <param name="side">靠来路的一侧。</param>
    /// <param name="height">原版人物站立高度。</param>
    internal static Vector3 BodyPoint(Actor actor, float level, float side, float height)
    {
        AnimationFrameData frame = actor.getAnimationFrameData();
        Vector3 head = frame == null ? Vector3.up * (height * .83f) :
            new Vector3(frame.pos_head.x * actor.current_scale.x, frame.pos_head.y * actor.current_scale.y, 0f);
        Vector3 offset = Quaternion.Euler(actor.target_angle) * (head * level);
        Vector2 shake = actor.shake_offset + actor.move_jump_offset;
        return SpatialActorPose.Foot(actor) +
            new Vector3(offset.x + shake.x + side * height * .12f, 0f, offset.y + shake.y);
    }

    private void Draw() => drawing.Draw(tip, shoulder, incoming, side, bodyHeight, time, travel,
        resolvedAt < 0f ? -1f : time - resolvedAt, roused, dropsPlate);

    /// <summary>复用原版状态结束入口，原版自行回收状态动画和回正身体。</summary>
    /// <param name="contact">原昏眩仍在且薄片已到耳边。</param>
    private void Resolve(bool contact)
    {
        resolvedAt = time;
        if (contact)
        {
            Note("挺身贴耳", EffectEventKind.Contact);
            using var payment = paymentCost > 0f
                ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
            if (paymentCost == 0f || payment != null)
            {
                recipient.finishStatusEffect(stun.asset.id);
                roused = stun.is_finished;
                if (roused)
                {
                    payment?.Commit();
                    CombatVisualAudio.PlayBell(tip, .16f);
                    if (dropsPlate)
                    {
                        dropFrom = tip;
                        dropTo = (Vector2)recipient.current_position + incoming * DropReach;
                    }
                }
            }
        }
        Note(roused ? "挺身解除昏眩" : "挺身空收", EffectEventKind.WorldResult, roused ? 1f : 0f);
    }

    /// <summary>让余片翻出并落到地面，只在接触开阔干地时回报真实触点。</summary>
    private void AdvanceDrop()
    {
        if (dropSettled) return;
        float progress = Mathf.InverseLerp(DropStart, DropEnd, time - resolvedAt);
        tip = Vector3.Lerp(dropFrom, dropTo, PixelMotion.EaseOut(progress));
        tip.z = Mathf.Lerp(dropFrom.z, 0f, progress * progress) + .35f * progress * (1f - progress);
        if (progress < 1f) return;

        dropSettled = true;
        WorldTile tile = SpellPatternPlanner.Tile((Vector2)dropTo);
        if (!DistrictSpellCast.OpenGround(tile) ||
            order.WorldScope is { } scope && (!scope.IsValid() || !scope.Allows(AbilityId, tile)))
        {
            Note("挺身落片空收", EffectEventKind.WorldResult);
            return;
        }
        Note("挺身落片", EffectEventKind.WorldResult, 1f);
        ReportResult(SpellResultKind.GroundContact, (Vector2)dropTo, incoming, amount: 1f);
    }

    /// <summary>仍在同一世界且有效的主动中断记在薄片最后的位置。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world && SourceAlive) Note("挺身中止", EffectEventKind.Interrupted);
    }

    /// <summary>记录实际薄片前沿、目标及时间，用于实录核对。</summary>
    /// <param name="phase">实录阶段名称。</param>
    /// <param name="kind">事件所属阶段。</param>
    /// <param name="strength">确认解除时为一。</param>
    private void Note(string phase, EffectEventKind kind, float strength = 0f) =>
        Report(phase, tip, time, incoming, recipientId, kind: kind, strength: strength, height: tip.z);
}
