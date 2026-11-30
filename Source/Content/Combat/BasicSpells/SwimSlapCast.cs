using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从近处浅水翻起一片短浪，只推开点中的游泳敌人。</summary>
/// <param name="order">正式点选、阵营及本次地块许可。</param>
/// <param name="path">原版浅水路线。</param>
/// <param name="origin">短浪实际取水的起点。</param>
/// <param name="forward">从施术者指向点中人物的方向。</param>
/// <param name="reach">短浪前缘能走的最远距离。</param>
/// <param name="returning">主浪触身后回卷，把人物拉向近岸。</param>
/// <param name="appearance">本次水幕的外观增长。</param>
internal sealed class SwimSlapCast(ActiveAbilityTarget order, SwimSlapPath path, Vector2 origin, Vector2 forward,
    float reach, bool returning, SpellAppearance appearance) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SwimSlap", "element_root/water",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Object)
    {
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#92e9e0")
        {
            Release = Gather,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.WaterReached],
            Create = (input, target, part, look, _) => Create(input, target, part.Slot.Primary, look),
        },
    };

    /// <summary>正式登记使用的编号、灵力消耗及最大点选距离。</summary>
    internal const string AbilityId = "basic.swim_slap";
    internal const float Cost = 4f, Range = 3f;

    /// <summary>起浪、推进、短推和收沫按原版世界时间计算。</summary>
    internal const float Gather = .13f, CrestWidth = .34f;
    internal const float Speed = 4.6f, SlideTime = .12f, Fade = .32f;

    /// <summary>浪缘厚度、取水长度、完整推距及可确认位移，单位为格。</summary>
    private const float LipRadius = .065f, Approach = 1.22f, PushDistance = .5f;
    internal const float MinStep = .004f;

    /// <summary>只跟踪点中的原人物及其前一拍的实际位置。</summary>
    private readonly Actor swimmer = order.Object.a;
    private readonly ActorData swimmerData = order.Object.a.data;
    private readonly Vector2 waterOrigin = origin;
    /// <summary>回卷仍以向外的浪缘接触，只在触身后改变受力方向。</summary>
    private readonly Vector2 pushDirection = returning ? -forward : forward;
    private Vector2 oldSwimmer, front = origin;
    private float oldTime, stoppedAt = -1f;
    private Kingdom opponents;
    private SwimSlapDrawing drawing;

    /// <summary>实际接触和短推反馈分别使用触点、活人物位置及真实受力结果。</summary>
    private bool touched, pushing;
    private Vector2 contact, lastSwimmer, pushFrom, pushVelocity;
    private float contactHeight, pushLength;

    /// <summary>已翻出的短浪和余水自然结束。</summary>
    protected override bool SurvivesSource => stoppedAt >= 0f;

    /// <summary>支付前拒绝不在近处浅水游泳的对象和没有取水线的方向。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">点选的对象和任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        TryApproach(source, target, target.AttackKingdom, out _, out _, out _, out _);

    /// <summary>通过正式入口冻结短浪的方向和起点。</summary>
    /// <param name="input">正式施放提供的来源及攻击阵营。</param>
    /// <param name="target">正式点选和任务许可。</param>
    internal static SwimSlapCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, false, new SpellAppearance(1f, 0f));

    /// <summary>只有组合标记的主浪才采用近岸回卷。</summary>
    /// <param name="input">正式施放提供的来源及攻击阵营。</param>
    /// <param name="target">正式点选和任务许可。</param>
    /// <param name="returning">是否向取水方向回卷。</param>
    /// <param name="appearance">画法使用的巨相参数。</param>
    private static SwimSlapCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, bool returning,
        SpellAppearance appearance) =>
        TryApproach(input.Source, target, input.Opponents ?? target.AttackKingdom, out SwimSlapPath route,
            out Vector2 start, out Vector2 direction, out float length)
            ? new SwimSlapCast(target, route, start, direction, length, returning, appearance) : null;

    /// <summary>沿点选方向在游泳者身前取一段连通的水，允许从近处干岸施法。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="order">正式点选和任务许可。</param>
    /// <param name="kingdom">本次使用的攻击阵营。</param>
    /// <param name="route">实际的水面检查。</param>
    /// <param name="start">前缘起点。</param>
    /// <param name="direction">从施术者指向目标的方向。</param>
    /// <param name="length">短浪可以走的距离。</param>
    internal static bool TryApproach(Actor source, in ActiveAbilityTarget order, Kingdom kingdom,
        out SwimSlapPath route, out Vector2 start, out Vector2 direction, out float length)
    {
        route = null;
        start = direction = default;
        length = 0f;
        MapBox map = World.world;
        if (map == null || source?.data == null || order.Object is not Actor target ||
            order.WorldScope?.IsValid() == false || !IsSwimming(target) ||
            !SkillTargetRelationResolver.IsHostile(source, target, kingdom)) return false;

        Vector2 foot = target.current_position, offset = foot - source.current_position;
        float distance = offset.magnitude;
        if (distance < MinStep || distance > Range) return false;

        route = new SwimSlapPath(map, order.WorldScope);
        if (!route.AllowsWater(foot)) return false;
        direction = offset / distance;
        start = route.Limit(foot, foot - direction * Mathf.Min(distance, Approach));
        length = Vector2.Distance(start, foot) + .32f;
        return route.Limit(source.current_position, start, waterOnly: false).Equals(start);
    }

    /// <summary>使用原版的游泳判定，并排除水面上的船、乘客和正在跳起的人物。</summary>
    /// <param name="actor">实际被点中的人物。</param>
    internal static bool IsSwimming(Actor actor) => actor?.data != null && actor.isAlive() &&
        !actor.asset.is_boat && !actor.isInsideSomething() && actor.position_height == 0f &&
        actor.move_jump_offset.y == 0f && actor.isAffectedByLiquid() && SwimSlapPath.IsShallow(actor.current_tile);

    /// <summary>取原版游泳帧的头部高度，水花贴其下方的身体侧缘。</summary>
    /// <param name="actor">仍处于原版游泳姿态的人物。</param>
    internal static float SwimHeight(Actor actor) => Mathf.Clamp(
        (actor.getHeadOffsetPositionForFunRendering().y - actor.cur_transform_position.y) * .42f, .09f, .24f);

    /// <summary>在已确认的起水点铺暗水。</summary>
    /// <param name="input">正式施放提供的来源和攻击阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        opponents = input.Opponents ?? order.AttackKingdom;
        oldSwimmer = swimmer.current_position;
        drawing = Own(new SwimSlapDrawing(Root, path, forward, unchecked((int)Id), appearance));
        Report("泼潮聚水", front, 0f, forward, kind: EffectEventKind.Preparing);
        drawing.Draw(front, 0f, -1f, false, default, default, 0f, null);
    }

    /// <summary>先推进并核对单一触点，再回读受力及原版控制的归还。</summary>
    /// <param name="elapsed">自正式受理经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= oldTime) return;
        if (stoppedAt < 0f) Move(elapsed);
        float after = stoppedAt < 0f ? -1f : elapsed - stoppedAt;
        if (touched && (!returning || pushing) && swimmer.data == swimmerData && IsSwimming(swimmer))
            lastSwimmer = swimmer.current_position;
        if (pushing) ReadPush(elapsed);
        if (after >= (appearance.Target > 1f ? SwimSlapDrawing.CurtainFade : Fade) && !pushing)
        {
            Report("泼潮散尽", front, elapsed, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        drawing.Draw(front, elapsed, after, touched, contact, lastSwimmer, contactHeight,
            returning && touched ? pushFrom : null);
        oldTime = elapsed;
        oldSwimmer = swimmer.current_position;
    }

    /// <summary>逐拍查许可和原版游泳状态，再扫过该人物在两拍之间经过的水面位置。</summary>
    /// <param name="elapsed">当前采样的实际时间。</param>
    private void Move(float elapsed)
    {
        Vector2 centre = swimmer.current_position;
        if (swimmer.data != swimmerData || !IsSwimming(swimmer) ||
            !SkillTargetRelationResolver.IsHostile(Source, swimmer, opponents) ||
            order.WorldScope?.IsValid() == false || !path.AllowsWater(centre) || !path.AllowsWater(front))
        {
            Stop(elapsed, "泼潮落空", EffectEventKind.Interrupted);
            return;
        }
        if (elapsed < Gather) return;
        if (oldTime < Gather) Report("泼潮翻浪", front, Gather, forward, kind: EffectEventKind.Released);

        float freeDistance = (elapsed - Gather) * Speed;
        Vector2 goal = waterOrigin + forward * Mathf.Min(reach, freeDistance);
        Vector2 next = path.Limit(front, goal);
        bool blocked = !next.Equals(goal);
        float ends = Mathf.Min(elapsed, Gather + Vector2.Dot(next - waterOrigin, forward) / Speed);
        ends = Mathf.Max(Mathf.Max(oldTime, Gather), ends);
        float begins = Mathf.Max(oldTime, Gather);
        Vector2 before = Vector2.Lerp(oldSwimmer, centre, Mathf.InverseLerp(oldTime, elapsed, begins));
        Vector2 after = Vector2.Lerp(oldSwimmer, centre, Mathf.InverseLerp(oldTime, elapsed, ends));
        float radius = Mathf.Clamp(swimmer.actor_scale * 2.3f, .12f, .28f);
        float height = SwimHeight(swimmer);
        if (AbilityPairSweep.Find(Lip(front, height), Lip(next, height),
                Body(before, height, radius), Body(after, height, radius), out float fraction, out Vector3 point, out _))
        {
            Vector2 at = Vector2.Lerp(front, next, fraction), swimmerAt = Vector2.Lerp(before, after, fraction);
            if (path.AllowsWater(point) && path.Limit(at, point).Equals((Vector2)point) &&
                path.Limit(point, swimmerAt).Equals(swimmerAt))
            {
                front = at;
                Touch(point, Mathf.Lerp(begins, ends, fraction));
                return;
            }
        }

        front = next;
        if (blocked || freeDistance >= reach)
            Stop(ends, blocked ? "泼潮水沿收浪" : "泼潮落空", blocked ? EffectEventKind.Clash : EffectEventKind.Recovering);
    }

    /// <summary>浪缘横过近处水面，前端和绘制用同一位置。</summary>
    /// <param name="at">最前缘的位置。</param>
    /// <param name="height">与实际游泳身位相同的接触高度。</param>
    private AbilityCapsule Lip(Vector2 at, float height) => Lip(at, forward, height);

    internal static AbilityCapsule Lip(Vector2 at, Vector2 forward, float height, float width = 1f)
    {
        Vector2 centre = at - forward * LipRadius;
        Vector2 side = new Vector2(-forward.y, forward.x) * (CrestWidth * width - LipRadius);
        return new AbilityCapsule(0, new Vector3(centre.x - side.x, centre.y - side.y, height),
            new Vector3(centre.x + side.x, centre.y + side.y, height), LipRadius, null);
    }

    /// <summary>取得游泳人物在水线附近的侧缘。</summary>
    /// <param name="at">该拍的原版人物平面中心。</param>
    /// <param name="height">游泳身位的水线高度。</param>
    /// <param name="radius">从原版人物比例取得的侧缘半径。</param>
    internal static AbilityCapsule Body(Vector2 at, float height, float radius)
    {
        Vector3 centre = new(at.x, at.y, height);
        return new AbilityCapsule(0, centre, centre, radius, null);
    }

    /// <summary>用实际触点翻出水花，只往未出水的距离施加一次现有短推。</summary>
    /// <param name="point">浪缘与游泳身侧真实相碰的位置和高度。</param>
    /// <param name="time">同一次扫掠确认的接触时点。</param>
    private void Touch(Vector3 point, float time)
    {
        stoppedAt = time;
        touched = true;
        contact = point;
        contactHeight = point.z;
        pushFrom = lastSwimmer = swimmer.current_position;
        Report("泼潮触身", contact, time, forward, swimmer.id, kind: EffectEventKind.Contact, height: contactHeight);

        if (!CanPush(swimmer)) return;

        pushLength = RequestedPush(Source, swimmer);
        Vector2 goal = path.Limit(pushFrom, pushFrom + pushDirection * pushLength);
        float distance = Vector2.Dot(goal - pushFrom, pushDirection);
        if (distance < MinStep)
        {
            Report("泼潮受阻", pushFrom, time, pushDirection, swimmer.id, kind: EffectEventKind.Clash);
            return;
        }
        pushVelocity = pushDirection * (distance / SlideTime);
        ConstructedActorImpulse.BeginDirected(swimmer, pushVelocity, SlideTime, ConstructedAbilityService.BodyTerrain);
        pushing = true;
    }

    internal static bool CanPush(Actor actor) => !actor.under_forces && !ConstructedActorImpulse.Owns(actor) &&
        !actor.isImmovable() && actor.asset.can_be_moved_by_powers && !BodyControlState.IsBusy(actor.id, BodyOccupancy.Stance);

    internal static float RequestedPush(Actor source, Actor actor) =>
        PushDistance * Mathf.Clamp01(actor.GetExtend().ForceResponseScale(source));

    /// <summary>读取共用短推的真实停点，只归还这次施放仍持有的控制。</summary>
    /// <param name="elapsed">当前实际采样时刻。</param>
    private void ReadPush(float elapsed)
    {
        if (swimmer.data != swimmerData || !swimmer.isAlive())
        {
            pushing = false;
            return;
        }
        if (OwnsPush())
        {
            Vector2 current = swimmer.current_position, end = pushFrom + pushVelocity * SlideTime;
            if (IsSwimming(swimmer) && order.WorldScope?.IsValid() != false &&
                path.Limit(current, end).Equals(end) && elapsed < stoppedAt + Fade) return;
            ConstructedActorImpulse.HoldHorizontal(swimmer);
        }
        pushing = false;
        Vector2 stop = swimmer.current_position;
        float moved = Vector2.Dot(stop - pushFrom, pushDirection);
        if (moved >= MinStep)
        {
            Report(returning ? "泼潮回卷" : "泼潮推开", stop, elapsed, pushDirection, swimmer.id,
                kind: EffectEventKind.WorldResult, strength: moved);
            if (ObservesResults && order.WorldScope?.IsValid() != false && IsSwimming(swimmer) && path.AllowsWater(stop) &&
                SkillTargetRelationResolver.IsHostile(Source, swimmer, opponents))
                ReportResult(SpellResultKind.WaterReached, stop, pushDirection, swimmer.id, amount: moved);
        }
        if (moved < pushLength - MinStep)
            Report("泼潮受阻", stop, elapsed, pushDirection, swimmer.id, kind: EffectEventKind.Clash);
    }

    /// <summary>只认仍由本次速度持有的同一人物受力。</summary>
    private bool OwnsPush() => swimmer.data == swimmerData && swimmer.under_forces &&
        ConstructedActorImpulse.Owns(swimmer) &&
        (ConstructedActorImpulse.Velocity(swimmer) - (Vector3)pushVelocity).sqrMagnitude < .0001f;

    /// <summary>未触及人物时只在最后可用水面收浪。</summary>
    /// <param name="elapsed">实际停止时刻。</param>
    /// <param name="phase">停止的原因。</param>
    /// <param name="kind">供实录归类的事实。</param>
    private void Stop(float elapsed, string phase, EffectEventKind kind)
    {
        stoppedAt = elapsed;
        Report(phase, front, elapsed, forward, kind: kind);
    }

    /// <summary>外部取消时归还本次尚未结束的真实水平受力。</summary>
    protected override void OnCancel()
    {
        if (pushing && OwnsPush()) ConstructedActorImpulse.HoldHorizontal(swimmer);
    }
}
