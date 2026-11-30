using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从点选的干地挑起一舌火，只在短促的上挑中碰触离地敌人。</summary>
/// <param name="order">本次点选、任务边界和伤害倍率。</param>
/// <param name="shape">火舌抬高及收窄的比率。</param>
/// <param name="appearance">巨相形体与长成时间。</param>
/// <param name="targets">整阵共享的已受作用人物记录。</param>
internal static partial class FlareLiftCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FlareLift", "element_root/fire",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>正式登记编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.flare_lift";
    internal const float Cost = 5f, Range = 4f;

    /// <summary>脚高门槛、基础火伤、起势、上挑和收势的世界秒数。</summary>
    internal const float MinimumAir = .65f, BaseDamage = 14f, Windup = .17f, Rise = .24f, Fade = .31f;

    /// <summary>火尖停止上挑的原因。</summary>
    internal enum EndKind { Flying, Miss, Block, Hit }

    /// <summary>支付前检查近处干地，允许在无人处施放。</summary>
    /// <param name="source">实际施术者。</param><param name="target">正式入口交付的点选。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target);

    /// <summary>核对来源、地面位置与实际距离。</summary>
    /// <param name="source">施术者。</param><param name="point">实际点选。</param><param name="target">点选许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        target.Object == null && CanRaiseAt(source, point, target);

    internal static bool CanRaiseAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && DryGround(World.world, point, target);

    /// <summary>在原版地图上核对火根所在的自然干地。</summary>
    /// <param name="map">本次世界。</param><param name="point">真实火根。</param><param name="target">本次地块许可。</param>
    internal static bool DryGround(MapBox map, Vector2 point, in ActiveAbilityTarget target)
    {
        WorldTile tile = map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile?.Type is { ground: true, block: false, liquid: false, lava: false } &&
            tile.main_type is { liquid: false, lava: false } &&
            tile.building?.isAlive() != true && target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>火尖从暗根抬升，横向偏移主要留在后半截形成向前的弯尖。</summary>
    /// <param name="root">固定的地面火根。</param><param name="facing">本次延伸方向。</param>
    /// <param name="side">横向的另一侧。</param><param name="step">已达到的弧段比例。</param>
    /// <param name="shape">火舌抬高及收窄的比率。</param>
    internal static Vector3 Path(Vector2 root, Vector2 facing, Vector2 side, float step, float shape)
    {
        Vector2 bend = facing * (.05f * step + .88f * step * step) +
            side * (.12f * step * step * step - .07f * Mathf.Sin(Mathf.PI * step));
        Vector2 point = root + bend / shape;
        return new Vector3(point.x, point.y, step * (1.86f - .34f * step) * shape);
    }

    internal static float Floor(AbilityHeightField terrain, Vector2 point) => terrain?.Sample(point.x, point.y) ?? 0f;
}
