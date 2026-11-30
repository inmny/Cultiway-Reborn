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

/// <summary>沿点击方向发一枚短针，按实际墙面反弹。</summary>
/// <param name="order">正式施放的伤害倍率和任务范围。</param>
/// <param name="size">针身的尺寸倍率。短针较轻，可以多折一次。</param>
/// <param name="appearance">配方选用的巨相画法。</param>
internal static class RicochetNeedleCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RicochetNeedle", "element_root/iron",
        Cost, Range, 0f,
ActiveAbilityTargetMode.Point)
;

    /// <summary>公共登记使用的编号。</summary>
    internal const string AbilityId = "basic.ricochet_needle";

    /// <summary>一次受理消耗的灵力与可点选距离。</summary>
    internal const float Cost = 5f, Range = 7f;

    /// <summary>针身的实际全长和半宽，碰撞和绘制共用。</summary>
    internal const float Length = .90f;
    internal const float Radius = .14f;

    /// <summary>起手、离手和回正时点，以及飞行速度与离手时的探出距离。</summary>
    internal const float ReleaseAt = .12f, RecoverAt = .29f, Speed = 12f, LaunchLead = .18f;

    /// <summary>标准减伤和护盾结算前的一次金伤。</summary>
    internal const float BaseDamage = 12f;

    /// <summary>飞行可能先被人体、原版墙、岸边、任务范围或地图边缘截断。</summary>
    internal enum End { Open, Enemy, Wall, Solid, Shore, Scope, MapEdge, Spent }

    /// <summary>本段最早的接触时间、实际表面点、朝外面法线及受击人。</summary>
    /// <param name="fraction">本段内的相对时间。</param><param name="point">实际表面位置。</param>
    /// <param name="reason">截断路径的原因。</param><param name="normal">墙面的朝外法线。</param>
    /// <param name="target">实际接触的人物编号。</param>
    internal readonly struct Meeting(float fraction, Vector3 point, End reason, Vector2 normal = default, long target = 0)
    {
        /// <summary>本段碰到目标的相对时间。</summary>
        internal readonly float Fraction = fraction;
        /// <summary>实际表面上的接触位置。</summary>
        internal readonly Vector3 Point = point;
        /// <summary>最先使路径变化的原因。</summary>
        internal readonly End Reason = reason;
        /// <summary>实际墙面向外的方向。</summary>
        internal readonly Vector2 Normal = normal;
        /// <summary>有触身时为实际人物编号。</summary>
        internal readonly long Target = target;
    }

    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 aimDirection, float time)
    {
        if (time >= RecoverAt || renderer.sprite == null) return false;
        float pull = Mathf.InverseLerp(0f, .07f, time) * (1f - Mathf.InverseLerp(.07f, ReleaseAt, time));
        float push = Mathf.InverseLerp(.08f, ReleaseAt, time) *
            (1f - PixelMotion.EaseOut(Mathf.InverseLerp(ReleaseAt, RecoverAt, time)));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .54f;
        bool right = Mathf.Abs(aimDirection.x) > .01f ? aimDirection.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, (Vector3)aimDirection * (.15f * push - .08f * pull),
            shoulder, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    internal static Meeting FindLimits(in AbilityCapsule first, in AbilityCapsule last, Bounds bounds, MapBox map,
        Func<WorldTile, bool> allows, float radius)
    {
        var nearest = new Meeting(float.PositiveInfinity, default, End.Open);
        int left = Mathf.Max(0, Mathf.FloorToInt(bounds.min.x));
        int right = Mathf.Min(MapBox.width - 1, Mathf.FloorToInt(bounds.max.x));
        int bottom = Mathf.Max(0, Mathf.FloorToInt(bounds.min.y));
        int top = Mathf.Min(MapBox.height - 1, Mathf.FloorToInt(bounds.max.y));
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            WorldTile tile = map.GetTileSimple(column, row);
            bool outside = !allows(tile);
            if (!outside && !tile.Type.liquid) continue;
            Vector3 middle = new(column + .5f, row + .5f, first.A.z);
            var cell = new AbilityCapsule(0, middle, middle, 0f, null, halfExtents: new Vector3(.5f, .5f, radius));
            if (!AbilityPairSweep.Find(first, last, cell, cell, out float at, out _, out _) || at >= nearest.Fraction)
                continue;
            AbilityBoxContact.Distance(first, last, cell, cell, at, out _, out Vector3 point);
            nearest = new Meeting(at, point, outside ? End.Scope : End.Shore);
        }
        return nearest;
    }

    internal static Meeting FindWall(in AbilityCapsule first, in AbilityCapsule last, Bounds bounds, Meeting nearest,
        MapBox map, Vector2 direction, List<int> faces)
    {
        foreach (var obstacle in ConstructedAbilityService.CaptureBodyEnvironment(bounds, ConstructedAbilityService.BodyTerrain))
        {
            BodySurfaceMesh mesh = obstacle.Mesh;
            if (!bounds.Intersects(mesh.Bounds)) continue;
            End reason;
            if (obstacle.Reason == "WorldBoundary") reason = End.MapEdge;
            else if (obstacle.Reason == "WallContact")
            {
                int tileIndex = (int)(-1L - obstacle.Owner);
                WorldTile tile = map.GetTileSimple(tileIndex % MapBox.width, tileIndex / MapBox.width);
                reason = tile.Type.wall ? End.Wall : End.Solid;
            }
            else continue;

            mesh.Query(bounds, faces);
            foreach (int face in faces)
            {
                int index = face * 3;
                Vector3 corner = mesh.Points[mesh.Triangles[index]];
                Vector3 along = mesh.Points[mesh.Triangles[index + 1]];
                Vector3 across = mesh.Points[mesh.Triangles[index + 2]];
                Vector2 normal = (Vector2)Vector3.Cross(along - corner, across - corner).normalized;
                float approach = Vector2.Dot(direction, normal);
                if (approach >= -.0001f ||
                    !AbilityTriangleSweep.Find(first, last, corner, along, across, corner, along, across,
                        out float at, out Vector3 point, out _) || at > nearest.Fraction) continue;
                if (at == nearest.Fraction && (nearest.Reason == End.Scope || nearest.Reason == End.Shore ||
                    approach >= Vector2.Dot(direction, nearest.Normal))) continue;
                nearest = new Meeting(at, point, reason, normal);
            }
        }
        return nearest;
    }

    /// <summary>投影时使用离原版地表的真实高度，碰撞继续用世界高度。</summary>
    /// <param name="point">需要绘制的实际世界位置。</param>
    internal static float HeightAboveGround(Vector3 point) =>
        point.z - (ConstructedAbilityService.BodyTerrain?.Sample(point.x, point.y) ?? 0f);

    /// <summary>原版俯视投影把离地高度加到屏幕纵向。</summary>
    /// <param name="point">实际世界位置。</param>
    internal static Vector2 Project(Vector3 point) => (Vector2)point + Vector2.up * HeightAboveGround(point);
}
