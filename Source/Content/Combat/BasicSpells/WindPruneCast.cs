using System.Collections.Generic;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>送一片低斜的侧风刃，只在触及点选的原株时削去少量血量。</summary>
internal static class WindPruneCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WindPrune", "skills/haste_blessing",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术编号、灵力消耗和最远点选距离。</summary>
    internal const string AbilityId = "basic.wind_prune";
    internal const float Cost = 4f, Range = 4f;

    /// <summary>一次最多削去的血量，树至少保留一点血量。</summary>
    internal const int Damage = 3;

    /// <summary>收风、飞行和余势使用原版世界时间。</summary>
    internal const float ReleaseAt = .10f, Speed = 12f, FlightLimit = .48f, Recovery = .29f;

    /// <summary>正式受理在扣灵力之前检查点选。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">地图点和施术许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => Select(source, target) != null;

    /// <summary>严格使用实际点中的格子，树的占地和原根格都需得到许可。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">地图点和施术许可。</param>
    internal static WorldTile Select(Actor source, in ActiveAbilityTarget target)
    {
        if (World.world is not { } map || source?.data == null || !source.isAlive() || target.Object != null ||
            target.WorldScope?.IsValid() == false) return null;
        Vector2 aim = target.Position;
        if (!((aim - source.current_position).sqrMagnitude <= Range * Range)) return null;
        WorldTile tile = WallSparkContact.TileAt(map, aim);
        Building candidate = tile?.building;
        if (!CanPrune(candidate) || !InRange(source, candidate.current_tile) ||
            !Allows(target.WorldScope, tile, candidate.current_tile)) return null;
        return tile;
    }

    /// <summary>只允许处于正常状态、留有可削血量的原版树。</summary>
    /// <param name="candidate">点选格上当前的建筑。</param>
    internal static bool CanPrune(Building candidate) =>
        candidate?.data != null && candidate.asset is { building_type: BuildingType.Building_Tree,
            main_path: "buildings/trees/" } && candidate.isUsable() && candidate.isNormal() &&
        candidate.isAnimationState(BuildingAnimationState.Normal) && !candidate.chopped &&
        candidate.current_tile?.building == candidate && candidate.getHealth() > 1;

    /// <summary>确认实际点中格及原株根格仍在本次许可内。</summary>
    /// <param name="scope">本次动态许可。</param>
    /// <param name="tile">点中的占地格。</param>
    /// <param name="root">原株根格。</param>
    private static bool Allows(ConstructionWorldScope scope, WorldTile tile, WorldTile root) =>
        scope == null || scope.Allows(AbilityId, tile) && (tile == root || scope.Allows(AbilityId, root));

    /// <summary>从当前施术者脚位量到原根格。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="root">原株根格。</param>
    private static bool InRange(Actor source, WorldTile root) =>
        ((Vector2)root.posV3 - source.current_position).sqrMagnitude <= Range * Range;

    /// <summary>从人物的实际脚点和身体高度取得裁枝起点。</summary>
    internal static Vector3 LaunchFrom(Actor caster, bool high) => SpatialActorPose.Foot(caster) +
        Vector3.forward * (high
            ? Mathf.Clamp(SpatialActorPose.Height(caster) * .78f, .45f, 1.3f)
            : Mathf.Clamp(SpatialActorPose.Height(caster) * .37f, .25f, .62f));

    /// <summary>沿用原来的轻收与斜送动作，脚位仍由原版人物保留。</summary>
    internal static bool PaintGesture(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, bool released)
    {
        if (time >= .28f || renderer.sprite == null) return false;
        float pull = Mathf.InverseLerp(0f, .08f, time) * (1f - Mathf.InverseLerp(.08f, .15f, time));
        float push = released
            ? Mathf.InverseLerp(.09f, .15f, time) * (1f - Mathf.InverseLerp(.15f, .28f, time))
            : 0f;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, (Vector3)forward * (.19f * push - .10f * pull),
            renderer.sprite.bounds.size.y * scale * .56f, renderer.transform.position, scale, null,
            Vector2.zero, flipX: Mathf.Abs(forward.x) > .02f ? forward.x > 0f : actor.flip);
        return true;
    }
}
