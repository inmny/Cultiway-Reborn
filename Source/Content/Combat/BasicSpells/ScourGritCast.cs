using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿点选方向送出贴地砂束，只给首个实际触到的接地敌人施加破甲。</summary>
/// <param name="order">本次点选及允许作用的地图范围。</param>
/// <param name="widthScale">砂束的宽度倍率。宽砂铺开较慢。</param>
/// <param name="appearance">砂脊的外观及生长时间。</param>
internal static class ScourGritCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ScourGrit", "element_root/earth",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>接入编号、灵力消耗和最远点选距离。</summary>
    internal const string AbilityId = "basic.scour_grit";
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>砂头的离地高度、半径和每秒行进的地块数。</summary>
    internal const float Height = .24f, Radius = .28f, Speed = 14f;

    /// <summary>起手、状态和一次收砂所用的世界秒数。</summary>
    internal const float Windup = .13f, SettleTime = .23f;
    private const float BreakDuration = 1.2f;

    /// <summary>检查近距离的独立点选及作用许可。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="target">瞄准点和本次世界范围。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        return target.Object == null && CanAimAt(source, target.Position, target.WorldScope);
    }

    internal static bool CanAimAt(Actor source, Vector2 point, ConstructionWorldScope scope)
    {
        if (World.world is not { } map || source?.isAlive() != true || scope?.IsValid() == false) return false;
        float distance = (point - source.current_position).sqrMagnitude;
        if (!(distance > .0001f && distance <= Range * Range)) return false;
        WorldTile tile = WallSparkContact.TileAt(map, point);
        return tile != null && scope?.Allows(AbilityId, tile) != false;
    }

    internal static float ApplyBreak(Actor victim, Actor source, float power)
    {
        CombatStatusEffects.TryGetStatus(victim, StatusEffects.ArmorBreak, source, out var existing);
        var status = CombatStatusEffects.ApplyConfirmedStatus(victim, StatusEffects.ArmorBreak,
            BreakDuration, source, power);
        if (status.IsNull) return 0f;
        if (status != existing) status.RemoveComponent<StatusParticleState>();
        return status.GetComponent<AliveTimeLimit>().value;
    }

    internal static bool DrawCastingPose(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, bool released)
    {
        if (renderer.sprite == null || time >= Windup + .16f) return false;
        float load = released ? 0f : Mathf.SmoothStep(0f, 1f, time / Windup);
        float push = released ? 1f - PixelMotion.EaseOut((time - Windup) / .16f) : 0f;
        Vector3 lean = (Vector3)forward * (.15f * push - .08f * load) - Vector3.forward * (.08f * push);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, lean, renderer.sprite.bounds.size.y * scale * .60f,
            renderer.transform.position, scale, null, Vector2.zero,
            flipX: Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip);
        return true;
    }
}
