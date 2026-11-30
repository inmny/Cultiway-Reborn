using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills.Shared.Effects;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>站稳短蓄后，对指定的近敌送出一掌。只在出手当拍提交一次雷伤。</summary>
internal static class ThunderPalmCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThunderPalm", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f, ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>正式登记编号、一次受理的灵力和从双方脚位量取的最远距离。</summary>
    internal const string AbilityId = "basic.thunder_palm";
    internal const float Cost = 4f, Range = 1.45f;

    /// <summary>蓄势、出手后回正和余光散尽的世界秒数。</summary>
    internal const float Windup = .13f, Recovery = .14f, Fade = .23f;

    /// <summary>进入共用减伤和护盾流程前的雷伤。</summary>
    internal const float BaseDamage = 20f;

    /// <summary>正式受理入口用当前敌我、脚位和地块许可检查指定对象。</summary>
    /// <param name="source">准备出掌的人物。</param>
    /// <param name="order">附带指定对象的请求。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget order) =>
        source?.isAlive() == true && IsSteady(source) && !BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) &&
        order.Object?.isActor() == true && SkillTargetRelationResolver.IsHostile(source, order.Object, order.AttackKingdom) &&
        InReach(source.current_position, order.Object.a, order.WorldScope);

    internal static bool TryPalmContact(MapBox map, Vector3 palmRoot, Actor target, Kingdom kingdom, long source,
        ConstructionWorldScope scope, out Vector3 contact)
    {
        contact = default;
        if (!InReach(palmRoot, target, scope)) return false;
        Vector3 targetFoot = SpatialActorPose.Foot(target);
        Vector3 end = new(targetFoot.x, targetFoot.y, palmRoot.z);
        var ray = new AbilityCapsule(0, palmRoot, end, 0f, null);
        var body = ActorHitBoundary.Create(targetFoot, SpatialActorPose.Height(target), Vector3.zero);
        return AbilityPairSweep.RayEntry(ray, body, out _, out contact, out _) &&
            PathIsOpen(map, scope, palmRoot, end) &&
            !ConstructedAbilityService.ThunderPalmObstructed(palmRoot, contact, kingdom, source);
    }

    /// <summary>用共用的线段和方格求交，连擦到的墙角也会挡住掌路。</summary>
    /// <param name="from">掌路起点。</param>
    /// <param name="to">目标的实际脚位投影。</param>
    private static bool PathIsOpen(MapBox map, ConstructionWorldScope scope, Vector2 from, Vector2 to)
    {
        var ray = new AbilityCapsule(0, from, to, 0f, null);
        for (int row = Mathf.CeilToInt(Mathf.Min(from.y, to.y)) - 1; row <= Mathf.FloorToInt(Mathf.Max(from.y, to.y)); row++)
        for (int column = Mathf.CeilToInt(Mathf.Min(from.x, to.x)) - 1; column <= Mathf.FloorToInt(Mathf.Max(from.x, to.x)); column++)
        {
            if (from.x <= column && to.x < from.x || from.x >= column + 1f && to.x > from.x ||
                from.y <= row && to.y < from.y || from.y >= row + 1f && to.y > from.y) continue;
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                tile.building?.isAlive() != true && scope?.Allows(AbilityId, tile) != false) continue;

            Vector3 centre = new(column + .5f, row + .5f, 0f);
            var cell = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (AbilityPairSweep.RayEntry(ray, cell, out _, out _, out _)) return false;
        }
        return true;
    }

    internal static bool PaintCaster(SpriteRenderer renderer, Vector2 forward, float now, float release, bool tracking,
        bool right)
    {
        if (renderer.sprite == null) return false;
        float age = now - release;
        float load = age < 0f ? Mathf.SmoothStep(0f, 1f, now / Windup) : 0f;
        float drive = age < 0f ? 0f : 1f - Mathf.SmoothStep(0f, 1f, age / Recovery);
        Vector2 lean = forward * ((tracking ? .29f : .17f) * drive - .12f * load);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(lean.x, lean.y, -.04f * load),
            renderer.sprite.bounds.size.y * scale * .64f, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>施术者仍站稳现场，没有在原版受力或离地过程中。</summary>
    /// <param name="source">实际出掌的人物。</param>
    internal static bool IsSteady(Actor source) => !source.isInAir() && source.position_height <= .03f &&
        !source.under_forces && !source.isInsideSomething();

    /// <summary>核对双方实际脚位距离与目标所处地块的许可。</summary>
    /// <param name="origin">当前施术者脚位。</param>
    /// <param name="target">已确认敌意的唯一对象。</param>
    /// <param name="scope">可选的世界任务边界。</param>
    private static bool InReach(Vector2 origin, Actor target, ConstructionWorldScope scope) =>
        ((target.current_position - origin).sqrMagnitude <= Range * Range) && target.current_tile != null &&
        (scope == null || scope.IsValid() && scope.Allows(AbilityId, target.current_tile));
}
