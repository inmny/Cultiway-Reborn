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

/// <summary>升棱从掌边沿选定地面路线向上划弧，第一次碰到空中敌人或挡面便结束飞行。</summary>
/// <param name="order">本次施放的地块许可、攻击阵营和伤害倍率。</param>
/// <param name="width">冰棱横向厚度倍率。</param>
/// <param name="appearance">巨相的成长时间和最大体型。</param>
internal static partial class RisingPrismCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RisingPrism", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>登记编号、灵力费用和点选距离。</summary>
    internal const string AbilityId = "basic.rising_prism";
    internal const float Cost = 5f, Range = 4.2f;

    /// <summary>基础冰伤，以及起手、回正、飞行扫掠和收尾的秒数。</summary>
    internal const float BaseDamage = 20f, Windup = .135f, Recovery = .12f, SweepStep = .018f, Fade = .32f;

    /// <summary>本招的巨相上限与碎面收势时长。</summary>
    internal const float GrandLimit = 7.2f, GrandFade = .68f;

    /// <summary>局部侧视的三角轮廓，沿横向加厚。画面与接触共用这些角点。</summary>
    private static readonly Vector2[] Outline = { new(-.50f, -.14f), new(.52f, -.045f), new(-.19f, .29f) };

    /// <summary>检查点选确实给出了短程方向和受许可的地图位置。</summary>
    /// <param name="source">施术者。</param><param name="request">本次点选。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget request)
    {
        if (source?.data == null || request.WorldScope?.IsValid() == false ||
            BodyControlState.IsBusy(source.id, BodyOccupancy.Stance)) return false;
        Vector2 point = request.Position;
        float distance = (point - source.current_position).sqrMagnitude;
        return distance >= .36f * .36f && distance <= Range * Range && Allows(World.world, request, point);
    }

    internal static AbilityCapsule Prism(Vector3 centre, Vector3 axis, float scale, float width)
    {
        Vector3 along = axis.normalized;
        Vector3 side = Vector3.Cross(Vector3.forward, along).normalized;
        Quaternion rotation = Quaternion.LookRotation(Vector3.Cross(along, side), side) * Quaternion.Euler(19f, 0f, 0f);
        float thickness = .235f * scale * width;
        Matrix4x4 frame = Matrix4x4.TRS(centre, rotation, new Vector3(scale, thickness, scale));
        frame.SetColumn(1, frame.GetColumn(1) + frame.GetColumn(0) * .14f);
        return new AbilityCapsule(0, centre, centre, 0f, null, prism: new AbilityPrism(Outline, frame),
            sweepPose: new AbilitySweepPose(centre, rotation));
    }

    internal static Vector3 Hand(Actor actor, Vector2 facing, Vector2 aim, float bodyScale, float lift)
    {
        float reach = Mathf.Min(.38f, Vector2.Distance(actor.current_position, aim) * .55f);
        Vector3 point = SpatialActorPose.Hand(actor, facing, Mathf.Lerp(-.06f, reach, lift));
        point.z += bodyScale * Mathf.Lerp(-.14f, .06f, lift);
        return point;
    }

    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 facing, float reach)
    {
        if (renderer.sprite == null) return false;
        Vector3 shift = (Vector3)facing * (.13f * reach - .09f * Mathf.Sin(reach * Mathf.PI)) +
            Vector3.forward * (.07f * reach);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, shift, renderer.sprite.bounds.size.y * scale * .62f,
            renderer.transform.position, scale, null, Vector2.zero, flipX: Mathf.Abs(facing.x) > .01f ? facing.x > 0f : actor.flip);
        return true;
    }

    /// <summary>核对选点或实际受击位置上的地块许可。</summary>
    /// <param name="map">本次世界。</param><param name="request">带许可的点选。</param><param name="point">地图落点。</param>
    private static bool Allows(MapBox map, in ActiveAbilityTarget request, Vector2 point)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && request.WorldScope?.Allows(AbilityId, tile) != false;
    }
}
