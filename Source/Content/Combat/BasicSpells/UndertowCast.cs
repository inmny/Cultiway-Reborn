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

/// <summary>水纹向选点回抽一次，沿地面短拉圈内敌人。</summary>
/// <param name="order">正式施放入口给出的目标和地块许可。</param>
/// <param name="appearance">升起水幕的画法和增长时间。</param>
/// <param name="radiusScale">本圈的实际作用半径倍率。</param>
/// <param name="targets">整阵只拉同一人一次时共享的记录。</param>
internal sealed class UndertowCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    float radiusScale = 1f, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.undertow", "Cultiway.BasicSpell.Undertow", "element_root/water",
        5f, Range, Radius, target => new UndertowCast(target))
    {
        Role = BasicSpellRole.Control,
        Pattern = new("#74c6dd")
        {
            Release = PrepareTime,
            Effect = PrepareTime,
            AimAtEnemies = true,
            Scale = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.PullFinished],
            Create = (_, aim, part, look, shared) => new UndertowCast(aim, look, part.Slot.Scale, shared),
        },
    };

    /// <summary>施术者到选点的最大距离，以地块为单位。</summary>
    internal const float Range = 8f;

    /// <summary>从选点量到人物脚下的实际作用半径。</summary>
    internal const float Radius = 2.8f;

    /// <summary>本圈的贴地水缘和拉动范围。</summary>
    private float EffectRadius => Radius * radiusScale;

    /// <summary>任务检查地块许可时使用的能力编号。</summary>
    private const string AbilityId = "basic.undertow";

    /// <summary>边缘预警和回抽余波的世界秒数。</summary>
    internal const float PrepareTime = .18f, AfterTime = .44f;

    /// <summary>拉动上限、中心留空和可辨认的最短拉动距离，单位为格。</summary>
    private const float MaxPull = .90f, CentreGap = .20f;
    internal const float MinPull = .02f;

    /// <summary>受理时固定的选点、敌我范围和画层。</summary>
    private Vector2 centre;
    private CombatTargeting.CastEnemies enemies;
    private UndertowDrawing drawing;
    private UndertowBreakerDrawing breaker;

    /// <summary>世界中真正回抽的时点。负值表示还在预警。</summary>
    private float releasedAt = -1f;

    /// <summary>以实际落点为中心显出水缘。</summary>
    /// <param name="input">共用施放入口交付的固定选点和来源。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        int seed = unchecked((int)Id);
        if (appearance.Target > 1f)
            breaker = Own(new UndertowBreakerDrawing(Root, centre, seed, EffectRadius, appearance));
        drawing = Own(new UndertowDrawing(Root, centre, seed, EffectRadius, breaker == null));
        drawing.Draw(0f, -1f);
        breaker?.Draw(0f, -1f, PrepareTime);
        Report("绊流水缘成形", centre, 0f, Vector2.zero, kind: EffectEventKind.Preparing, strength: EffectRadius);
    }

    /// <summary>先预警，到点只拉一次，再按已经确认的位置画完余水。</summary>
    /// <param name="elapsed">正式受理以来过去的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (releasedAt < 0f && elapsed >= PrepareTime)
        {
            WorldTile tile = TileAt(centre);
            if (tile == null || order.WorldScope?.IsValid() == false ||
                order.WorldScope?.Allows(AbilityId, tile) == false)
            {
                Report("绊流中断", centre, elapsed, Vector2.zero, kind: EffectEventKind.Interrupted);
                Cancel();
                return;
            }

            releasedAt = elapsed;
            Report("绊流回抽", centre, elapsed, Vector2.zero, kind: EffectEventKind.Released, strength: EffectRadius);
            foreach (Actor actor in CombatTargeting.EnemiesAround(centre, EffectRadius, enemies).Distinct().ToArray())
                Pull(actor);
        }

        float after = releasedAt < 0f ? -1f : elapsed - releasedAt;
        if (after >= (breaker == null ? AfterTime : UndertowBreakerDrawing.EbbTime))
        {
            Report("绊流收尽", centre, elapsed, Vector2.zero, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        drawing.Draw(Mathf.Clamp01(elapsed / PrepareTime), after);
        breaker?.Draw(elapsed, after, PrepareTime);
    }

    /// <summary>按实际脚下、抗力和通行结果确认一次拉动，保留原走路路线和动作。</summary>
    /// <param name="actor">回抽当时处于实际圈内的敌人。</param>
    private void Pull(Actor actor)
    {
        if (targets?.CanAffect(actor.id) == false ||
            !TryPull(Map, order.WorldScope, Source, actor, centre, out PullResult result)) return;

        if (result.Distance >= MinPull)
        {
            targets?.Mark(actor.id);
            Report("绊流拉动", result.Stop, releasedAt, result.Direction, actor.id,
                kind: EffectEventKind.WorldResult, strength: result.Distance);
            ReportResult(SpellResultKind.PullFinished, result.Stop, result.Stop - result.Start, actor.id, result.Distance);
        }
        drawing.RecordPull(result.Start, result.Stop, result.Direction, result.Blocked);
        if (result.Blocked)
            Report("绊流受阻", result.Stop, releasedAt, result.Direction, actor.id, kind: EffectEventKind.Clash);
    }

    internal static bool CanPull(MapBox map, ConstructionWorldScope scope, Actor actor) =>
        actor?.data != null && actor.isAlive() && !actor.isInAir() && actor.position_height == 0f &&
        !actor.under_forces && !actor.isInsideSomething() && !actor.isImmovable() && !actor.mustAvoidGround() &&
        !actor.asset.is_boat && actor.asset.can_be_moved_by_powers &&
        !BodyControlState.IsBusy(actor.id, BodyOccupancy.Stance) && TileIsOpen(TileAt(map, actor.current_position), scope);

    internal static bool TryPull(MapBox map, ConstructionWorldScope scope, Actor caster, Actor target, Vector2 centre,
        out PullResult result)
    {
        result = default;
        if (!CanPull(map, scope, target)) return false;
        Vector2 start = target.current_position, inward = centre - start;
        float distance = inward.magnitude;
        float pull = Mathf.Min(distance - CentreGap, MaxPull * Mathf.Clamp01(target.GetExtend().ForceResponseScale(caster)));
        if (pull < MinPull) return false;
        inward /= distance;
        Vector2 goal = start + inward * pull;
        Vector2 stop = FindStop(map, scope, target, start, goal);
        bool blocked = !stop.Equals(goal);
        if ((stop - start).sqrMagnitude >= MinPull * MinPull)
        {
            target.current_position = stop;
            target.setCurrentTile(TileAt(map, stop));
            target.dirty_current_tile = true;
            target.checkIsInLiquid();
            target.updatePos();
            ConstructedAbilityService.NotifyActorChanged(target);
            stop = target.current_position;
        }
        else stop = start;
        result = new PullResult(start, stop, inward, blocked);
        return true;
    }

    internal readonly struct PullResult(Vector2 start, Vector2 stop, Vector2 direction, bool blocked)
    {
        internal Vector2 Start { get; } = start;
        internal Vector2 Stop { get; } = stop;
        internal Vector2 Direction { get; } = direction;
        internal bool Blocked { get; } = blocked;
        internal float Distance => Vector2.Distance(Start, Stop);
    }

    /// <summary>全程可走时取原终点，遇到阻挡时沿同一方向找最后可到达的位置。</summary>
    /// <param name="actor">正在被短拉的人物。</param>
    /// <param name="start">实际脚下的起点。</param>
    /// <param name="goal">未遇阻前希望到达的终点。</param>
    private static Vector2 FindStop(MapBox map, ConstructionWorldScope scope, Actor actor, Vector2 start, Vector2 goal)
    {
        if (PathIsOpen(map, scope, actor, start, goal)) return goal;

        float open = 0f, closed = 1f;
        for (int check = 0; check < 7; check++)
        {
            float middle = (open + closed) * .5f;
            if (PathIsOpen(map, scope, actor, start, Vector2.Lerp(start, goal, middle))) open = middle;
            else closed = middle;
        }
        return Vector2.Lerp(start, goal, open);
    }

    /// <summary>禁止越过线段碰到的墙格、水域和禁用格，并复用真实模型及屏障检查。</summary>
    /// <param name="actor">实际被拉的人物。</param>
    /// <param name="from">已确认的脚下位置。</param>
    /// <param name="to">本次候选终点。</param>
    private static bool PathIsOpen(MapBox map, ConstructionWorldScope scope, Actor actor, Vector2 from, Vector2 to)
    {
        int left = Mathf.CeilToInt(Mathf.Min(from.x, to.x)) - 1;
        int bottom = Mathf.CeilToInt(Mathf.Min(from.y, to.y)) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(from.x, to.x));
        int top = Mathf.FloorToInt(Mathf.Max(from.y, to.y));
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            double enter = 0d, leave = 1d;
            if (OverlapsCellAxis(from.x, to.x, column, ref enter, ref leave) &&
                OverlapsCellAxis(from.y, to.y, row, ref enter, ref leave) && leave > 0d &&
                !TileIsOpen(map.GetTile(column, row), scope)) return false;
        }

        var terrain = ConstructedAbilityService.BodyTerrain;
        Vector3 start = new(from.x, from.y, terrain?.Sample(from.x, from.y) ?? 0f);
        Vector3 end = new(to.x, to.y, terrain?.Sample(to.x, to.y) ?? 0f);
        float height = SpatialActorPose.Height(actor);
        return BodyLocomotion.CanTranslate(start, end, height, terrain) &&
            ConstructedAbilityService.GroundMovementAllowed(actor, start, end, height);
    }

    /// <summary>求线段与一个地块在单轴上重叠的时段，碰到边角也算。</summary>
    /// <param name="from">线段在本轴的起点。</param>
    /// <param name="to">线段在本轴的终点。</param>
    /// <param name="edge">此地块在本轴的较小边。</param>
    /// <param name="enter">已知最晚进入时点。</param>
    /// <param name="leave">已知最早离开时点。</param>
    private static bool OverlapsCellAxis(double from, double to, int edge, ref double enter, ref double leave)
    {
        if (from == to) return from >= edge && from <= edge + 1d;
        double first = (edge - from) / (to - from), second = (edge + 1d - from) / (to - from);
        enter = System.Math.Max(enter, System.Math.Min(first, second));
        leave = System.Math.Min(leave, System.Math.Max(first, second));
        return enter <= leave;
    }

    /// <summary>只让贴地拉动经过正常可行走且有许可的地块。</summary>
    /// <param name="tile">脚下或路径上触到的格子。</param>
    private static bool TileIsOpen(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.Type is { ground: true, block: false, wall: false, liquid: false, lava: false, damage_units: false } type &&
        type.walk_multiplier > 0f && !tile.isOnFire() && scope?.Allows(AbilityId, tile) != false;

    /// <summary>按正式选点同样的地块边界取脚下位置。</summary>
    /// <param name="point">实际地图坐标。</param>
    private WorldTile TileAt(Vector2 point) => TileAt(Map, point);

    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
