using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从锁定的沙岸送热入水，接触时只翻起点选的一格裸沙。</summary>
/// <param name="order">点选位置与本次世界许可。</param>
/// <param name="tile">受理时锁定的原版浅水格。</param>
/// <param name="shore">两片热根共用的原版四邻沙岸。</param>
/// <param name="appearance">巨相的可见尺度和生长时间。</param>
internal static class DryShoreCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.DryShore", "element_root/fire",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>基础法术编号。</summary>
    internal const string AbilityId = "basic.dry_shore";

    /// <summary>点选距离与实际灵力消耗。</summary>
    internal const float Range = 3.5f, Cost = 4f;

    /// <summary>蓄热、行进、水汽散去和空收的世界秒数。</summary>
    internal const float GatherTime = .17f, TravelTime = .33f, SteamTime = .64f;

    /// <summary>在支付前检查点选格、距离、许可和四邻沙岸。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">本次地面点选。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        TryFindShore(source, target, out _, out _);

    /// <summary>在四邻里选离施术者最近的裸沙，以其边缘确定入水来向。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">本次地面点选。</param>
    /// <param name="water">合法时返回点选的浅水格。</param>
    /// <param name="sand">合法时返回锁定的干沙邻格。</param>
    /// <param name="fromBehind">主阵位只能从朝向施术者的邻格借岸。</param>
    internal static bool TryFindShore(Actor source, in ActiveAbilityTarget target, out WorldTile water, out WorldTile sand,
        bool fromBehind = false)
    {
        water = null;
        sand = null;
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || target.Object != null ||
            !WithinRange(source, target.Position)) return false;

        Vector2Int cell = Vector2Int.FloorToInt(target.Position);
        water = map.GetTile(cell.x, cell.y);
        if (!CanDry(map, water, target)) return false;

        if (fromBehind)
        {
            Vector2 towardSource = source.current_position - (Vector2)water.posV3;
            sand = Mathf.Abs(towardSource.x) >= Mathf.Abs(towardSource.y)
                ? map.GetTile(water.x + (towardSource.x < 0f ? -1 : 1), water.y)
                : map.GetTile(water.x, water.y + (towardSource.y < 0f ? -1 : 1));
            return IsBareSand(sand);
        }

        float nearest = float.PositiveInfinity;
        foreach (WorldTile neighbour in water.neighbours)
        {
            if (!IsBareSand(neighbour)) continue;
            float distance = ((Vector2)neighbour.posV3 - source.current_position).sqrMagnitude;
            if (distance >= nearest) continue;
            nearest = distance;
            sand = neighbour;
        }
        return sand != null;
    }

    /// <summary>点选距离按人物当前脚位量到点击位置。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">原版点选位置。</param>
    private static bool WithinRange(Actor source, Vector2 point) =>
        (point - source.current_position).sqrMagnitude <= Range * Range;

    /// <summary>只认无覆盖、未冻、无建筑的原版裸沙。</summary>
    /// <param name="cell">检查的原版邻格。</param>
    internal static bool IsBareSand(WorldTile cell) =>
        cell != null && cell.main_type == TileLibrary.sand && cell.Type == TileLibrary.sand &&
        cell.top_type == null && cell.building == null && !cell.isFrozen() && !cell.isOnFire();

    /// <summary>查原版浅水和许可，再查原版即时单位位置。格子的单位名单原版每隔几帧才刷新。</summary>
    /// <param name="map">当前游戏世界。</param>
    /// <param name="water">实际要改变的唯一格。</param>
    /// <param name="target">本次世界许可。</param>
    private static bool CanDry(MapBox map, WorldTile water, in ActiveAbilityTarget target)
    {
        if (!GeneralSettings.EnableSkillSystems || water == null || water.main_type != TileLibrary.shallow_waters ||
            water.Type != TileLibrary.shallow_waters || water.top_type != null ||
            water.Type.increase_to != TileLibrary.sand || water.building != null || water.isFrozen() ||
            !MapAction.checkTileDamageGaiaCovenant(water, true) ||
            target.WorldScope?.IsValid() == false || target.WorldScope?.Allows(AbilityId, water) == false)
            return false;

        foreach (Actor unit in map.units.getSimpleList())
        {
            if (unit.isAlive() && (unit.current_tile == water || Vector2Int.FloorToInt(unit.current_position) == water.pos))
                return false;
        }
        return true;
    }

    internal static bool PaintSending(Actor actor, SpriteRenderer renderer, Vector2 facing, float elapsed,
        float released = GatherTime)
    {
        if (elapsed < 0f || renderer.sprite == null) return false;
        float gather = Mathf.Clamp01(elapsed / GatherTime);
        float send = released < 0f ? 0f : Mathf.Clamp01((elapsed - released) / .23f);
        float lean = released < 0f || elapsed < released
            ? -.09f * Mathf.Sin(gather * Mathf.PI * .5f)
            : -.09f * (1f - send) + .22f * Mathf.Sin(send * Mathf.PI);
        if (send >= 1f) return false;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, facing * lean,
            renderer.sprite.bounds.size.y * scale * .65f, renderer.transform.position, scale, null, Vector2.zero,
            flipX: Mathf.Abs(facing.x) > .01f ? facing.x > 0f : actor.flip);
        return true;
    }
}
