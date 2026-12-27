using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Patch;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Combat;
using Cultiway.Core.Combat.Tactical;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>战斗掠行沿用世界施放时钟。原版并行高度更新只读飞行标记，移动和发招都在主线程。</summary>
internal sealed class CombatFlight : PixelWorldCast
{
    /// <summary>使用人物数据作为键，防止对象池中的新人物继承上一次飞行。</summary>
    private static readonly ConditionalWeakTable<ActorData, CombatFlight> flights = new();
    /// <summary>原来的人物、起落点与最后一次确认过的脚点。</summary>
    private ActorData owner;
    /// <summary>本段的起点、预定终点和最后经过的脚点。</summary>
    private Vector2 start, goal, last;
    /// <summary>本步位移决定掠行尾流方向，包括中途改变的航向。</summary>
    private Vector2 direction;

    /// <summary>呈现层直接使用已确认的移动方向。</summary>
    internal static bool Direction(Actor actor, out Vector2 value)
    {
        value = default;
        if (actor?.data == null || !flights.TryGetValue(actor.data, out var action)) return false;
        value = action.direction;
        return true;
    }

    /// <summary>按真实路程计算总历时。每次飞行只申请一次空中进攻。</summary>
    /// <summary>本场独占的飞行供能，场地之间不复用。</summary>
    private Lift lift;
    private float seconds;
    /// <summary>本段已经在空中复查过进攻机会。</summary>
    private bool consideredAttack;

    /// <summary>掠行只移动脚点，允许兼容的法术自行申请整身动作。</summary>
    protected override bool HoldsCaster => false;

    /// <summary>原版人物和装备显示都读取当前世界中的同一条路线。</summary>
    internal static bool Active(Actor actor) => actor?.data is { } data && flights.TryGetValue(data, out _);

    /// <summary>两地同样核对身体控制、骑乘支撑和本人的真实供能。</summary>
    internal static bool Eligible(Actor actor)
    {
        if (actor?.data == null || !actor.isAlive() || Active(actor) || actor.isFlying() || actor.under_forces ||
            CombatControl.BlocksCast(actor) || CombatControl.BlocksMovement(actor)) return false;
        var owner = actor.GetExtend();
        if (owner.HasComponent<Riding>() || owner.HasComponent<ArtifactVehiclePassenger>() || RidingSystem.Carrying(actor.id)) return false;
        return Winged(actor) || PatchAboutFly.CanStartCultiwayFlight(actor) && owner.TryGetComponent(out Xian xian) &&
            xian.CurrLevel >= XianSetting.WeaponFlyLevel && (actor.hasWeapon() || xian.CurrLevel >= XianSetting.CloudFlyLevel);
    }

    /// <summary>翼面从高阶呼吸法凝成，不能用骑乘高度重复起飞。</summary>
    internal static bool Winged(Actor actor) =>
        actor.GetExtend().TryGetComponent(out Knight k) && k.level >= 7 && k.breath.Exercises >= 3;

    /// <summary>原有掠行和斗气化翼共用轨迹、阶段支付和断供滑翔。</summary>
    internal sealed class Lift(bool wings, float length)
    {
        /// <summary>有效翼面由本段支付决定。</summary>
        internal readonly bool Wings = wings;
        internal readonly float Seconds = wings ? 1.15f + length * .136f : Duration(length);
        private int paid;
        private float glide = 1;
        private Vector3 loss;
        private Vector2 bend;

        /// <summary>中段可以顺势转弯。断供只能滑向原路线附近，不能继续抬升。</summary>
        internal Vector3 Point(Actor actor, Vector2 from, Vector2 to, float t, Vector2? pursuit)
        {
            if (!Wings) return Sample(from, to, t, Seconds);
            if (glide < 1)
            {
                float u = Mathf.InverseLerp(glide, 1, t);
                return Vector3.Lerp(loss, Vector2.Lerp(loss, to, .5f), u);
            }
            if (pursuit.HasValue && t < .65f)
            {
                var side = Vector2.Perpendicular((to-from).normalized);
                bend = Vector2.Lerp(bend, side * Mathf.Clamp(Vector2.Dot(pursuit.Value-to,side),-1.45f,1.45f), .2f);
            }
            Vector3 point = Sample(from, to, t, Seconds) + (Vector3)bend * (4*t*(1-t));
            point.z = Mathf.Min(3.4f, 1.6f + length * .22f) * Mathf.Sin(t * Mathf.PI);
            if (t >= 1) point.z = 0;
            int due = Mathf.Min(3, Mathf.FloorToInt(t*4));
            if (due > paid && !Vigor.Spend(actor.GetExtend(), (due-paid) * Cost(length) * .45f))
            {
                glide = t;
                loss = point;
                VigorArt.Land(actor);
            }
            paid = due;
            return point;
        }
    }

    /// <summary>确定路线后才为本段预付起飞费用。</summary>
    internal static Lift BeginLift(Actor actor, float length)
    {
        if (length < .5f || !Eligible(actor)) return null;
        bool wings = Winged(actor);
        if (!(wings ? Vigor.Spend(actor.GetExtend(), Cost(length)) :
            WakanResourceService.TrySpend(actor.GetExtend(), Cost(length)))) return null;
        var seat = new Lift(wings, length);
        if (wings) VigorArt.Show(actor, Vigor.Use.Wings, seat.Seconds);
        return seat;
    }

    /// <summary>以实际路程计费。</summary>
    internal static float Cost(float distance) => 4f + distance * .45f;
    /// <summary>起落总时长。</summary>
    internal static float Duration(float distance) => .26f + distance * .056f;
    /// <summary>接触和显示共用同一条抬升曲线。</summary>
    internal static Vector3 Sample(Vector2 from, Vector2 to, float t, float duration)
    {
        Vector3 point = Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
        point.z = 4f * t * (1f - t) * Mathf.Min(2.2f, duration * 2.8f);
        return point;
    }

    /// <summary>只从可站稳的干地起飞，目标过远时分段接近。途中重新检查屏障。</summary>
    internal static bool Launch(Actor actor, Vector2 target)
    {
        if (!Eligible(actor) || !WindStepCast.CanStartGroundStep(actor)) return false;
        Vector2 from = actor.current_position;
        Vector2 delta = Vector2.ClampMagnitude(target - from, 11f);
        Vector2 to = from + delta;
        if (!WindStepCast.GroundStepPathIsOpen(actor, World.world, from, to, null, null)) return false;
        return Start("combat.flight", new PixelWorldCastInput(actor, to),
            _ => BeginLift(actor, delta.magnitude) is { } power ? new CombatFlight { lift = power } : null,
            ownsCaster: false, allowDistant: true) != null;
    }

    /// <summary>只取消当前行走，保留战斗目标和已离手的效果。</summary>
    protected override void Begin(PixelWorldCastInput input)
    {
        owner = Source.data;
        start = last = Source.current_position;
        goal = input.Target;
        seconds = lift.Seconds;
        PathFinder.Instance.Cancel(Source);
        Source.stopMovement();
        Source.checkFlipAgainstTargetPosition(goal);
        flights.Add(owner, this);
        Report("掠行起势", start, 0, (goal - start).normalized);
    }

    /// <summary>前段抬升，越过最高点后俯冲。实际受力或阻挡会立即交还脚点。</summary>
    protected override void Advance(float elapsed)
    {
        float t = Mathf.Clamp01(elapsed / seconds);
        Vector3 point = lift.Point(Source, start, goal, t, Source.attack_target?.current_position);
        Vector2 next = point;
        if (!Source.has_attack_target || Source.isFlying() || CombatControl.BlocksMovement(Source) ||
            ActorActionControl.StopsMovement(Source.id) || !Source.current_position.Equals(last) ||
            !WindStepCast.GroundStepPathIsOpen(Source, Map, last, next, null, null))
        {
            Report("掠行中断", Source.current_position, elapsed, (goal - start).normalized, height: Source.position_height);
            Cancel();
            return;
        }
        direction = (next - last).normalized;
        Source.current_position = last = next;
        // 按跃击更新高度，避免原版长途飞行标记让持近战武器的对手立即丢失目标。
        Source.position_height = point.z;
        WorldTile tile = Map.GetTile(Mathf.FloorToInt(next.x), Mathf.FloorToInt(next.y));
        if (tile != Source.current_tile) Source.setCurrentTile(tile);
        Source.dirty_current_tile = true;
        Source.updatePos();
        if (t >= 1f)
        {
            Report("掠行抵达", next, elapsed, (goal - start).normalized, Source.id);
            Complete();
        }
        else if (!consideredAttack && t >= .35f && !IsBusy(Source) && !ActorActionControl.IsBusy(Source.id))
        {
            consideredAttack = true;
            CombatWorldService.CastWhileMoving(Source);
        }
    }

    /// <summary>死亡、换图和自然落地统一释放，保留外力和当前高度交给原版下落。</summary>
    protected override void OnCancel()
    {
        if (owner != null) flights.Remove(owner);
        if (lift?.Wings == true && Source?.data == owner) VigorArt.Land(Source);
    }
}
