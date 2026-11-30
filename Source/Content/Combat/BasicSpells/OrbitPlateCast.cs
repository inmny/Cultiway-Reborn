using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿原版持物挂点抛收一枚钢片，扫过的人物各结算一次金伤。</summary>
/// <param name="order">正式受理交来的阵营、倍率和世界许可。</param>
/// <param name="scale">实际绕身半径和采集范围倍率。</param>
/// <param name="look">钢片巨相的大小与成形时长。</param>
internal static class OrbitPlateCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.OrbitPlate", "element_root/iron",
        Cost, Range, Radius,
ActiveAbilityTargetMode.Self)
    {
        AiWeight = BasicSpellDefinition.NearbyWeight(Radius),
    };

    /// <summary>自身施放的登记编号、灵力消耗、选点距离及材料外沿。</summary>
    internal const string AbilityId = "basic.orbit_plate";
    internal const float Cost = 5f, Range = 0f, Radius = 1.35f;

    /// <summary>放手、进入绕身、转入回手和收片的实际世界秒数。</summary>
    internal const float ReleaseAt = .080f, OrbitAt = .125f, ReturnAt = .455f, CatchAt = .505f;

    /// <summary>巨相需要更长的出手时间，让飞出、绕身和回手都能完整读到。</summary>
    internal const float GrandTempo = 2.35f;

    /// <summary>钢片中心离脚位的距离，以及同材质下的基础金伤。</summary>
    internal const float OrbitRadius = 1.12f, BaseDamage = 18f;

    /// <summary>钢片沿长轴的切角与宽边，接触和画面共用。</summary>
    internal static readonly Vector2[] Outline =
        [new(-1f, -.43f), new(-.71f, -1f), new(.64f, -.89f), new(1f, -.27f), new(.68f, .86f), new(-.84f, 1f)];

    /// <summary>一笔实际触身、拦停或收片的位置、来向和施放秒数。</summary>
    /// <param name="target">实际人物编号，收片或挡面为零。</param>
    /// <param name="time">此事发生在本次施放的哪一拍。</param>
    /// <param name="point">真实接触面位置和离地高度。</param>
    /// <param name="direction">这一处材料实际经过的方向。</param>
    internal readonly struct Contact(long target, float time, Vector3 point, Vector2 direction)
    {
        /// <summary>当事人物、时点、触点和钢片来向。</summary>
        internal readonly long Target = target;
        internal readonly float Time = time;
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Direction = direction;
    }

    internal static Vector3 RimAt(Vector3 pivot, float part, float facing, float scale)
    {
        Quaternion yaw = Quaternion.AngleAxis(part * 360f * facing, Vector3.forward);
        return pivot + yaw * (Vector3.right * (OrbitRadius * scale * facing));
    }

    internal static AbilityCapsule PlateAt(float turn, float send, float fold, float at, float release, float facing,
        Vector3 center, Vector3 pivot)
    {
        Quaternion yaw = Quaternion.AngleAxis(turn * 360f * facing, Vector3.forward);
        Vector3 radial = yaw * (Vector3.right * facing);
        Quaternion pose = Quaternion.LookRotation(radial, Vector3.forward) *
            Quaternion.AngleAxis(-18f + 360f * turn, Vector3.right);
        float size = at < release ? Mathf.Lerp(.28f, .72f, at / release) :
            Mathf.Lerp(.72f, 1f, send) * Mathf.Lerp(1f, .72f, fold);
        Matrix4x4 matrix = Matrix4x4.TRS(center, pose, new Vector3(.31f, .067f, .17f) * size);
        return new AbilityCapsule(0, center, center, 0f, null, prism: new AbilityPrism(Outline, matrix),
            sweepPose: new AbilitySweepPose(pivot, yaw));
    }

    internal static float FirstBlock(in AbilityCapsule before, in AbilityCapsule after, Bounds area,
        MapBox map, Func<WorldTile, bool> allows, Kingdom kingdom, long source, out Vector3 point, out string phase)
    {
        float stop = float.PositiveInfinity;
        point = default;
        phase = null;
        Vector3 min = area.min, max = area.max;
        for (int row = Mathf.CeilToInt(min.y) - 1; row <= Mathf.FloorToInt(max.y); row++)
        for (int column = Mathf.CeilToInt(min.x) - 1, right = Mathf.FloorToInt(max.x); column <= right; column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (allows(tile) && tile.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                tile.building?.isAlive() != true) continue;

            Vector3 center = new(column + .5f, row + .5f, area.center.z);
            var wall = new AbilityCapsule(0, center, center, 0f, null,
                halfExtents: new Vector3(.5f, .5f, area.extents.z + .01f));
            if (!AbilityPairSweep.Find(before, after, wall, wall, out float at, out Vector3 surface, out _) ||
                at >= stop) continue;
            stop = at;
            point = surface;
            phase = "回甲墙挡";
        }

        if (ConstructedAbilityService.TryClipCrossBlades(before, after, kingdom, source,
                out float wardAt, out Vector3 ward) && wardAt < stop)
        {
            point = ward;
            phase = "回甲屏障挡";
            return wardAt;
        }
        return stop;
    }
}
