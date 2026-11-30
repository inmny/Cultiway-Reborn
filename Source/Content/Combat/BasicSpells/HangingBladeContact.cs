using System;
using Cultiway.Core.Skills;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.HangingBladeCast;

namespace Cultiway.Content.Combat.BasicSpells
{
    /// <summary>以同一短刃宽度求接地线、墙顶和下坠的剑身。</summary>
    internal static class HangingBladeContact
    {
        /// <summary>从平直刃口到收窄剑肩的实际外形。</summary>
        private static readonly Vector2[] BladeOutline =
        [
            new(-HalfSpan, 0f), new(HalfSpan, 0f),
            new(HalfSpan * ShoulderRatio, BladeHeight), new(-HalfSpan * ShoulderRatio, BladeHeight)
        ];

        /// <summary>本次点选所覆盖的完整地面窄带。</summary>
        /// <param name="centre">固定的点选位置。</param>
        internal static Rect Footprint(Vector2 centre, float span = HalfSpan, float width = HalfWidth) =>
            Rect.MinMaxRect(centre.x - span, centre.y - width, centre.x + span, centre.y + width);

        /// <summary>读取刃线所在的地面，原版平地使用零高度。</summary>
        /// <param name="point">要核对的地面位置。</param>
        internal static float GroundAt(Vector2 point) =>
            Skills.ConstructedAbilityService.BodyTerrain?.Sample(point.x, point.y) ?? 0f;

        /// <summary>只有原版可站立的实地承接地面伤害。</summary>
        /// <param name="map">当前世界。</param>
        /// <param name="point">需要核对的脚位。</param>
        internal static bool IsOpenGround(MapBox map, Vector2 point) =>
            WallSparkContact.TileAt(map, point) is { Type: { ground: true, liquid: false, lava: false } } tile &&
            !IsWall(tile);

        /// <summary>点选中心须为实地或墙，整个窄带须在可用的格子内。</summary>
        /// <param name="map">当前世界。</param>
        /// <param name="centre">点选位置。</param>
        /// <param name="scope">本次任务许可。</param>
        internal static bool Allows(MapBox map, Vector2 centre, ConstructionWorldScope scope,
            float span = HalfSpan, float width = HalfWidth)
        {
            WorldTile tile = map == null ? null : WallSparkContact.TileAt(map, centre);
            if (tile == null || !IsWall(tile) && tile.Type is not { ground: true, liquid: false, lava: false })
                return false;
            Rect band = Footprint(centre, span, width);
            for (int row = Mathf.FloorToInt(band.yMin); row <= Mathf.FloorToInt(band.yMax); row++)
            for (int column = Mathf.FloorToInt(band.xMin); column <= Mathf.FloorToInt(band.xMax); column++)
            {
                WorldTile covered = map.GetTile(column, row);
                if (covered == null || scope?.Allows(AbilityId, covered) == false) return false;
            }
            return true;
        }

        /// <summary>在垂直行程下方找最高的墙顶，取墙顶与实际刃线重叠处的触点。</summary>
        /// <param name="map">本次施放的世界。</param>
        /// <param name="centre">固定的刃线中点。</param>
        /// <param name="wall">首次接触的是墙顶。</param>
        internal static Vector3 Surface(MapBox map, Vector2 centre, out bool wall,
            float span = HalfSpan, float width = HalfWidth)
        {
            Vector3 surface = new(centre.x, centre.y, GroundAt(centre));
            wall = false;
            Rect band = Footprint(centre, span, width);
            for (int row = Mathf.FloorToInt(band.yMin); row <= Mathf.FloorToInt(band.yMax); row++)
            for (int column = Mathf.FloorToInt(band.xMin); column <= Mathf.FloorToInt(band.xMax); column++)
            {
                WorldTile tile = map.GetTile(column, row);
                if (tile == null || !IsWall(tile)) continue;
                Vector2 point = new(Mathf.Clamp(centre.x, column, column + 1f),
                    Mathf.Clamp(centre.y, row, row + 1f));
                Vector2? heights = tile.top_type?.wall == true
                    ? Skills.ConstructedAbilityService.BodyWallHeights?.Invoke(tile) : null;
                float high = heights?.y ??
                    GroundAt(point) + Mathf.Max(tile.Type.block_height, tile.top_type?.block_height ?? 0f);
                if (high < surface.z || high == surface.z && wall &&
                    (point - centre).sqrMagnitude >= ((Vector2)surface - centre).sqrMagnitude) continue;
                surface = new Vector3(point.x, point.y, high);
                wall = true;
            }
            return surface;
        }

        /// <summary>原版墙、实心地块和山体使用原版的阻挡属性。</summary>
        /// <param name="tile">需要确定材质的实际格子。</param>
        private static bool IsWall(WorldTile tile) =>
            tile.Type is { wall: true } or { block: true } or { mountains: true } ||
            tile.top_type is { wall: true } or { block: true };

        /// <summary>剑身按同一刃口、剑肩和厚度构成竖直铁块。</summary>
        /// <param name="centre">刃线的地面位置。</param>
        /// <param name="edge">最下方刃口的绝对高度。</param>
        internal static AbilityCapsule Blade(Vector2 centre, float edge, Vector3? size = null)
        {
            Vector3 origin = new(centre.x, centre.y, edge);
            Matrix4x4 pose = Matrix4x4.TRS(origin, Quaternion.identity,
                Vector3.Scale(new Vector3(1f, HalfWidth, 1f), size ?? Vector3.one));
            return new AbilityCapsule(0, origin, origin, 0f, "iron", prism: new AbilityPrism(BladeOutline, pose));
        }
    }
}

namespace Cultiway.Content.Skills
{
    /// <summary>悬剑沿用正式共同屏障的空间、敌我和剩余容量。</summary>
    public sealed partial class ConstructedAbilityService
    {
        /// <summary>确认这一段的首个屏障接触并消耗该屏障一次容量。</summary>
        /// <param name="from">下坠前的绝对世界剑身。</param>
        /// <param name="to">下坠后的绝对世界剑身，已裁到墙面或地面。</param>
        /// <param name="kingdom">实际攻击阵营。</param>
        /// <param name="source">真实施术者编号。</param>
        /// <param name="force">交由共同屏障处理的冲击量。</param>
        /// <param name="at">本段的接触比例。</param>
        /// <param name="point">换回原版相对地面高度的实际触点。</param>
        internal static bool TryStopHangingBlade(in AbilityCapsule from, in AbilityCapsule to,
            Kingdom kingdom, long source, float force, out float at, out Vector3 point)
        {
            if (!ReadHangingBladeBarrier(from, to, kingdom, source, out at, out point, out Action<float> confirm))
                return false;
            confirm(force);
            return true;
        }

        internal static bool ReadHangingBladeBarrier(in AbilityCapsule from, in AbilityCapsule to,
            Kingdom kingdom, long source, out float at, out Vector3 point, out Action<float> confirm)
        {
            at = 0f;
            point = default;
            confirm = null;
            if (barriers.Count == 0 ||
                !FindBarrier(from, to, kingdom, source, null, false, out var wall, out at, out point, out _))
                return false;

            Vector3 absolute = point;
            confirm = force => ConsumeBarrier(wall, force, absolute);
            point.z -= BodyTerrain?.Sample(point.x, point.y) ?? 0f;
            return true;
        }
    }
}
