using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>举矛对准起手时的空中目标，风矛沿直线飞行，到第一次真实接触为止。</summary>
/// <param name="order">正式入口交付的目标、伤害倍率和地块许可。</param>
/// <param name="appearance">风矛巨相的生长方式，只影响画法。</param>
internal static class SkySpearCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SkySpear", "skills/purification_wave",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术登记编号、灵力、平面点选距离和起手最低脚高。</summary>
    internal const string AbilityId = "basic.sky_spear";
    internal const float Cost = 5f, Range = 3.8f, MinTargetHeight = .42f;

    /// <summary>短收势、送出后回正和风矛散尽的世界秒数。</summary>
    internal const float Windup = .12f, Recovery = .13f, Fade = .19f;

    /// <summary>风矛飞速和基础风伤。</summary>
    internal const float Speed = 11f, BaseDamage = 20f;

    /// <summary>可见刃长和矛芯最厚处的半宽，画面与碰撞共同使用。</summary>
    internal const float BladeLength = .82f, BladeRadius = .15f;

    /// <summary>正式入口支付前查实际对象、离地高度、距离、敌意和任务许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="request">点选对象及本次地块许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request)
    {
        if (source?.data == null || request.Object is not Actor target || target.data == null ||
            !(target.position_height >= MinTargetHeight) ||
            !((target.current_position - source.current_position).sqrMagnitude <= Range * Range) ||
            !SkillTargetRelationResolver.IsHostile(source, target, request.AttackKingdom) ||
            BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) ||
            request.WorldScope?.IsValid() == false) return false;
        return Allows(World.world, request, target.current_position);
    }

    internal static Vector3 Hand(Actor actor, Vector2 facing, float load, float drive) =>
        SpatialActorPose.Hand(actor, facing, SpatialActorPose.Height(actor) * .22f) + Shoulder(facing, load, drive);

    /// <summary>相同的轻微收肩和送肩偏移用于出手位置与原版整身姿态。</summary>
    /// <param name="load">当前收肩程度。</param>
    /// <param name="drive">当前送肩程度。</param>
    private static Vector3 Shoulder(Vector2 facing, float load, float drive) =>
        (Vector3)facing * (.115f * drive - .105f * load) + Vector3.forward * (.045f * drive - .055f * load);

    internal static void AimFrom(Vector3 hand, Vector3 aim, Vector2 facing, out Vector3 direction, out Vector3 point)
    {
        Vector3 offset = aim - hand;
        direction = offset.sqrMagnitude > 1e-8f ? offset.normalized : facing;
        point = hand + direction * Mathf.Min(.39f, offset.magnitude * .52f);
    }

    internal static AbilityCapsule Blade(Vector3 point, Vector3 axis, float scale) => new(0,
        point - axis * (.59f * scale), point - axis * (BladeRadius * scale), BladeRadius * scale, null);

    internal static bool ClipWall(MapBox map, in AbilityCapsule before, in AbilityCapsule after, out float first,
        out Vector3 point)
    {
        Bounds bounds = AbilityContactIndex.Swept(before, after);
        first = float.PositiveInfinity;
        point = default;
        for (int row = Mathf.CeilToInt(bounds.min.y) - 1; row <= Mathf.FloorToInt(bounds.max.y); row++)
        for (int column = Mathf.CeilToInt(bounds.min.x) - 1; column <= Mathf.FloorToInt(bounds.max.x); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is not { block: true, block_height: > 0f } material) continue;
            float half = material.block_height * .5f;
            Vector3 centre = new(column + .5f, row + .5f, half);
            var wall = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: new Vector3(.5f, .5f, half));
            if (!AbilityPairSweep.Find(before, after, wall, wall, out float at, out Vector3 touch, out _) || at >= first)
                continue;
            first = at;
            point = touch;
        }
        return !float.IsPositiveInfinity(first);
    }

    /// <summary>原版身体边界从脚上方一个半径开始，减去这个半径即为实际脚高。</summary>
    /// <param name="body">共用选敌采集到的身体边界。</param>
    private static Vector3 FootOf(in AbilityCapsule body) => body.A - Vector3.forward * body.Radius;

    /// <summary>只扫两帧之间身体真正腾空的那一段，再取触身时的原版脚点。</summary>
    /// <param name="before">该步开始的矛芯。</param><param name="after">该步结束的矛芯。</param>
    /// <param name="previous">同时段开始的身体。</param><param name="current">同时段结束的身体。</param>
    /// <param name="fraction">占本段的首次接触进度。</param><param name="point">实际接触位置。</param>
    /// <param name="foot">接触当时目标的脚下位置与离地高度。</param>
    internal static bool TryAirContact(in AbilityCapsule before, in AbilityCapsule after, in AbilityCapsule previous,
        in AbilityCapsule current, out float fraction, out Vector3 point, out Vector3 foot)
    {
        fraction = 0f;
        point = foot = default;
        Vector3 first = FootOf(previous), last = FootOf(current);
        const float air = .0001f;
        if (Mathf.Max(first.z, last.z) < air) return false;
        float from = first.z >= air ? 0f : Mathf.InverseLerp(first.z, last.z, air);
        float to = last.z >= air ? 1f : Mathf.InverseLerp(first.z, last.z, air);
        if (!AbilityPairSweep.Find(before.At(after, from), before.At(after, to),
                previous.At(current, from), previous.At(current, to), out float at, out point, out _)) return false;
        fraction = Mathf.Lerp(from, to, at);
        foot = Vector3.Lerp(first, last, fraction);
        return true;
    }

    /// <summary>核对脚下或实际接触处属于本次许可的地图格。</summary>
    /// <param name="map">当前世界。</param>
    /// <param name="request">携带地块许可的请求。</param>
    /// <param name="point">需要核对的平面位置。</param>
    private static bool Allows(MapBox map, in ActiveAbilityTarget request, Vector2 point)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && request.WorldScope?.Allows(AbilityId, tile) != false;
    }

    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 facing, float load, float drive)
    {
        if (renderer.sprite == null) return false;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, Shoulder(facing, load, drive),
            renderer.sprite.bounds.size.y * scale * .62f, renderer.transform.position,
            scale, null, Vector2.zero, flipX: Mathf.Abs(facing.x) > .01f ? facing.x > 0f : actor.flip);
        return true;
    }
}
