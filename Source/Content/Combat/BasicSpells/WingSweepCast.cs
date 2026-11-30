using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>拂翼以脚下为轴扫过一条弧带，只给实际碰到的接地敌人一次短推。</summary>
/// <param name="order">本次施放的选点许可和攻击阵营。</param>
/// <param name="arcScale">阵位给弧带的角度倍率。</param>
/// <param name="outward">主翼把触到的人沿径向拨离脚下。</param>
/// <param name="appearance">风翼画法的实际增长时间和上限。</param>
/// <param name="sharedTargets">整阵只对同一个敌人出力一次时的共用记录。</param>
internal sealed partial class WingSweepCast(ActiveAbilityTarget order, float arcScale = 1f, bool outward = false,
    SpellAppearance appearance = default, SpellPatternTargets sharedTargets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WingSweep", "skills/haste_blessing",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, order) => CanAimFrom(caster, order.Position, order),
        AlsoCheckDefaultAim = true,
        Pattern = new("#c5e6ce")
        {
            Release = ReleaseAt, Sequential = true, Scale = true, Once = true, VisualScale = true, VisualGrowth = true,
            AimAtEnemies = true,
            GroundContact = true, Results = [SpellResultKind.GroundContact],
            Create = (input, target, part, look, targets) => CanAimFrom(input.Source, input.Target, target)
                ? new WingSweepCast(target, part.Slot.Scale, part.Slot.Primary, look, targets) : null,
        },
    };

    /// <summary>供基础法术登记使用的编号、灵力花费和选点距离。</summary>
    internal const string AbilityId = "basic.wing_sweep";
    internal const float Cost = 4f, Range = 3f;

    /// <summary>风翼的内外半径和起始角度，以施放方向的左侧为起点。</summary>
    internal const float Inner = 1.08f, Outer = 2.65f, BaseHalfSweep = 55f;

    /// <summary>实际扫角与半角，命中和画法使用同一条弧。</summary>
    private float HalfSweep => BaseHalfSweep * arcScale;
    private float Arc => 2f * HalfSweep;

    /// <summary>起扫、扫完、回正和余风散尽的世界时刻。</summary>
    internal const float ReleaseAt = .12f, SweepEnd = .36f, RecoverAt = .46f, FinishAt = .64f;

    /// <summary>无阻时的最大推距、推行时长及墙前留量。</summary>
    internal const float PushDistance = .72f, SlideTime = .11f, StopGap = .02f;

    /// <summary>沿已扫角度保留风翼实际到过的边缘，每隔二点五度采一次。</summary>
    internal const float AngleStep = 2.5f;
    private readonly float[] reach = new float[Mathf.FloorToInt(2f * BaseHalfSweep * arcScale / AngleStep) + 1];
    private int reachCount;

    /// <summary>本次固定的脚下和瞄准方向，以及原版身体的站姿凭据。</summary>
    private Vector2 foot, aim;
    private BodyControlLease stance;
    private WingSweepDrawing drawing;
    private CombatTargeting.CastEnemies enemies;
    private double started;
    private float swept, frontReach;
    private bool released, facedRight;

    /// <summary>记住本次碰过的人，并等共用推力给出真实停点。</summary>
    private readonly HashSet<long> touched = new();
    private readonly List<(Actor Actor, ActorData Data, Vector2 Start, Vector2 Direction, float Requested)> pushes = new();

    /// <summary>正式入口确认地面、瞄准和可用站姿后才建立动作。</summary>
    /// <param name="input">共用入口核对后的来源和瞄准点。</param>
    /// <param name="order">本次施放的选点许可和攻击阵营。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        CanAimFrom(input.Source, input.Target, order) ? new WingSweepCast(order) : null;

    private static bool CanAimFrom(Actor actor, Vector2 point, ActiveAbilityTarget order)
    {
        MapBox map = World.world;
        if (map == null || !CanStart(actor) || order.WorldScope?.IsValid() == false) return false;
        Vector2 start = actor.current_position;
        float distance = (point - start).sqrMagnitude;
        return distance > StopGap * StopGap && distance <= Range * Range &&
            WindStepCast.GroundStepPathIsOpen(actor, map, start, start, order.WorldScope, AbilityId);
    }

    /// <summary>施术者必须在原版地面站稳，并且能取得站姿控制。</summary>
    /// <param name="actor">本次实际施术者。</param>
    internal static bool CanStart(Actor actor) =>
        WindStepCast.CanStartGroundStep(actor) && !ConstructedActorImpulse.Owns(actor) &&
        !BodyControlState.IsBusy(actor.id, BodyOccupancy.Stance);

    /// <summary>固定脚点、瞄准和敌我关系，原地开始收肩。</summary>
    /// <param name="input">本次施放的真实输入。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        foot = Source.current_position;
        aim = (input.Target - foot).normalized;
        facedRight = Mathf.Abs(aim.x) > .01f ? aim.x > 0f : Source.flip;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, aim);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();
        if (Source.asset.can_flip) Source.setFlip(facedRight);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        drawing = Own(new WingSweepDrawing(Root, foot, aim, HalfSweep, reach, appearance, unchecked((int)Id)));
        frontReach = OpenDistance(Source, foot, Axis(0f), Outer);
        Report("拂翼起势", foot, 0f, aim, kind: EffectEventKind.Preparing);
    }

    /// <summary>先确认站稳，再扫过本帧的新弧带，回读推距，最后归还站姿并散风。</summary>
    /// <param name="elapsed">本次动作已经过去的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (stance == null)
        {
            Cancel();
            return;
        }
        if (elapsed < RecoverAt || stance.IsHeld)
        {
            if (!stance.IsHeld || !WindStepCast.CanStartGroundStep(Source) ||
                (Source.current_position - foot).sqrMagnitude > StopGap * StopGap ||
                order.WorldScope?.IsValid() == false)
            {
                Report("拂翼中断", foot, elapsed, aim, kind: EffectEventKind.Interrupted);
                Cancel();
                return;
            }
            if (Source.is_moving) Source.stopMovement();
        }

        if (elapsed >= ReleaseAt && (!released || swept < Arc)) AdvanceWing(elapsed);
        ReadStops(elapsed);
        if (elapsed >= RecoverAt && stance.IsHeld)
        {
            stance.Dispose();
            Report("拂翼回正", foot, elapsed, aim);
        }
        if (elapsed >= FinishAt)
        {
            Report("拂翼散尽", foot + Axis(Arc) * frontReach, elapsed, aim, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(foot, elapsed, swept, frontReach, reachCount, Facts);
    }

    /// <summary>按连续角度推进风翼，帧间跨过的弧带也会检查脚点。</summary>
    /// <param name="elapsed">本帧的世界时刻。</param>
    private void AdvanceWing(float elapsed)
    {
        float next = Mathf.SmoothStep(0f, Arc, Mathf.InverseLerp(ReleaseAt, SweepEnd, elapsed));
        if (!released)
        {
            released = true;
            Report("拂翼起扫", foot + Axis(0f) * frontReach, elapsed, Tangent(Axis(0f)), kind: EffectEventKind.Released);
        }
        while (reachCount < reach.Length && reachCount * AngleStep <= next)
        {
            reach[reachCount] = OpenDistance(Source, foot, Axis(reachCount * AngleStep), Outer);
            reachCount++;
        }
        frontReach = OpenDistance(Source, foot, Axis(next), Outer);
        foreach (Actor actor in CombatTargeting.EnemiesAround(foot, Outer, enemies).ToArray())
        {
            Vector2 offset = actor.current_position - foot;
            if (offset.sqrMagnitude < Inner * Inner || touched.Contains(actor.id) ||
                sharedTargets?.CanAffect(actor.id) == false || !Grounded(actor)) continue;
            float angle = HalfSweep - Vector2.SignedAngle(aim, offset);
            if (angle >= swept && angle <= next && PathOpen(Source, foot, actor.current_position))
                Push(actor, outward ? offset.normalized : Tangent(offset.normalized), elapsed);
        }
        swept = next;
        if (swept >= Arc)
            Report("拂翼扫毕", foot + Axis(Arc) * frontReach, elapsed, Tangent(Axis(Arc)));
    }

    /// <summary>以实际触点的切线或径向施加短推，先用已有地面限制截短路线。</summary>
    /// <param name="actor">实际触到的敌人。</param>
    /// <param name="direction">该处的实际推行方向。</param>
    /// <param name="elapsed">实际接触时刻。</param>
    private void Push(Actor actor, Vector2 direction, float elapsed)
    {
        touched.Add(actor.id);
        Vector2 start = actor.current_position;
        Report("拂翼触身", start, elapsed, direction, actor.id, kind: EffectEventKind.Contact);
        if (actor.under_forces || ConstructedActorImpulse.Owns(actor) || actor.isImmovable() ||
            !actor.asset.can_be_moved_by_powers || BodyControlState.IsBusy(actor.id, BodyOccupancy.Stance)) return;

        float requested = PushDistance * Mathf.Clamp01(actor.GetExtend().ForceResponseScale(Source));
        if (requested < StopGap) return;
        float distance = OpenDistance(actor, start, direction, requested);
        if (distance < StopGap)
        {
            Report("拂翼受阻", start, elapsed, direction, actor.id, kind: EffectEventKind.Clash);
            return;
        }

        ConstructedActorImpulse.BeginDirected(actor, direction * (distance / SlideTime), SlideTime,
            ConstructedAbilityService.BodyTerrain);
        pushes.Add((actor, actor.data, start, direction, requested));
    }

    /// <summary>推力归还控制后才记录位移，受阻也用实际停点。</summary>
    /// <param name="elapsed">当前的世界时刻。</param>
    private void ReadStops(float elapsed)
    {
        for (int index = pushes.Count - 1; index >= 0; index--)
        {
            var push = pushes[index];
            Actor actor = push.Actor;
            if (actor.data != push.Data || !actor.isAlive())
            {
                pushes.RemoveAt(index);
                continue;
            }
            if (actor.under_forces && ConstructedActorImpulse.Owns(actor)) continue;

            pushes.RemoveAt(index);
            Vector2 stop = actor.current_position;
            float moved = Vector2.Dot(stop - push.Start, push.Direction);
            if (moved >= StopGap)
            {
                sharedTargets?.Mark(actor.id);
                Report(outward ? "拂翼外拨" : "拂翼推开", stop, elapsed, push.Direction, actor.id,
                    kind: EffectEventKind.WorldResult, strength: moved);
                if (Grounded(actor))
                    ReportResult(SpellResultKind.GroundContact, stop, push.Direction, actor.id, moved);
            }
            if (moved < push.Requested - StopGap)
                Report("拂翼受阻", stop, elapsed, push.Direction, actor.id, kind: EffectEventKind.Clash, strength: moved);
        }
    }

    /// <summary>确认脚贴原版地面，排除腾空、漂浮和搭乘中的人物。</summary>
    /// <param name="actor">弧带附近的候选人物。</param>
    internal static bool Grounded(Actor actor) => actor.position_height == 0f && !actor.isInAir() &&
        !actor.isInsideSomething() && !actor.asset.is_boat && !actor.mustAvoidGround();

    /// <summary>以已有地面路线查墙、模型、屏障和施放许可。</summary>
    /// <param name="actor">这段路所用的人物体型和阵营。</param>
    /// <param name="start">路线起点。</param>
    /// <param name="end">路线终点。</param>
    private bool PathOpen(Actor actor, Vector2 start, Vector2 end) =>
        WindStepCast.GroundStepPathIsOpen(actor, Map, start, end, order.WorldScope, AbilityId);

    /// <summary>从期望终点向回找墙前可达的位置。</summary>
    /// <param name="actor">这段路所用的人物体型和阵营。</param>
    /// <param name="start">路线起点。</param>
    /// <param name="direction">地图方向。</param>
    /// <param name="distance">期望距离。</param>
    private float OpenDistance(Actor actor, Vector2 start, Vector2 direction, float distance) =>
        OpenDistance(actor, Map, start, direction, distance, order.WorldScope);

    internal static float OpenDistance(Actor actor, MapBox map, Vector2 start, Vector2 direction, float distance,
        ConstructionWorldScope scope)
    {
        if (WindStepCast.GroundStepPathIsOpen(actor, map, start, start + direction * distance, scope, AbilityId))
            return distance;
        float open = 0f, closed = distance;
        for (int check = 0; check < 8; check++)
        {
            float middle = (open + closed) * .5f;
            if (WindStepCast.GroundStepPathIsOpen(actor, map, start, start + direction * middle, scope, AbilityId)) open = middle;
            else closed = middle;
        }
        return Mathf.Max(0f, open - StopGap);
    }

    /// <summary>从固定瞄准方向取顺时针转过指定角度后的径向。</summary>
    /// <param name="travel">由左侧起点已经扫过的角度。</param>
    private Vector2 Axis(float travel) => Axis(aim, HalfSweep, travel);

    internal static Vector2 Axis(Vector2 aim, float half, float travel)
    {
        float angle = (half - travel) * Mathf.Deg2Rad;
        float sine = Mathf.Sin(angle), cosine = Mathf.Cos(angle);
        return new Vector2(aim.x * cosine - aim.y * sine, aim.y * cosine + aim.x * sine);
    }

    /// <summary>取这一道径向上实际扫过的顺时针切线。</summary>
    /// <param name="axis">从脚下指向接触点的单位方向。</param>
    internal static Vector2 Tangent(Vector2 axis) => new(axis.y, -axis.x);

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && stance?.IsHeld == true &&
        WingSweepDrawing.PaintPose(renderer, aim, facedRight, (float)(Map.getCurWorldTime() - started));
}
