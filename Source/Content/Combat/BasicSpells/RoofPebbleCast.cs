using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>檐砾固定一座原版人类住宅，只在下降末段触到原屋屋面时削减生命。</summary>
internal static partial class RoofPebbleCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RoofPebble", "element_root/earth",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术的编号、灵力消耗和点选半径。</summary>
    internal const string AbilityId = "basic.roof_pebble";
    internal const float Cost = 5f, Range = 4f;

    /// <summary>石身半径、出手时点、回身时点和两种收势的时长。</summary>
    internal const float Radius = .22f;
    internal const float Release = .15f, Recover = .33f, Scatter = .36f, Withdraw = .12f, Step = .018f;

    /// <summary>正式支付前只读检查点选位置、建筑种类和可读屋面。</summary>
    /// <param name="source">准备出手的人物。</param>
    /// <param name="target">地图点选和世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => TargetTile(source, target) != null;

    /// <summary>只接受四格内、仍可使用的原版人类住宅占地。</summary>
    /// <param name="source">从脚下量距的人物。</param>
    /// <param name="target">本次地图点选。</param>
    private static WorldTile TargetTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null ||
            !(((Vector2)target.Position - source.current_position).sqrMagnitude <= Range * Range)) return null;
        WorldTile tile = TileAt(World.world, target.Position);
        Building candidate = tile?.building;
        if (!IsHouse(candidate) || candidate.current_tile is not { } foot || foot.building != candidate ||
            !Permitted(target.WorldScope, tile, foot)) return null;
        return ReadRoof(candidate.calculateMainSprite()) != null ? tile : null;
    }

    /// <summary>核对原版住宅编号、已建成状态及完好的屋身。</summary>
    /// <param name="building">格子当前登记的建筑。</param>
    internal static bool IsHouse(Building building) =>
        building?.data != null && building.asset is
        {
            city_building: true, building_type: BuildingType.Building_Civ, type: "type_house", flora: false,
            id: "house_human_0" or "house_human_1" or "house_human_2" or "house_human_3" or "house_human_4" or "house_human_5"
        } && building.isUsable() && building.isNormal() && !building.isUnderConstruction() &&
        building.isAnimationState(BuildingAnimationState.Normal);

    /// <summary>同时检查点中的格子和原建筑的地基。</summary>
    /// <param name="scope">本次行动的动态许可。</param>
    /// <param name="picked">点选格。</param>
    /// <param name="foot">地基格。</param>
    private static bool Permitted(ConstructionWorldScope scope, WorldTile picked, WorldTile foot) =>
        scope == null || scope.IsValid() && scope.Allows(AbilityId, picked) &&
        (picked == foot || scope.Allows(AbilityId, foot));

    internal static Vector3 LaunchAt(Actor source, Vector2 direction, Vector3 aim, float distance)
    {
        Vector3 launch = SpatialActorPose.Hand(source, direction, Mathf.Min(.32f, distance * .22f));
        launch.z = Mathf.Max(launch.z + GroundAt(launch) + .15f, aim.z + Radius + .14f);
        return launch;
    }

    internal static float FlightTime(float distance) => Mathf.Lerp(.33f, .48f, Mathf.Clamp01(distance / Range));

    internal static Vector3 Curve(Vector3 launch, Vector3 aim, Vector2 direction, float progress, float power = 1f)
    {
        float travel = progress * (1.55f - .55f * progress);
        Vector3 point = Vector3.Lerp(launch, aim, travel);
        float bow = .14f * Mathf.Sin(Mathf.PI * progress);
        point += new Vector3(-direction.y * bow, direction.x * bow, 0f);
        float rise = .64f + 1.6f * Mathf.Max(0f, power - 1f);
        point.z = Mathf.Lerp(launch.z, aim.z, progress) +
            rise * Mathf.Sin(Mathf.PI * progress) - .54f * Mathf.Pow(progress, 5f);
        return point;
    }

    internal static int HitRoof(Building house, Actor source, int damage)
    {
        int before = house.getHealth();
        damage = Mathf.Min(before - 1, damage);
        if (damage > 0)
            house.getHit(damage, pFlash: false, pAttackType: AttackType.Other, pAttacker: source,
                pSkipIfShake: false, pCheckDamageReduction: false);
        return before - house.getHealth();
    }

    internal static bool PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 direction, float time)
    {
        if (time >= Recover || renderer.sprite == null) return false;
        float gather = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, Release, time));
        float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, Release, time)) *
            (1f - Mathf.InverseLerp(Release, Recover, time));
        Vector3 shift = (Vector3)direction * (.12f * push - .08f * gather) +
            Vector3.forward * (.05f * push - .04f * gather);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, shift, renderer.sprite.bounds.size.y * scale * .55f,
            renderer.transform.position, scale, null, new Vector2(.07f * push, -.06f * gather),
            flipX: Mathf.Abs(direction.x) > .01f ? direction.x > 0f : actor.flip);
        return true;
    }

    /// <summary>取实际地图坐标所在格。</summary>
    /// <param name="map">所属世界。</param>
    /// <param name="point">地图平面位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>共同世界高度的地表基准。</summary>
    /// <param name="at">地图平面位置。</param>
    internal static float GroundAt(Vector2 at) => ConstructedAbilityService.BodyTerrain?.Sample(at.x, at.y) ?? 0f;
}
