using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Components;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>送出一颗明珠，碰到指定友方修士时为对方补充灵力。</summary>
/// <param name="order">公共入口已校验的目标和本次任务范围。</param>
/// <param name="paymentCost">配方在实际恢复后应支付的灵力，普通施放已预付。</param>
/// <param name="flightFraction">轻珠的飞行时长比例，普通施放使用原有时长。</param>
/// <param name="appearance">只决定画面的规模和成形时间。</param>
internal sealed class SpiritPearlCast(ActiveAbilityTarget order, float paymentCost = 0f, float flightFraction = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SpiritPearl", "element_root/pos",
        Cost, Range, 0f, target => new SpiritPearlCast(target), ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareTarget = (caster, target) => target.isActor() && target.a != caster && SkillTargetRelationResolver.IsFriendly(caster, target),
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#F3C981")
        {
            Power = true,
            PayOnEffect = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Intercepted],
            Release = 0f,
            Create = (_, aim, part, look, _) => new SpiritPearlCast(aim, Cost * part.Slot.Power,
                Mathf.Clamp(part.Slot.Power, .5f, 1f), look),
        },
    };

    /// <summary>供公共入口和实录使用的法术编号。</summary>
    internal const string AbilityId = "basic.spirit_pearl";

    /// <summary>公共入口使用的固定消耗、选人距离和每颗珠的恢复上限。</summary>
    internal const float Cost = 5f, Range = 5f, Recovery = 3f;

    /// <summary>飞行速度、补正速度、短弧高度和珠体半径。</summary>
    internal const float Speed = 10f, SteeringSpeed = 8f, ArcHeight = .48f, PearlRadius = .27f;

    /// <summary>轨迹采样的最大间隔，以及成功和空收时的画面长度，单位为世界秒。</summary>
    private const float MaxStep = .04f;
    internal const float BrightAfter = .25f, FadeAfter = .15f;

    /// <summary>原本点选的人物及其身份，离手后始终只检查这一个人。</summary>
    private readonly Actor recipient = order.Object as Actor;
    private ActorData recipientData;
    private AbilityCapsule previousBody;

    /// <summary>离手的脚点、飞行来向、离手的珠心、当前珠心与略作补正的瞄准点。</summary>
    private Vector2 origin, direction;
    private Vector3 launch, position, aim, contact;

    /// <summary>当前世界时间、飞行时限和实际停飞时点。</summary>
    private float time, flightTime, stoppedAt = -1f;
    private bool restored;
    private SpiritPearlDrawing drawing;
    /// <summary>远景明珠的主体和脚下反光。</summary>
    private SpiritPearlGrandDrawing grandDrawing;

    /// <summary>离手以后，即使来源失效也让珠子收暗。</summary>
    protected override bool SurvivesSource => true;

    /// <summary>供公共入口在支付前确认点选的是射程内、仍缺灵力的另一位友方修士。</summary>
    /// <param name="source">当前施术者。</param>
    /// <param name="request">包含人物、阵营及任务范围的正式目标。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        source?.data != null && !source.isRekt() && request.Object is Actor target &&
        CanReach(source, target, source.current_position, request) && HasRoom(target);

    /// <summary>检查受术者、友方关系、脚点距离与当前的空间许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">需要检查的受术者。</param>
    /// <param name="from">选人或离手时的脚点。</param>
    /// <param name="request">本次施放的阵营和任务范围。</param>
    internal static bool CanReach(Actor source, Actor target, Vector2 from, in ActiveAbilityTarget request) =>
        target?.data != null && target != source && !target.isRekt() &&
        SkillTargetRelationResolver.IsFriendly(source, target, request.AttackKingdom) &&
        (target.current_position - from).sqrMagnitude <= Range * Range &&
        request.WorldScope?.IsValid() != false && Allows(World.world, target.current_position, request);

    /// <summary>从资源服务读取上限，判断人物是否具有还可恢复的灵力。</summary>
    /// <param name="target">已经确认有效的受术者。</param>
    private static bool HasRoom(Actor target)
    {
        var actor = target.GetExtend();
        return actor.HasCultisys<Xian>() && actor.GetCultisys<Xian>().wakan < WakanResourceService.ResolveMaximum(actor);
    }

    /// <summary>查实际地面坐标对应的地图格和许可。</summary>
    /// <param name="map">本次施放的世界。</param>
    /// <param name="point">当前受术者脚点或实际触点的地面坐标。</param>
    /// <param name="request">本次施放的任务范围。</param>
    private static bool Allows(MapBox map, Vector2 point, in ActiveAbilityTarget request) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) is { } tile &&
        request.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>锁定受术者身份，从掌前发出光珠并记录真实出手位置。</summary>
    /// <param name="input">公共入口交来的原版施放输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        recipientData = recipient.data;
        origin = Source.current_position;
        Vector2 offset = recipient.current_position - origin;
        direction = offset.sqrMagnitude > .0001f ? offset.normalized :
            Source.flip ? Vector2.right : Vector2.left;
        launch = position = SpatialActorPose.Hand(Source, direction, Mathf.Min(.26f, offset.magnitude * .25f));
        previousBody = ReadBody();
        aim = (previousBody.A + previousBody.B) * .5f;
        // 轻珠牺牲单次补给量来缩短送达时间，补正速度仍沿用原术。
        flightTime = Mathf.Clamp(Vector2.Distance(launch, aim) / Speed, .20f, .55f) * flightFraction;
        if (appearance.Target > 1f) grandDrawing = Own(new SpiritPearlGrandDrawing(Root, unchecked((int)Id)));
        else drawing = Own(new SpiritPearlDrawing(Root, unchecked((int)Id)));
        Report("明珠离手", position, 0f, direction, recipientData.id,
            kind: EffectEventKind.Released, height: position.z);
        Draw();
    }

    /// <summary>先核对原目标，再推进短弧，最后按实际停飞原因播放收尾。</summary>
    /// <param name="elapsed">从受理到当前帧的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (stoppedAt < 0f)
        {
            if (!SourceAlive || recipient.data != recipientData || Map.units.get(recipientData.id) != recipient ||
                !CanReach(Source, recipient, origin, order) || !HasRoom(recipient))
                Stop(elapsed, position);
            else
                Fly(elapsed, ReadBody());
        }

        time = elapsed;
        float fadeTime = grandDrawing != null ? (restored ? .80f : .32f) : (restored ? BrightAfter : FadeAfter);
        if (stoppedAt >= 0f && time - stoppedAt >= fadeTime)
        {
            Report("明珠散尽", contact, time, direction, recipientData.id,
                kind: EffectEventKind.Completed, height: contact.z);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>用共用身体边界表示当前受术者的实际位置和体型。</summary>
    private AbilityCapsule ReadBody() =>
        ActorHitBoundary.Create(SpatialActorPose.Foot(recipient), SpatialActorPose.Height(recipient), Vector3.zero);

    /// <summary>在同一小段时间内推进珠体和人物，取首次实际接触。</summary>
    /// <param name="elapsed">本帧时点。</param>
    /// <param name="body">本帧的身体边界。</param>
    private void Fly(float elapsed, in AbilityCapsule body)
    {
        float until = Mathf.Min(elapsed, flightTime);
        AbilityCapsule before = previousBody;
        for (float start = time; start < until;)
        {
            float end = Mathf.Min(start + MaxStep, until);
            AbilityCapsule after = previousBody.At(body, Mathf.InverseLerp(time, elapsed, end));
            aim = Vector3.MoveTowards(aim, (after.A + after.B) * .5f, SteeringSpeed * (end - start));
            float progress = end / flightTime;
            Vector3 next = Vector3.Lerp(launch, aim, progress) + Vector3.forward * (4f * ArcHeight * progress * (1f - progress));
            Vector2 heading = next - position;
            if (heading.sqrMagnitude > .000001f) direction = heading.normalized;

            var pearlBefore = new AbilityCapsule(0, position, position, PearlRadius, null);
            var pearlAfter = new AbilityCapsule(0, next, next, PearlRadius, null);
            bool touchesRecipient = AbilityPairSweep.Find(pearlBefore, pearlAfter, before, after,
                out float fraction, out Vector3 touch, out _);
            if (ConstructedAbilityService.TryClipSnowball(pearlBefore, pearlAfter,
                    order.AttackKingdom ?? Source.kingdom, Source.id,
                    out float blockedAt, out Vector3 blockedPoint, out _) &&
                (!touchesRecipient || blockedAt <= fraction))
            {
                float at = Mathf.Lerp(start, end, blockedAt);
                Move(Vector3.Lerp(position, next, blockedAt), start, at);
                Stop(at, blockedPoint);
                if (Allows(Map, blockedPoint, order))
                {
                    Report("明珠触屏", blockedPoint, at, direction, kind: EffectEventKind.Clash, height: blockedPoint.z);
                    ReportResult(SpellResultKind.Intercepted, blockedPoint, direction, height: blockedPoint.z);
                }
                return;
            }

            if (touchesRecipient)
            {
                float at = Mathf.Lerp(start, end, fraction);
                Move(Vector3.Lerp(position, next, fraction), start, at);
                if (Allows(Map, touch, order)) Restore(at, touch);
                else Stop(at, position);
                return;
            }

            Move(next, start, end);
            before = after;
            start = end;
        }

        previousBody = body;
        if (until >= flightTime) Stop(until, position);
    }

    /// <summary>把实际飞过的路段交给画层留短短的尾迹。</summary>
    /// <param name="next">这一段真正停下的位置。</param>
    /// <param name="start">这一段的起始时点。</param>
    /// <param name="end">这一段的结束时点。</param>
    private void Move(Vector3 next, float start, float end)
    {
        drawing?.LeaveTrail(position, next, start, end);
        position = next;
    }

    /// <summary>触及时只调用一次既有的恢复入口，用实读的增加量报告并触发亮面。</summary>
    /// <param name="at">真实接触时点。</param>
    /// <param name="point">珠面接触到人物的位置和高度。</param>
    private void Restore(float at, Vector3 point)
    {
        using var payment = paymentCost > 0f
            ? ConstructionResources.TryBegin(Source.GetExtend(), "wakan", paymentCost) : null;
        if (paymentCost > 0f && payment == null)
        {
            Stop(at, position);
            return;
        }

        var actor = recipient.GetExtend();
        float before = actor.GetCultisys<Xian>().wakan;
        float applied = CombatResourceEffects.RestoreWakan(recipient, Recovery * order.RuntimeData.ResolveEffectScale());
        float actual = Mathf.Min(applied, actor.GetCultisys<Xian>().wakan - before);
        if (actual <= 0f)
        {
            Stop(at, position);
            return;
        }

        payment?.Commit();
        restored = true;
        stoppedAt = at;
        contact = point;
        Report("明珠触及", point, at, direction, recipientData.id, kind: EffectEventKind.Contact, height: point.z);
        Report("明珠实际恢复", point, at, direction, recipientData.id,
            kind: EffectEventKind.WorldResult, strength: actual, height: point.z);
    }

    /// <summary>在最后的珠心位置收暗，保留已经飞过的尾迹直至散尽。</summary>
    /// <param name="at">实际停飞时点。</param>
    /// <param name="point">最后的珠心。</param>
    private void Stop(float at, Vector3 point)
    {
        stoppedAt = at;
        contact = point;
        Report("明珠空收", point, at, direction, recipientData.id, kind: EffectEventKind.Recovering, height: point.z);
    }

    /// <summary>绘制当前珠心、触点和已经确认的结果。</summary>
    private void Draw()
    {
        float endAge = stoppedAt < 0f ? -1f : time - stoppedAt;
        if (grandDrawing != null)
        {
            float scale = appearance.At(stoppedAt < 0f ? time : stoppedAt, appearance.Seconds);
            grandDrawing.Draw(launch, position, contact, direction, time, endAge, scale, restored);
        }
        else drawing.Draw(position, contact, direction, time, endAge, restored);
    }
}
