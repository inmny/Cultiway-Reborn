using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在原版人物的身高上横送一道短雷，只向先接触的敌人结算一次。</summary>
/// <param name="order">这次正式点选、伤害倍率与作用许可。</param>
/// <param name="appearance">阵位指定的巨相外观与增长时长。</param>
internal static partial class LateralBoltCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LateralBolt", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>基础法术的登记编号。</summary>
    internal const string AbilityId = "basic.lateral_bolt";

    /// <summary>灵力消耗、点选距离和进入正式减伤前的雷伤。</summary>
    internal const float Cost = 4f, Range = 4.8f, BaseDamage = 9f;

    /// <summary>蓄电、飞行、收光及人物贴图回正所用的世界时间。</summary>
    internal const float Windup = .14f, Speed = 18f, Fade = .27f;
    private const float Recovery = .16f;

    /// <summary>雷头实际参与接触的半径。</summary>
    internal const float Radius = .12f;

    /// <summary>区分首个身体、实际挡面及走到点选位置后的退场。</summary>
    internal enum Ending { Empty, Blocked, Contact }

    /// <summary>验证正式点选是否有近处的地图方向。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="target">地面点选和本次作用许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target) =>
        target.Object == null && CanAimAtPoint(source, target);

    /// <summary>核对瞄准点能从施术者脚位到达，且处于本次允许的地图范围。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="target">点选位置和本次作用许可。</param>
    private static bool CanAimAtPoint(Actor source, in ActiveAbilityTarget target)
    {
        if (World.world is not { } map || source?.isAlive() != true ||
            target.WorldScope?.IsValid() == false)
            return false;

        Vector2 point = target.Position;
        float distanceSquared = (point - source.current_position).sqrMagnitude;
        if (!(distanceSquared > .0001f && distanceSquared <= Range * Range)) return false;
        WorldTile tile = WallSparkContact.TileAt(map, point);
        return tile != null && target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    internal static (Vector3 Start, Vector3 End, Vector2 Direction) ReadLine(Actor caster, Vector2 aim, Vector2 forward)
    {
        Vector3 foot = SpatialActorPose.Foot(caster);
        Vector2 offset = aim - (Vector2)foot;
        float distance = Mathf.Min(offset.magnitude, Range);
        if (offset.sqrMagnitude > .0001f) forward = offset.normalized;
        float lift = Mathf.Clamp(SpatialActorPose.Height(caster) * .58f, .38f, .86f);
        Vector3 axis = forward;
        Vector3 centre = foot + Vector3.forward * lift;
        return (centre + axis * Mathf.Min(.28f, distance * .5f), centre + axis * distance, forward);
    }

    internal static bool PaintSend(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, bool released)
    {
        if (time < 0f || renderer.sprite == null || released && time >= Windup + Recovery) return false;
        float lean = released ? .18f * (1f - PixelMotion.EaseOut((time - Windup) / Recovery))
            : -.09f * Mathf.SmoothStep(0f, 1f, time / Windup);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        bool right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, (Vector3)forward * lean,
            renderer.sprite.bounds.size.y * scale * .58f, renderer.transform.position, scale, null,
            Vector2.zero, flipX: right);
        return true;
    }
}
