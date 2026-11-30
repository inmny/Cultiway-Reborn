using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>朝向点选处收身，保持朝向，沿连续干地急退一小步。</summary>
internal static class WindRetreatCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WindRetreat", "skills/haste_blessing",
        Cost, Range, 0f,
ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target),
    };

    /// <summary>基础法术与地块许可共用的编号。</summary>
    internal const string AbilityId = "basic.wind_retreat";

    /// <summary>建议的灵力消耗及最远点选距离。</summary>
    internal const float Cost = 4f, Range = WindStepCast.Range;

    /// <summary>完整后退距离和受理时至少要能退的距离，单位为地块。</summary>
    internal const float RetreatDistance = 1.7f, MinimumRetreat = .5f;

    /// <summary>原地收身和实际后退各自经过的世界秒数。</summary>
    internal const float Windup = .075f, Travel = .18f;

    /// <summary>无任务时仍用引风步的逐格检查排除原版干坑。</summary>
    private static readonly ConstructionWorldScope dryGround = new(static () => true, AllowsDryGround);

    /// <summary>在灵力支付前检查站姿、点选和至少半格的后退余地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选位置及可选的任务许可。</param>
    internal static bool CanReach(Actor source, in ActiveAbilityTarget target) =>
        TryAim(source, target, out _, out _);

    /// <summary>点选只决定面朝哪边，逐格检查实际经过的反向干地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">玩家点选的地图位置。</param>
    /// <param name="forward">通过检查的面朝方向。</param>
    /// <param name="ground">本次用于检查后退路径的地面许可。</param>
    internal static bool TryAim(Actor source, in ActiveAbilityTarget target,
        out Vector2 forward, out ConstructionWorldScope ground)
    {
        forward = Vector2.zero;
        ground = dryGround;
        MapBox map = World.world;
        ConstructionWorldScope scope = target.WorldScope;
        if (map == null || target.Object != null || !CanStand(source) ||
            BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) || scope?.IsValid() == false)
            return false;

        Vector2 start = source.current_position, aim = target.Position;
        Vector2 offset = aim - start;
        float distance = offset.magnitude;
        if (!(distance > .0001f && distance <= Range) || TileAt(map, aim) == null) return false;

        if (scope != null)
            ground = new ConstructionWorldScope(scope.IsValid,
                (id, tile) => AllowsDryGround(id, tile) && scope.Allows(id, tile));
        forward = offset / distance;
        return WindStepCast.GroundStepPathIsOpen(source, map, start, start - forward * MinimumRetreat, ground, AbilityId);
    }

    /// <summary>沿用引风步的站稳要求，外来推拉接管身体时立即退出。</summary>
    /// <param name="actor">需要核对的人物。</param>
    private static bool CanStand(Actor actor) =>
        WindStepCast.CanStartGroundStep(actor) && !ConstructedActorImpulse.Owns(actor);

    /// <summary>额外排除原版仍标为可行走地面的各级干坑。</summary>
    /// <param name="abilityId">地块许可所用的法术编号。</param>
    /// <param name="tile">引风步逐格检查的地块。</param>
    private static bool AllowsDryGround(string abilityId, WorldTile tile) =>
        tile.main_type != TileLibrary.pit_shallow_waters && tile.main_type != TileLibrary.pit_close_ocean &&
        tile.main_type != TileLibrary.pit_deep_ocean;

    /// <summary>查找脚点或瞄准点所属的原版地块。</summary>
    /// <param name="map">当前施放所属的地图。</param>
    /// <param name="point">要查询的地图位置。</param>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 forward, bool faceRight,
        float time, float travel)
    {
        if (renderer.sprite == null) return false;
        float load = Mathf.SmoothStep(0f, 1f, time / Windup);
        float release = 1f - Mathf.SmoothStep(.15f, 1f, travel);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        Vector2 shift = -forward * (shoulder * load * release * (.20f + .20f * Mathf.Sin(Mathf.PI * travel)));
        FormNativeSpriteDeformation.SetAction(renderer,
            new Vector3(shift.x, shift.y, -shoulder * .20f * load * release), shoulder,
            renderer.transform.position, scale, null, Vector2.zero, actor.asset.can_flip ? faceRight : null);
        return true;
    }
}
