using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以施放时的脚点压出焰环，火唇翻到峰值时结算一次贴地火伤。</summary>
/// <param name="order">本次施放的倍率、交战对象及地图许可。</param>
internal sealed partial class FlameRingCast(ActiveAbilityTarget order) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FlameRing", "element_root/fire",
        Cost, 0f, OuterRadius, Create, ActiveAbilityTargetMode.Self);

    /// <summary>供基础法术表和实录使用的编号。</summary>
    internal const string AbilityId = "basic.flame_ring";

    /// <summary>支付灵力，及从固定脚点量出的环带内外半径。</summary>
    internal const float Cost = 6f, InnerRadius = 2.65f, OuterRadius = 3.65f;

    /// <summary>压火、上折和峰值后收势所需的世界秒数。</summary>
    internal const float PressTime = .14f, RiseTime = .10f, FinishAfter = .23f;

    /// <summary>交给正常抗性和护盾结算的基础火伤。</summary>
    internal const float BaseDamage = 20f;

    /// <summary>施放受理时的脚点与敌我关系。</summary>
    private Vector2 centre;
    private CombatTargeting.CastEnemies enemies;

    /// <summary>本次施放持有的三层画布。</summary>
    private FlameRingDrawing drawing;

    /// <summary>真实起翻、结算时点及最近一次推进的世界秒数。</summary>
    private float time, riseAt = -1f, hitAt = -1f;

    /// <summary>等待普通伤害系统确认的接触数及余火收势标记。</summary>
    private int pending;
    private bool folding, stopped;

    /// <summary>已经起翻的焰环在结算后可以自行收完。</summary>
    protected override bool SurvivesSource => hitAt >= 0f;

    /// <summary>从本人当前脚点发起，地块须在本次施放许可内。</summary>
    /// <param name="input">正式入口给出的施术者。</param>
    /// <param name="request">正式入口给出的施放要求。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget request) =>
        Allows(World.world, input.Source.current_position, request) ? new FlameRingCast(request) : null;

    /// <summary>按实际脚点固定画层与环带。</summary>
    /// <param name="input">正式施放入口给出的来源和交战阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = SpatialActorPose.Foot(Source);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        drawing = Own(new FlameRingDrawing(Root, unchecked((int)Id)));
        Draw();
        Report("焰环压红", centre, 0f, Vector2.zero, kind: EffectEventKind.Preparing, strength: OuterRadius);
    }

    /// <summary>依次推进压红、上折、接地结算和内塌，各拍使用实际世界时间。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (hitAt < 0f)
        {
            if (!Allows(Map, centre, order))
            {
                Cancel();
                return;
            }

            if (riseAt < 0f && time >= PressTime)
            {
                riseAt = time;
                Report("焰环上折", centre, time, Vector2.zero, kind: EffectEventKind.Released);
            }
            if (riseAt >= 0f && time - riseAt >= RiseTime)
            {
                hitAt = time;
                Strike();
            }
        }

        if (hitAt >= 0f && time - hitAt >= .04f && !folding)
        {
            folding = true;
            Report("焰环内塌", centre, time, Vector2.zero, kind: EffectEventKind.Recovering);
        }
        if (hitAt >= 0f && time - hitAt >= FinishAfter && pending == 0)
        {
            Report("焰环收尽", centre, time, Vector2.zero, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        Draw();
    }

    /// <summary>以旧施放的固定脚点和实际阶段时间提交画面。</summary>
    private void Draw() => drawing.Draw(Map, centre, Vector2.right, Vector3.one, time,
        Mathf.Clamp01(time / PressTime), riseAt < 0f ? 0f : Mathf.Clamp01((time - riseAt) / RiseTime),
        hitAt < 0f ? 0f : time - hitAt);

    /// <summary>只在峰值当拍检查敌人脚点、高度、地块许可和沿途的墙。</summary>
    private void Strike()
    {
        Report("焰环翻起", centre, hitAt, Vector2.zero, kind: EffectEventKind.Active, strength: OuterRadius);
        var damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Fire, damageOrigin: order.RuntimeData.DamageOrigin);
        if (!(damage.Damage > 0f)) return;

        var ring = new FlameRingFootprint(centre, Vector2.right, Vector2.one);
        foreach (var (target, foot, outward, blocked) in ring.Contacts(Map, enemies, point => Allows(Map, point, order)))
        {
            if (blocked)
            {
                Report("焰环墙挡", foot, hitAt, outward, target, kind: EffectEventKind.Clash);
                continue;
            }

            if (!CombatDamageEffects.QueueContact(damage, target, foot, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                    Report("焰环受伤", foot, hitAt, outward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage);
                else if (result.ShieldAbsorbed > 0f)
                    Report("焰环护盾吸收", foot, hitAt, outward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed);
            })) continue;

            pending++;
            Report("焰环触敌", foot, hitAt, outward, target, kind: EffectEventKind.Contact);
        }
    }

    /// <summary>核对当下的世界许可与脚点所在格。</summary>
    /// <param name="map">本次施放的世界。</param>
    /// <param name="point">要核对的脚点。</param>
    /// <param name="request">带有世界许可的请求。</param>
    private static bool Allows(MapBox map, Vector2 point, in ActiveAbilityTarget request) =>
        request.WorldScope?.IsValid() != false && FlameRingFootprint.TileAt(map, point) is { } tile &&
        request.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>提前退出时记下中止，画层由共用施放入口回收。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Report("焰环中止", centre, time, Vector2.zero, kind: EffectEventKind.Interrupted);
    }
}

/// <summary>原版焰环的环带和墙面判定，供画面与实际接触共同使用。</summary>
/// <param name="centre">当前环心的地图坐标。</param>
/// <param name="forward">环带的前向单位方向。</param>
/// <param name="size">环带的横向、前向倍率。</param>
internal readonly struct FlameRingFootprint(Vector2 centre, Vector2 forward, Vector2 size)
{
    /// <summary>把本地方向上的大小换算为指定地图方向的半径倍率。</summary>
    /// <param name="direction">由环心朝外的地图单位方向。</param>
    internal float ScaleAlong(Vector2 direction)
    {
        if (size.x == size.y) return size.x;
        float side = Vector2.Dot(direction, new Vector2(-forward.y, forward.x)) / size.x;
        float ahead = Vector2.Dot(direction, forward) / size.y;
        return 1f / Mathf.Sqrt(side * side + ahead * ahead);
    }

    /// <summary>按人物编号依次返回真实脚点或实际挡住该方向的墙面。</summary>
    /// <param name="map">本次施放的地图。</param>
    /// <param name="enemies">本次施放的敌我范围。</param>
    /// <param name="allows">该脚点是否在本次施放许可内。</param>
    internal IEnumerable<(long Target, Vector3 Point, Vector2 Direction, bool Blocked)> Contacts(
        MapBox map, CombatTargeting.CastEnemies enemies, Func<Vector2, bool> allows)
    {
        float reach = FlameRingCast.OuterRadius * Mathf.Max(size.x, size.y);
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, reach, enemies)
                     .Distinct().OrderBy(actor => actor.id))
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            Vector2 delta = (Vector2)foot - centre;
            float distance = delta.magnitude;
            if (distance == 0f) continue;
            Vector2 direction = delta / distance;
            float scale = ScaleAlong(direction);
            if (distance < FlameRingCast.InnerRadius * scale ||
                distance > FlameRingCast.OuterRadius * scale || actor.isInAir() || foot.z > .0001f ||
                actor.isAffectedByLiquid() || actor.asset.is_boat || TileAt(map, foot)?.Type.ground != true ||
                !allows(foot)) continue;

            if (FindWall(map, direction, distance, out float wallDistance))
                yield return (actor.id, centre + direction * wallDistance, direction, true);
            else
                yield return (actor.id, foot, direction, false);
        }
    }

    /// <summary>沿地面找首先触及的真实墙格，贴到格边或格角也算挡住。</summary>
    /// <param name="map">本次施放的地图。</param>
    /// <param name="direction">从固定圆心出发的单位方向。</param>
    /// <param name="reach">这条线需要检查到的距离。</param>
    /// <param name="distance">墙面距离，无墙时等于线长。</param>
    internal bool FindWall(MapBox map, Vector2 direction, float reach, out float distance)
    {
        Vector2 end = centre + direction * reach;
        Vector2 low = Vector2.Min(centre, end), high = Vector2.Max(centre, end);
        var ray = new Ray(centre, direction);
        distance = reach;
        bool blocked = false;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile == null || tile.Type is not ({ block: true } or { wall: true }) &&
                tile.top_type is not ({ block: true } or { wall: true })) continue;

            var wall = new Bounds(new Vector3(column + .5f, row + .5f), Vector3.one);
            float touch = 0f;
            if ((!wall.Contains(centre) && !wall.IntersectRay(ray, out touch)) || touch > distance) continue;
            distance = touch;
            blocked = true;
        }
        return blocked;
    }

    /// <summary>读取实际脚点所在的原版地块。</summary>
    /// <param name="map">本次施放的世界。</param>
    /// <param name="point">地面位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
