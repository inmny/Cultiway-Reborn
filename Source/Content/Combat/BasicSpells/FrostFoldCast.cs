using System;
using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在实际脚前翻开一片硬霜，贴地滑至首次触脚、挡面或点选终点。</summary>
/// <param name="order">本次基础法术请求及其地图许可。</param>
/// <param name="widthScale">左右折面的宽度倍率。</param>
/// <param name="appearance">巨相棱翼的生长倍率和时间。</param>
internal static class FrostFoldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FrostFold", "skill_modifiers/freeze",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>共用登记编号、灵力消耗与最大点选距离。</summary>
    internal const string AbilityId = "basic.frost_fold";
    internal const float Cost = 3f, Range = 3.4f;

    /// <summary>从受理量起的翻折、行进和整身回正时点，单位为世界秒。</summary>
    internal const float ReleaseAt = .20f, SlideUntil = .57f, PoseUntil = .34f;

    /// <summary>展开的霜面尺寸、从脚边伸出的初始距离和单次减速时长。</summary>
    internal const float Length = .74f, HalfWidth = .26f;
    internal const float FirstDepth = .08f, SlowTime = .85f;
    private const float FootHeight = .06f;

    /// <summary>以霜面前沿为原点。两侧折面共用这些边角，碰撞读同一轮廓。</summary>
    internal static readonly Vector2[] Outline =
    [
        new(-1f, -.78f), new(-.81f, -1f), new(-.13f, -.94f), new(0f, -.71f),
        new(0f, .74f), new(-.17f, 1f), new(-.88f, .93f), new(-1f, .69f)
    ];

    /// <summary>既有减速本次采用的倍率修正，保留正常走动能力。</summary>
    internal static readonly BaseStats SlowStats = new() { [S.multiplier_speed] = -.35f };

    /// <summary>登记入口可在支付前确认施术人能原地翻霜、目标点在短路内。</summary>
    /// <param name="source">实际施术人。</param>
    /// <param name="target">点选位置及任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !IsGrounded(source) ||
            target.Object != null || BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) ||
            target.WorldScope?.IsValid() == false) return false;

        WorldTile foot = TileAt(map, source.current_position);
        float squared = ((Vector2)target.Position - source.current_position).sqrMagnitude;
        return squared > .0001f && squared <= Range * Range && IsOpen(foot) &&
            target.WorldScope?.Allows(AbilityId, foot) != false;
    }

    internal static float ClipSheet(MapBox map, Func<Vector2, bool> allows, in AbilityCapsule before,
        in AbilityCapsule after, Kingdom kingdom, long sourceId, out Vector3 point)
    {
        float first = float.PositiveInfinity;
        point = default;
        Bounds bounds = before.Prism.Pose.Bounds();
        bounds.Encapsulate(after.Prism.Pose.Bounds());
        for (int row = Mathf.CeilToInt(bounds.min.y) - 1; row <= Mathf.FloorToInt(bounds.max.y); row++)
        for (int col = Mathf.CeilToInt(bounds.min.x) - 1; col <= Mathf.FloorToInt(bounds.max.x); col++)
        {
            WorldTile tile = map.GetTile(col, row);
            if (IsOpen(tile) && allows(tile.posV3)) continue;

            Vector3 centre = new(col + .5f, row + .5f, 0f);
            var wall = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (!AbilityPairSweep.Find(before, after, wall, wall, out float at, out Vector3 hit, out _) ||
                at >= first) continue;
            first = at;
            point = hit;
        }

        if (ConstructedAbilityService.TryClipSnowball(before, after, kingdom, sourceId, out float barrier,
                out Vector3 surface, out _) && barrier < first)
        {
            first = barrier;
            point = surface;
        }
        return first;
    }

    internal static AbilityCapsule MakeSheet(Vector3 edge, float length, Vector2 forward, float halfWidth, float height)
    {
        Vector2 side = new(-forward.y, forward.x);
        Matrix4x4 pose = Matrix4x4.identity;
        pose.SetColumn(0, (Vector3)(forward * length));
        pose.SetColumn(1, new Vector4(0f, 0f, .035f * height, 0f));
        pose.SetColumn(2, (Vector3)(side * halfWidth));
        pose.SetColumn(3, new Vector4(edge.x, edge.y, edge.z + .033f * height, 1f));
        return new AbilityCapsule(0, edge, edge, 0f, null, prism: new AbilityPrism(Outline, pose));
    }

    /// <summary>从地图位置找到原版地格。</summary>
    /// <param name="map">所属原版世界。</param>
    /// <param name="point">实际世界平面位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>硬墙、山体和断开的实地截住薄面。</summary>
    /// <param name="tile">实际扫到的原版地块。</param>
    private static bool IsOpen(WorldTile tile) =>
        tile?.Type is { ground: true, block: false, wall: false, mountains: false, liquid: false } &&
        tile.top_type?.wall != true;

    /// <summary>只有贴着地面的原版人物才参与翻霜或触脚。</summary>
    /// <param name="actor">施术人或本帧候选敌人。</param>
    internal static bool IsGrounded(Actor actor) => actor.asset?.is_boat == false &&
        actor.position_height <= FootHeight && !actor.isInAir() && !actor.isFlying() &&
        !actor.isInsideSomething() && !actor.under_forces && !actor.isAffectedByLiquid();

    internal static bool PaintFold(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, bool? right = null)
    {
        if (time < 0f || renderer.sprite == null || time >= PoseUntil) return false;
        Vector2 side = new(-forward.y, forward.x);
        float load = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, ReleaseAt, time));
        float press = Mathf.InverseLerp(.12f, ReleaseAt, time) * (1f - Mathf.InverseLerp(ReleaseAt, PoseUntil, time));
        float scale = Mathf.Abs(renderer.transform.lossyScale.y);
        Vector3 lean = (Vector3)(side * (.10f * load) + forward * (.15f * press - .10f * load)) -
            Vector3.forward * (.08f * press);
        FormNativeSpriteDeformation.SetAction(renderer, lean, renderer.sprite.bounds.size.y * scale * .65f,
            renderer.transform.position, scale, null, Vector2.zero,
            flipX: right ?? (Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip));
        return true;
    }
}
