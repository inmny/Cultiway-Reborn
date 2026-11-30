using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在选中的地面聚光，停住片刻后沿固定的四条短射线同时结算一次阳伤。</summary>
/// <param name="order">正式受理的作用倍率和任务范围。</param>
/// <param name="spread">射线展宽程度，展宽时会缩短射线。</param>
/// <param name="appearance">随蓄势长高的棱镜外观。</param>
/// <param name="targets">可选的整阵人物去重记录。</param>
internal static partial class PrismBurstCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.PrismBurst", "element_root/pos",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = static (_, target) => CanFormAt(World.world, target.Position, target),
        AlsoCheckDefaultAim = true,
    };

    /// <summary>公共入口使用的法术编号。</summary>
    internal const string AbilityId = "basic.prism_burst";

    /// <summary>一次施放的灵力费用和从施术者到亮结的最远距离。</summary>
    internal const float Cost = 5f, Range = 5f;

    /// <summary>无遮挡射线的长度和半宽，单位为地块。</summary>
    internal const float Length = 1.25f, HalfWidth = .20f;

    /// <summary>亮结聚拢、爆开和爆开后光末退尽的世界秒数。</summary>
    internal const float GatherFor = .14f, BurstAt = .40f, FadeFor = .25f;

    /// <summary>短射线的查挡高度，以及交给通常减伤和护盾处理的阳伤。</summary>
    internal const float RayHeight = .18f, BaseDamage = 16f;

    /// <summary>一支射线的方向、实际长度和最先碰到的挡面。</summary>
    /// <param name="direction">从亮结往外的方向。</param>
    /// <param name="reach">截短之后的长度。</param>
    /// <param name="halfWidth">本支的实际半宽。</param>
    /// <param name="stop">原版地面坐标中的实际挡点。</param>
    /// <param name="block">挡点的实录名称，无挡面时为空。</param>
    internal readonly struct Ray(Vector2 direction, float reach, float halfWidth, Vector3 stop, string block)
    {
        /// <summary>固定朝向、实际长度和最早挡点。</summary>
        internal readonly Vector2 Direction = direction;
        internal readonly float Reach = reach;
        internal readonly float HalfWidth = halfWidth;
        internal readonly Vector3 Stop = stop;
        internal readonly string Block = block;

        /// <summary>垂直于射线的地图方向。</summary>
        internal Vector2 Side => new(-Direction.y, Direction.x);

        /// <summary>确定位置仍在这一条射线的实际长宽内。</summary>
        /// <param name="along">离亮结的前向距离。</param>
        /// <param name="across">离射线中线的横向距离。</param>
        internal bool Contains(float along, float across) =>
            Reach > 0f && along >= 0f && along <= Reach && Mathf.Abs(across) <= HalfWidth;
    }

    /// <summary>固定一处真实触点的画面反馈。</summary>
    /// <param name="rayIndex">造成接触的射线。</param>
    /// <param name="offset">该点相对亮结的地面坐标。</param>
    internal readonly struct Glint(int rayIndex, Vector2 offset)
    {
        /// <summary>触点所属的射线和相对亮结的位置。</summary>
        internal readonly int RayIndex = rayIndex;
        internal readonly Vector2 Offset = offset;
    }

    internal static bool PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, float age)
    {
        if (renderer.sprite == null || age >= .16f) return false;

        float lean = age < 0f
            ? -.13f * Mathf.SmoothStep(0f, 1f, time / GatherFor)
            : .18f * (1f - Mathf.SmoothStep(0f, 1f, age / .16f));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        Vector2 shift = forward * (shoulder * lean);
        bool right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, 0f), shoulder,
            renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    internal static Ray Trace(MapBox map, in ActiveAbilityTarget order, Kingdom kingdom, long source,
        Vector2 centre, Vector2 direction, float rayLength, float rayHalfWidth)
    {
        Vector3 start = new(centre.x, centre.y, RayHeight);
        Vector3 end = start + (Vector3)(direction * rayLength);
        Vector3 side = new Vector3(-direction.y, direction.x, 0f) * rayHalfWidth;
        var from = new AbilityCapsule(0, start - side, start + side, 0f, null);
        var to = new AbilityCapsule(0, end - side, end + side, 0f, null);
        Bounds area = AbilityContactIndex.Swept(from, to);
        Vector3 low = area.min, high = area.max;
        float first = float.PositiveInfinity;
        Vector3 stop = default;
        string block = null;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            if (IsOpen(map.GetTile(column, row), order)) continue;
            Vector3 position = new(column + .5f, row + .5f, RayHeight);
            var wall = new AbilityCapsule(0, position, position, 0f, null, halfExtents: Vector3.one * .5f);
            if (!AbilityPairSweep.Find(from, to, wall, wall, out float at, out Vector3 point, out _) ||
                at >= first) continue;

            first = at;
            stop = point;
            block = "迸光墙挡";
        }

        if (ConstructedAbilityService.TryClipCrossBlades(from, to, kingdom, source,
                out float barrierAt, out Vector3 barrier) && barrierAt < first)
        {
            first = barrierAt;
            stop = barrier;
            block = "迸光屏障挡";
        }

        return new Ray(direction, rayLength * Mathf.Clamp01(first), rayHalfWidth, stop, block);
    }

    /// <summary>重叠处取离脚点最近的一条中线，每个脚点只返回一支射线。</summary>
    /// <param name="offset">实际脚点相对亮结的位置。</param>
    internal static int FindRay(Ray[] rays, Vector2 offset)
    {
        int winner = -1;
        float nearest = float.PositiveInfinity;
        for (int index = 0; index < rays.Length; index++)
        {
            Ray ray = rays[index];
            float along = Vector2.Dot(offset, ray.Direction), across = Mathf.Abs(Vector2.Dot(offset, ray.Side));
            if (across >= nearest || !ray.Contains(along, across) || ray.Block != null && along >= ray.Reach)
                continue;

            winner = index;
            nearest = across;
        }
        return winner;
    }

    /// <summary>确认亮结所在处仍是任务允许的开放实地。</summary>
    /// <param name="map">施放所在的地图。</param>
    /// <param name="point">点中的地面位置。</param>
    /// <param name="order">正式请求的任务范围。</param>
    internal static bool CanFormAt(MapBox map, Vector2 point, in ActiveAbilityTarget order)
    {
        WorldTile tile = TileAt(map, point);
        return order.WorldScope?.IsValid() != false && IsOpen(tile, order) &&
            tile.Type is { ground: true, liquid: false };
    }

    /// <summary>取得原版地图上的实际地块。</summary>
    /// <param name="map">当前地图。</param>
    /// <param name="point">地图位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>光经过的位置须无硬地格、活建筑或任务边界。</summary>
    /// <param name="tile">要检查的地块。</param>
    /// <param name="order">正式请求的任务限制。</param>
    internal static bool IsOpen(WorldTile tile, in ActiveAbilityTarget order) =>
        tile?.Type is { block: false, wall: false, mountains: false } && tile.top_type?.wall != true &&
        tile.building?.isAlive() != true && order.WorldScope?.Allows(AbilityId, tile) != false;
}
