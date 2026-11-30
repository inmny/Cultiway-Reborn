using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>向点选的原版铁墙送一次雷头，从实际接触面朝来路短闪一次。</summary>
/// <param name="order">正式点选、攻击归属及世界范围。</param>
/// <param name="tile">受理时核对过的原版墙格。</param>
/// <param name="start">受理时的身前发射点。</param>
/// <param name="aim">通向墙格中心的路线终点。</param>
/// <param name="appearance">雷头与墙闪的巨相外观。</param>
internal static class WallSparkCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WallSpark", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.wall_spark";
    internal const float Cost = 4f, Range = 4.5f;

    /// <summary>雷头的尺寸和速度、出手时点，以及墙面余光的寿命。</summary>
    internal const float HeadRadius = .08f, Speed = 15f, ReleaseAt = .09f, Fade = .32f, GrandFade = 1.05f;

    /// <summary>墙外短闪在正式减伤前的基础雷伤。</summary>
    internal const float BaseDamage = 8f;

    /// <summary>给正式受理使用，提前拒绝空地、错误材质及挡路的点选。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="target">地图点选和本次世界范围。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        TryAim(source, target, target.AttackKingdom ?? source?.kingdom, out _, out _, out _);

    /// <summary>把点选落到实际铁墙格，确认它是从脚点出发的首个挡面。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="target">本次地图点选。</param>
    /// <param name="kingdom">实际攻击阵营。</param>
    /// <param name="tile">点选到的原版格。</param>
    /// <param name="start">人物身前有余地的发射点。</param>
    /// <param name="aim">通向墙格中心的路线终点。</param>
    private static bool TryAim(Actor source, in ActiveAbilityTarget target, Kingdom kingdom,
        out WorldTile tile, out Vector3 start, out Vector3 aim)
    {
        tile = null;
        start = aim = default;
        if (World.world is not { } map || source?.data == null || !source.isAlive() || target.Object != null ||
            target.WorldScope?.IsValid() == false || !WallSparkContact.IsGrounded(map, source)) return false;

        Vector2 foot = source.current_position;
        if (!(((Vector2)target.Position - foot).sqrMagnitude <= Range * Range)) return false;
        tile = WallSparkContact.TileAt(map, target.Position);
        if (!WallSparkContact.IsIron(tile) || target.WorldScope?.Allows(AbilityId, tile) == false) return false;

        float lift = WallSparkContact.HandHeight(source);
        Vector3 origin = new(foot.x, foot.y, lift);
        aim = WallSparkContact.AimAt(target.Position, lift);
        if (Vector3.Distance(origin, aim) > Range) return false;
        var first = WallSparkContact.First(map, origin, aim, HeadRadius, tile, target.WorldScope, kingdom, source.id);
        if (first.Tile != tile || first.Fraction <= 0f) return false;
        start = WallSparkContact.Lead(origin, aim, first);
        return true;
    }
}
