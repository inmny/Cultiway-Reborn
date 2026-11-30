using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一颗低飞的烟珠送到点选友人的脚边，只在接触时施加一次现有隐匿。</summary>
/// <param name="order">点选的人物、阵营和本次任务许可。</param>
/// <param name="appearance">各阵位自身的烟幕展幅和生长时间。</param>
/// <param name="veilDirection">整列烟幕共同铺展的方向。</param>
internal sealed class SmokePearlCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    Vector2 veilDirection = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SmokePearl", "element_root/neg",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#A5BCCB")
        {
            Release = 0f,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Arrived],
            Create = (input, request, part, look, _) =>
                CanTarget(input.Source, request) ? new SmokePearlCast(request, look, part.Normal) : null,
        },
    };

    /// <summary>基础法术和实录共用的编号。</summary>
    internal const string AbilityId = "basic.smoke_pearl";

    /// <summary>灵力消耗、点选距离和隐匿世界秒数。</summary>
    internal const float Cost = 5f, Range = 4.5f, Duration = 2f;

    /// <summary>飞行速度、瞄点补正速度、短弧和接触珠体半径。</summary>
    internal const float Speed = 10f, AimSpeed = 4f, Arc = .12f, Radius = .19f;

    /// <summary>碰脚和空收后的绘制时长，以世界秒计。</summary>
    internal const float SplitTime = .42f, FoldTime = .14f;

    /// <summary>大烟幕铺开后逐层拆散所需的世界秒数。</summary>
    internal const float CurtainTime = 1.46f;

    /// <summary>正式点选的人物和原始身份。</summary>
    private readonly Actor recipient = (Actor)order.Object;
    private readonly ActorData identity = order.Object.a.data;
    private readonly long recipientId = order.Object.a.id;

    /// <summary>各阵位的实际作用量。轻珠提早送达，代价是隐匿更短。</summary>
    private readonly float strength = order.RuntimeData.ResolveEffectScale();

    /// <summary>飞行时间相对原术的比例，最短为原来的一半。</summary>
    private float FlightFraction => Mathf.Clamp(strength, .5f, 1f);

    /// <summary>原大小施放保留原来的双翼短烟。</summary>
    private bool HasCurtain => appearance.Target > 1f;

    /// <summary>上帧脚下位置和身体边界，用于寻找第一次接触。</summary>
    private Vector3 previousFoot;
    private AbilityCapsule previousBody;

    /// <summary>离手点、当前珠心、瞄点、实际触点和接触时的脚点。</summary>
    private Vector3 launch, position, aim, contact, foot;

    /// <summary>飞行的实际来向、阶段时钟、结算结果及本次画层。</summary>
    private Vector2 direction;
    private float time, flightTime, stoppedAt = -1f;
    private bool applied, raised;
    private SmokePearlDrawing drawing;

    /// <summary>在支付前检查另一位友人、射程、任务许可和已有隐匿。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="request">本次点选及任务范围。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        source?.data != null && !source.isRekt() && source.isAlive() && request.Object is Actor target &&
        CanReach(source, target, request);

    /// <summary>从正式施放入口创建烟珠，拒绝此刻已不合条件的点选。</summary>
    /// <param name="input">实际施术者及点选位置。</param>
    /// <param name="request">本次点选及任务范围。</param>
    internal static SmokePearlCast Create(PixelWorldCastInput input, ActiveAbilityTarget request) =>
        CanTarget(input.Source, request) ? new SmokePearlCast(request) : null;

    /// <summary>按当前敌我关系、距离和脚下地图格判定能否作用。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选人物。</param>
    /// <param name="request">本次点选及任务范围。</param>
    private static bool CanReach(Actor source, Actor target, in ActiveAbilityTarget request) =>
        CanDeliverTo(source, target, request) &&
        !CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Concealed, out _);

    internal static bool CanDeliverTo(Actor source, Actor target, in ActiveAbilityTarget request) =>
        target.data != null && target != source && !target.isRekt() && target.isAlive() &&
        SkillTargetRelationResolver.IsFriendly(source, target, request.AttackKingdom) &&
        (target.current_position - source.current_position).sqrMagnitude <= Range * Range &&
        request.WorldScope?.IsValid() != false && Allows(World.world, target.current_position, request);

    /// <summary>按实际坐标核对脚点或触点所在的地图格。</summary>
    /// <param name="map">本次施放的世界。</param>
    /// <param name="point">需要检查的实际位置。</param>
    /// <param name="request">本次施放的许可。</param>
    private static bool Allows(MapBox map, Vector2 point, in ActiveAbilityTarget request) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) is { } tile &&
        request.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>从施术者脚前的低位直接出珠，建立目标的第一份位置记录。</summary>
    /// <param name="input">本次实际施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        Vector3 origin = SpatialActorPose.Foot(Source);
        previousFoot = SpatialActorPose.Foot(recipient);
        Vector2 toward = previousFoot - origin;
        direction = toward.sqrMagnitude > .0001f ? toward.normalized : input.Right ? Vector2.right : Vector2.left;
        launch = position = origin + (Vector3)(direction * Mathf.Min(.24f, toward.magnitude * .28f)) +
            Vector3.forward * .32f;
        previousBody = ActorHitBoundary.Create(previousFoot, SpatialActorPose.Height(recipient), Vector3.zero);
        aim = previousFoot + Vector3.forward * .13f;
        float travel = Mathf.Clamp(Vector2.Distance(launch, aim) / Speed, .16f, .47f);
        flightTime = travel * FlightFraction;
        Vector2 outward = Vector2.Dot(veilDirection, direction) < 0f ? -veilDirection : veilDirection;
        drawing = Own(new SmokePearlDrawing(Root, HasCurtain, outward.sqrMagnitude > 0f ? outward : direction));
        Note("烟珠离手", position, 0f, EffectEventKind.Released);
        Draw();
    }

    /// <summary>先核对原目标，再推进珠体；停飞之后只画收尾。</summary>
    /// <param name="elapsed">本次实际经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (stoppedAt < 0f)
        {
            if (recipient.data != identity || Map.units.get(recipientId) != recipient ||
                !CanReach(Source, recipient, order))
                Stop(elapsed);
            else
                Fly(elapsed);
        }

        time = elapsed;
        float age = time - stoppedAt;
        if (applied && HasCurtain && !raised && age >= .44f)
        {
            raised = true;
            Note("烟珠层幕立起", foot, time, EffectEventKind.Active);
        }
        float linger = applied ? (HasCurtain ? CurtainTime : SplitTime) : FoldTime;
        if (stoppedAt >= 0f && age >= linger)
        {
            Note("烟珠散尽", applied ? foot : position, time, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>在珠体与人物各自移动的这段时间上求首次碰触。</summary>
    /// <param name="elapsed">当前世界帧的时点。</param>
    private void Fly(float elapsed)
    {
        float until = Mathf.Min(elapsed, flightTime);
        float frame = Mathf.InverseLerp(time, elapsed, until);
        Vector3 currentFoot = SpatialActorPose.Foot(recipient);
        Vector3 nextFoot = Vector3.Lerp(previousFoot, currentFoot, frame);
        AbilityCapsule body = ActorHitBoundary.Create(currentFoot, SpatialActorPose.Height(recipient), Vector3.zero);
        AbilityCapsule nextBody = previousBody.At(body, frame);
        float correction = AimSpeed * (until - time) / FlightFraction;
        aim = Vector3.MoveTowards(aim, nextFoot + Vector3.forward * .13f, correction);
        float progress = until / flightTime;
        Vector3 next = Vector3.Lerp(launch, aim, progress) + Vector3.forward * (4f * Arc * progress * (1f - progress));
        Vector2 heading = next - position;
        if (heading.sqrMagnitude > .000001f) direction = heading.normalized;

        var before = new AbilityCapsule(0, position, position, Radius, null);
        var after = new AbilityCapsule(0, next, next, Radius, null);
        if (AbilityPairSweep.Find(before, after, previousBody, nextBody, out float fraction, out contact, out _))
        {
            position = Vector3.Lerp(position, next, fraction);
            foot = Vector3.Lerp(previousFoot, nextFoot, fraction);
            float at = Mathf.Lerp(time, until, fraction);
            if (Allows(Map, contact, order) && Allows(Map, foot, order))
                Apply(at);
            else
                Stop(at);
            return;
        }

        position = next;
        previousFoot = currentFoot;
        previousBody = body;
        if (until >= flightTime) Stop(until);
    }

    /// <summary>确认实际碰触后只调用一次共享状态入口，本次只显示脚边烟形。</summary>
    /// <param name="at">沿本帧路线算出的实际触及时点。</param>
    private void Apply(float at)
    {
        Note("烟珠碰脚", contact, at, EffectEventKind.Contact);
        float duration = Conceal(Source, recipient, strength);
        if (duration <= 0f)
        {
            Stop(at);
            return;
        }

        applied = true;
        stoppedAt = at;
        Note("烟珠隐匿", foot, at, EffectEventKind.WorldResult, duration);
        ReportResult(SpellResultKind.Arrived, foot, direction, recipientId, duration, height: foot.z);
    }

    internal static float Conceal(Actor source, Actor target, float strength)
    {
        if (CombatStatusEffects.TryGetActiveStatus(target, StatusEffects.Concealed, out _)) return 0f;
        var status = CombatStatusEffects.ApplyConfirmedStatus(
            target, StatusEffects.Concealed, Duration * strength, source, source.GetExtend().GetPowerLevel());
        if (status.IsNull) return 0f;
        status.RemoveComponent<StatusParticleState>();
        target.updateStats();
        return status.GetComponent<AliveTimeLimit>().value;
    }

    /// <summary>在最后的珠心就地收暗。</summary>
    /// <param name="at">确认珠体停止的时点。</param>
    private void Stop(float at)
    {
        stoppedAt = at;
        Note("烟珠空收", position, at, EffectEventKind.Recovering);
    }

    /// <summary>用真正的珠心、脚点与结算结果驱动画面。</summary>
    private void Draw() =>
        drawing.Draw(position, contact, foot, direction, time, stoppedAt < 0f ? -1f : time - stoppedAt, applied,
            HasCurtain
                ? appearance.At(applied ? time - stoppedAt : Mathf.Min(time, .15f), appearance.Seconds)
                : 1f);

    /// <summary>记录本次原目标、真实坐标、来向及已经生效的时长。</summary>
    /// <param name="phase">实录中的事件名。</param>
    /// <param name="point">这一阶段的实际位置和高度。</param>
    /// <param name="at">从离手经过的世界秒数。</param>
    /// <param name="kind">实录中的事件类别。</param>
    /// <param name="duration">已确认的状态时长。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, float? duration = null) =>
        Report(phase, point, at, direction, recipientId, kind: kind, strength: duration, height: point.z);
}
