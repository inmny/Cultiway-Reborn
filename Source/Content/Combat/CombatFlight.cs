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
    /// <summary>按真实路程计算总历时。每次飞行只申请一次空中进攻。</summary>
    private float seconds;
    /// <summary>本段已经在空中复查过进攻机会。</summary>
    private bool consideredAttack;

    /// <summary>掠行只移动脚点，允许兼容的法术自行申请整身动作。</summary>
    protected override bool HoldsCaster => false;

    /// <summary>原版人物和装备显示都读取当前世界中的同一条路线。</summary>
    internal static bool Active(Actor actor) => actor?.data is { } data && flights.TryGetValue(data, out _);

    /// <summary>两种场地共用御器、腾云门槛，地面与障碍由各自格网复核。</summary>
    internal static bool Eligible(Actor actor) => !Active(actor) && !actor.isFlying() &&
        PatchAboutFly.CanStartCultiwayFlight(actor) && actor.GetExtend().TryGetComponent(out Xian xian) &&
        xian.CurrLevel >= XianSetting.WeaponFlyLevel && (actor.hasWeapon() || xian.CurrLevel >= XianSetting.CloudFlyLevel) &&
        !CombatControl.BlocksCast(actor) && !CombatControl.BlocksMovement(actor);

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
            _ => WakanResourceService.TrySpend(actor.GetExtend(), Cost(delta.magnitude)) ? new CombatFlight() : null,
            ownsCaster: false, allowDistant: true) != null;
    }

    /// <summary>只取消当前行走，保留战斗目标和已离手的效果。</summary>
    protected override void Begin(PixelWorldCastInput input)
    {
        owner = Source.data;
        start = last = Source.current_position;
        goal = input.Target;
        seconds = Duration(Vector2.Distance(start, goal));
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
        Vector3 point = Sample(start, goal, t, seconds);
        Vector2 next = point;
        if (!Source.has_attack_target || Source.isFlying() || CombatControl.BlocksMovement(Source) ||
            ActorActionControl.StopsMovement(Source.id) || !Source.current_position.Equals(last) ||
            !WindStepCast.GroundStepPathIsOpen(Source, Map, last, next, null, null))
        {
            Report("掠行中断", Source.current_position, elapsed, (goal - start).normalized, height: Source.position_height);
            Cancel();
            return;
        }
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
    protected override void OnCancel() => flights.Remove(owner);
}
