using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>锁定近处地面，四块贴地晶片各自向心扫过，靠近后同时压碎。</summary>
/// <param name="order">正式施放的伤害倍率和世界范围。</param>
/// <param name="shardWidth">晶片垂直于行进方向的宽度倍率。</param>
/// <param name="appearance">远景晶脊的放大与生长速度。</param>
/// <param name="targets">整阵只允许同一人受击一次时的共用名单。</param>
internal static class InwardCrystalCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.InwardCrystal", "element_root/entropy",
        Cost, Range, 0f,
ActiveAbilityTargetMode.Point)
    {
        AimRule = static (_, aim) => CanForm(World.world, aim.Position, aim),
        AlsoCheckDefaultAim = true,
    };

    /// <summary>供基础法术登记的编号、灵力和选点距离。</summary>
    internal const string AbilityId = "basic.inward_crystal";
    internal const float Cost = 5f, Range = 4f;

    /// <summary>凝片、向心压拢和碎屑退尽的时间，单位为世界秒。</summary>
    internal const float ReleaseAt = .14f, CrushAt = .35f, FadeFor = .23f;

    /// <summary>巨相留出立棱、贴地合拢和碎屑落回地面的时间。</summary>
    internal const float GrandReleaseAt = .31f, GrandCrushAt = .68f, GrandFadeFor = .38f;

    /// <summary>晶片中心从外缘走到内尖交叠处。贴地范围只碰得到低于晶片底面的脚。</summary>
    internal const float Outer = 1.4f, Inner = .30f, FootHeight = .12f, Damage = 16f;

    internal static Shard[] CreateShards() =>
    [
        new([new(-.43f, -.05f), new(-.17f, -.22f), new(.27f, -.19f), new(.38f, .03f),
            new(.12f, .23f), new(-.19f, .16f)]),
        new([new(-.40f, .04f), new(-.18f, -.18f), new(.21f, -.24f), new(.36f, -.03f),
            new(.20f, .18f), new(-.12f, .20f)]),
        new([new(-.44f, .01f), new(-.23f, -.21f), new(.23f, -.17f), new(.32f, .07f),
            new(.07f, .23f), new(-.22f, .17f)]),
        new([new(-.41f, -.04f), new(-.07f, -.23f), new(.29f, -.15f), new(.40f, .04f),
            new(.13f, .18f), new(-.17f, .21f)])
    ];

    /// <summary>一块晶片的地表轮廓和实际位置，碎开后保存落点与来向供绘制读取。</summary>
    /// <param name="outline">以向外和侧边为轴的凸形轮廓，单位为地块。</param>
    internal sealed class Shard(Vector2[] outline)
    {
        /// <summary>共用轮廓、向外轴以及晶片中心。</summary>
        internal readonly Vector2[] Outline = outline;
        internal Vector2 Outward, Position;

        /// <summary>碎裂的真实位置、高度和时间。未碎裂时刻为负。</summary>
        internal Vector3 BreakPoint;
        internal Vector2 AwayFromBlock;
        internal float BrokenAt = -1f;

        /// <summary>垂直于行进方向的地面轴。</summary>
        internal Vector2 Side => new(-Outward.y, Outward.x);

        /// <summary>把轮廓沿地面轴铺开，限定会碰到的脚位高度。</summary>
        /// <param name="position">晶片的地面中心。</param>
        internal AbilityCapsule At(Vector2 position)
        {
            Vector3 middle = new(position.x, position.y, (FootHeight - .04f) * .5f);
            var frame = Matrix4x4.identity;
            frame.SetColumn(0, (Vector3)Outward);
            frame.SetColumn(1, Vector3.forward * ((FootHeight + .04f) * .5f));
            frame.SetColumn(2, (Vector3)Side);
            frame.SetColumn(3, new Vector4(middle.x, middle.y, middle.z, 1f));
            return new AbilityCapsule(0, middle, middle, 0f, null, prism: new AbilityPrism(Outline, frame));
        }
    }

    internal static float FirstBlock(in AbilityCapsule first, in AbilityCapsule last, MapBox map,
        in ActiveAbilityTarget order, Kingdom kingdom, long source, out Vector3 point, out Vector2 away,
        out string phase)
    {
        Bounds swept = AbilityContactIndex.Swept(first, last);
        Vector3 low = swept.min, high = swept.max;
        float limit = float.PositiveInfinity;
        point = default;
        away = default;
        phase = null;
        for (int row = Mathf.CeilToInt(low.y) - 1; row <= Mathf.FloorToInt(high.y); row++)
        for (int column = Mathf.CeilToInt(low.x) - 1; column <= Mathf.FloorToInt(high.x); column++)
        {
            if (IsOpen(map.GetTile(column, row), order)) continue;
            Vector3 cell = new(column + .5f, row + .5f, 0f);
            var wall = new AbilityCapsule(0, cell, cell, 0f, null, halfExtents: new Vector3(.5f, .5f, 1f));
            if (!AbilityPairSweep.Find(first, last, wall, wall, out float fraction, out Vector3 touch, out _) ||
                fraction >= limit) continue;

            Vector2 fromCell = (Vector2)(touch - cell);
            away = Mathf.Abs(fromCell.x) >= Mathf.Abs(fromCell.y)
                ? new Vector2(fromCell.x < 0f ? -1f : 1f, 0f)
                : new Vector2(0f, fromCell.y < 0f ? -1f : 1f);
            Vector2 face = (Vector2)cell + away * .5f + new Vector2(
                away.x == 0f ? Mathf.Clamp(fromCell.x, -.5f, .5f) : 0f,
                away.y == 0f ? Mathf.Clamp(fromCell.y, -.5f, .5f) : 0f);
            point = new Vector3(face.x, face.y, Mathf.Clamp(touch.z, 0f, FootHeight));
            limit = fraction;
            phase = "合晶墙挡";
        }

        if (ConstructedAbilityService.TryClipCrossBlades(first, last, kingdom, source,
                out float barrierAt, out Vector3 barrier) && barrierAt < limit)
        {
            limit = barrierAt;
            point = barrier;
            away = ((Vector2)(first.A - last.A)).normalized;
            phase = "合晶屏障挡";
        }

        return limit;
    }

    /// <summary>用脚点参与已有扫掠，缝边只按晶片本身的宽度计算。</summary>
    /// <param name="point">带高度的脚位。</param>
    internal static AbilityCapsule PointAt(Vector3 point) => new(0, point, point, 0f, null);

    /// <summary>用原版实际世界坐标找到地块。</summary>
    /// <param name="map">本次施放的地图。</param>
    /// <param name="point">要核对的位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>地面、覆盖层、建筑和任务边界共同决定晶片能否通过。</summary>
    /// <param name="tile">当前被检查的地块。</param>
    /// <param name="order">正式施放的世界范围。</param>
    private static bool IsOpen(WorldTile tile, in ActiveAbilityTarget order) =>
        tile?.Type is { ground: true, liquid: false, block: false, wall: false, mountains: false } &&
        tile.top_type?.wall != true && tile.building?.isAlive() != true &&
        order.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>落点必须仍在本次允许作用的开放地面上。</summary>
    /// <param name="map">本次施放的地图。</param>
    /// <param name="point">想要压碎的中心。</param>
    /// <param name="order">正式施放的世界范围。</param>
    internal static bool CanForm(MapBox map, Vector2 point, in ActiveAbilityTarget order) =>
        map != null && order.WorldScope?.IsValid() != false && IsOpen(TileAt(map, point), order);
}
