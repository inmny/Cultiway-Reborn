using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从施术者身侧送出一枚火星，到达点选格心后尝试一次原版点火。</summary>
/// <param name="order">正式世界点选给出的目标和许可。</param>
/// <param name="carryEmber">首格冒火后，是否再向来向前方的一格送出一枚余星。</param>
/// <param name="appearance">巨相的大小和成形时间。</param>
internal static partial class KindleSparkCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.KindleSpark", "element_root/fire",
        3f, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanIgnite(caster, target),
    };

    /// <summary>点选编号和最远点选距离，距离以地块为单位。</summary>
    internal const string AbilityId = "basic.kindle_spark";
    internal const float Range = 6f;

    /// <summary>实际点着后，地面高光和余烬最多保留的世界秒数。</summary>
    internal const float IgnitionDuration = .36f;

    /// <summary>供点选入口在支付前检查距离、目标材质、已有火和任务许可。</summary>
    /// <param name="caster">准备施放的原版人物。</param>
    /// <param name="target">这次世界点选及其许可。</param>
    internal static bool CanIgnite(Actor caster, in ActiveAbilityTarget target)
    {
        if (caster?.data == null || !caster.isAlive() || target.Object != null ||
            target.WorldScope?.IsValid() == false) return false;

        Vector2 point = target.Position;
        if (!((point - caster.current_position).sqrMagnitude <= Range * Range)) return false;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return CanReceiveSpark(tile, target.WorldScope);
    }

    /// <summary>只选可燃地表，避开原版点火时会直接引爆、放烟花或点着建筑的格子。</summary>
    /// <param name="tile">当前实际落点的地块。</param>
    /// <param name="scope">这次世界作用的任务许可。</param>
    internal static bool CanReceiveSpark(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.Type is { burnable: true, liquid: false, explodable: false } surface &&
        !surface.IsType("fireworks") && tile.building?.isBurnable() != true &&
        !tile.isOnFire() && !SkillV4.WorldInfluence.Burning(tile) && SkillV4.WorldInfluence.Allows(SkillV4.WorldImpact.Fire | SkillV4.WorldImpact.Surface) && scope?.Allows(AbilityId, tile) != false;
}
