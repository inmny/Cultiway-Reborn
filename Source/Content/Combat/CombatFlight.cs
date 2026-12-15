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

    /// <summary>只从可站稳的干地起飞，目标过远时分段接近。途中重新检查屏障。</summary>
    internal static bool Launch(Actor actor, Vector2 target)
    {
        if (Active(actor) || actor.isFlying() || !WindStepCast.CanStartGroundStep(actor) || !PatchAboutFly.CanStartCultiwayFlight(actor) ||
            !actor.GetExtend().TryGetComponent(out Xian xian) || xian.CurrLevel < XianSetting.WeaponFlyLevel ||
            !actor.hasWeapon() && xian.CurrLevel < XianSetting.CloudFlyLevel || CombatControl.BlocksCast(actor)) return false;
        Vector2 from = actor.current_position;
        Vector2 delta = Vector2.ClampMagnitude(target - from, 11f);
        Vector2 to = from + delta;
        if (!WindStepCast.GroundStepPathIsOpen(actor, World.world, from, to, null, null)) return false;
        return Start("combat.flight", new PixelWorldCastInput(actor, to),
            _ => WakanResourceService.TrySpend(actor.GetExtend(), 4f + delta.magnitude * .45f) ? new CombatFlight() : null,
            ownsCaster: false, allowDistant: true) != null;
    }

    /// <summary>只取消当前行走，保留战斗目标和已离手的效果。</summary>
    protected override void Begin(PixelWorldCastInput input)
    {
        owner = Source.data;
        start = last = Source.current_position;
        goal = input.Target;
        seconds = .26f + Vector2.Distance(start, goal) * .056f;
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
        Vector2 next = Vector2.Lerp(start, goal, Mathf.SmoothStep(0f, 1f, t));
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
        Source.position_height = 4f * t * (1f - t) * Mathf.Min(2.2f, seconds * 2.8f);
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
