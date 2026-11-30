using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿指定方向合成一高一低两道短刃，只在交锋当拍计算一次普通金伤。</summary>
/// <param name="order">正式受理交来的方向、伤害倍率和世界许可。</param>
/// <param name="span">交点和刃背沿出手方向伸展的比例。</param>
/// <param name="appearance">刃脊的体量和生长时间。</param>
/// <param name="targets">要求全阵只处理一次的目标名单。</param>
internal static class CrossBladesCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CrossBlades", "element_root/iron",
        Cost, Range, 0f)
;

    /// <summary>正式编号、单次灵力与从脚下量起的瞄准距离。</summary>
    internal const string AbilityId = "basic.cross_blades";
    internal const float Cost = 5f, Range = 2.15f, BaseDamage = 22f;

    /// <summary>两道刃在地面投影上的交叉位置，以及凝刃、亮棱和余屑的时间。</summary>
    internal const float Crossing = 1.23f, MeetAt = .215f, EdgeOut = .063f, BreakAfter = .082f, FadeAfter = .325f;
    internal const float ReleaseAt = .135f, RecoverAfter = .143f;
    private const float SeedSize = .045f;

    /// <summary>从窄尾沿棱背走到斜尖，再沿开锋的一面返回。画面和接触共用这些顶点。</summary>
    internal static readonly Vector2[] Outline =
        [new(-1f, -.10f), new(-.64f, -.81f), new(.41f, -1f), new(1f, .03f),
         new(.49f, .86f), new(-.53f, .67f)];

    /// <summary>两道刃各自的可见实体。未遇阻时接触点为空。</summary>
    /// <param name="shape">与画面相同的宽薄实体。</param>
    /// <param name="axis">从窄尾指向刃尖的地图方向。</param>
    /// <param name="stop">刃面首先触及的障碍表面。</param>
    /// <param name="block">真实遮挡的事件名称。</param>
    internal readonly struct Blade(AbilityCapsule shape, Vector2 axis, Vector3 stop, string block)
    {
        /// <summary>与绘制同形的薄实体及它的地图方向。</summary>
        internal readonly AbilityCapsule Shape = shape;
        internal readonly Vector2 Axis = axis;

        /// <summary>实际挡面位置与回报名称。</summary>
        internal readonly Vector3 Stop = stop;
        internal readonly string Block = block;
    }

    /// <summary>记录已确认的碰触及其所在的刃向。</summary>
    /// <param name="point">实际表面位置和高度。</param>
    /// <param name="axis">发生接触的斜刃方向。</param>
    internal readonly struct BladeContact(Vector3 point, Vector2 axis)
    {
        /// <summary>实际触点与刃向。</summary>
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Axis = axis;
    }

    internal static bool Contact(Blade blade, in AbilityCapsule body, MapBox map, Func<WorldTile, bool> allows,
        out BladeContact touch)
    {
        touch = default;
        var shape = blade.Shape;
        if (shape.Prism == null || !shape.Prism.Pose.Bounds().Intersects(AbilityContactIndex.Swept(body, body)) ||
            !AbilityPairSweep.Find(shape, shape, body, body, out _, out Vector3 point, out _) ||
            !allows(TileAt(map, point))) return false;
        touch = new BladeContact(point, blade.Axis);
        return true;
    }

    internal static Blade OpenBlade(bool upper, float size, Vector3 foot, Vector2 forward, float span,
        MapBox map, Kingdom kingdom, long source, Func<WorldTile, bool> allows)
    {
        Vector2 across = new(-forward.y, forward.x);
        float slope = (upper ? -.69f : .73f) / (span * span);
        Vector2 axis = (forward + across * slope).normalized;
        var start = ShapeAt(upper, axis, SeedSize, foot, forward, across, span);
        var end = ShapeAt(upper, axis, size, foot, forward, across, span);
        Bounds sweep = AbilityContactIndex.Swept(start, end);
        float limit = 1f;
        Vector3 stop = default;
        string block = null;
        for (int row = Mathf.CeilToInt(sweep.min.y) - 1; row <= Mathf.FloorToInt(sweep.max.y); row++)
        for (int column = Mathf.CeilToInt(sweep.min.x) - 1; column <= Mathf.FloorToInt(sweep.max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (allows(tile) && tile.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                tile.building?.isAlive() != true) continue;
            Vector3 centre = new(column + .5f, row + .5f, sweep.center.z);
            var wall = new AbilityCapsule(0, centre, centre, 0f, null,
                halfExtents: new Vector3(.5f, .5f, sweep.extents.z + .01f));
            if (!AbilityPairSweep.Find(start, end, wall, wall, out float at, out Vector3 point, out _) ||
                at >= limit) continue;
            limit = at;
            stop = point;
            block = "交刃墙挡";
        }
        if (ConstructedAbilityService.TryClipCrossBlades(start, end, kingdom, source,
                out float shieldAt, out Vector3 shieldPoint) && shieldAt <= limit)
        {
            limit = shieldAt;
            stop = shieldPoint;
            block = "交刃屏障挡";
        }
        var shape = block == null ? end : limit <= .01f ? default : start.At(end, limit - .006f);
        return new Blade(shape, axis, stop, block);
    }

    /// <summary>用实际角度、长度和高低位置放置同一个刃面轮廓。</summary>
    /// <param name="upper">是否取相对较高的一刃。</param>
    /// <param name="axis">沿地图的刃长方向。</param>
    /// <param name="size">刃从脚前向外打开的比例。</param>
    private static AbilityCapsule ShapeAt(bool upper, Vector2 axis, float size, Vector3 foot, Vector2 forward,
        Vector2 across, float span)
    {
        Vector2 side = new(-axis.y, axis.x);
        Vector2 centre = (Vector2)foot + forward * (Crossing * size * span) +
            across * ((upper ? .28f : -.27f) * (1f - size));
        Vector3 position = new(centre.x, centre.y, foot.z + (upper ? .60f : .37f));
        var frame = Matrix4x4.identity;
        frame.SetColumn(0, (Vector3)axis * ((upper ? .96f : 1.01f) * size * span));
        frame.SetColumn(1, Vector3.forward * (.085f * size));
        frame.SetColumn(2, ((Vector3)side * (upper ? .195f : .18f) + Vector3.forward * (upper ? -.055f : .045f)) * size);
        frame.SetColumn(3, new Vector4(position.x, position.y, position.z, 1f));
        return new AbilityCapsule(0, position, position, 0f, null, prism: new AbilityPrism(Outline, frame));
    }

    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, bool right, float warmup, float after)
    {
        if (renderer.sprite == null) return false;
        Vector2 across = new(-forward.y, forward.x);
        float load = Mathf.SmoothStep(0f, 1f, warmup / ReleaseAt) * (1f - Mathf.InverseLerp(ReleaseAt, MeetAt, warmup));
        float drive = Mathf.InverseLerp(ReleaseAt, MeetAt, warmup) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, after) / RecoverAfter));
        Vector2 lean = forward * (.21f * drive - .115f * load) + across * (.056f * load);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(lean.x, lean.y, -.055f * load - .04f * drive),
            renderer.sprite.bounds.size.y * scale * .62f, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    private static WorldTile TileAt(MapBox map, Vector2 point) => map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
