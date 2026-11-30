using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在选中的地面扫过一盏薄照灯，每次施放只解除同一敌人一次隐匿。</summary>
/// <param name="order">正式点选及本次任务范围。</param>
/// <param name="power">阵位的聚光强度，超过普通亮度的部分可拖慢刚显形的人。</param>
/// <param name="scale">扫光实际半径的倍率。</param>
/// <param name="appearance">灯体的大小与生长节奏。</param>
/// <param name="targets">整组只显形一次时共用的目标记录。</param>
internal static class RevealGleamCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RevealGleam", "element_root/pos",
        Cost, Range, Radius,
ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>基础法术和实录共用的编号。</summary>
    internal const string AbilityId = "basic.reveal_gleam";

    /// <summary>灵力费用、点选距离、扫光半径和亮带宽度。距离以地块计。</summary>
    internal const float Cost = 5f, Range = 4f, Radius = 1.1f, BandWidth = .26f;

    /// <summary>聚晕、扫光和收灯经过的世界秒数。</summary>
    internal const float GatherFor = .13f, SweepFor = .23f, RecoverFor = .18f;

    /// <summary>支付前验证正式地面点选。</summary>
    /// <param name="source">施术者。</param><param name="target">点选和任务许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) => CanPlaceAt(source, target.Position, target);

    /// <summary>落点必须在近处的实地，并且本次任务允许使用法术。</summary>
    /// <param name="source">施术者。</param><param name="point">未吸附到格心的点选。</param>
    /// <param name="target">点选和任务许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        target.Object == null && CanShineAt(source, point, target);

    internal static bool CanShineAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        source?.data != null && source.isAlive() &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && IsLand(TileAt(World.world, point), target);

    /// <summary>从灯的地面落点逐点查光路，墙格和任务禁区遮光，敌方屏障沿用正式拦截检查。</summary>
    /// <param name="point">画面中的地面像素或候选敌人脚点。</param>
    internal static int Reveal(Actor actor)
    {
        if (!CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Concealed, out _)) return 0;
        int removed = CombatStatusEffects.RemoveStatus(actor, StatusEffects.Concealed);
        if (removed > 0) actor.updateStats();
        return removed;
    }

    internal static bool IsExposed(MapBox map, Vector2 centre, Vector2 point, in ActiveAbilityTarget order,
        Kingdom kingdom, long source)
    {
        if (!Passes(TileAt(map, point), order)) return false;
        int left = Mathf.CeilToInt(Mathf.Min(centre.x, point.x)) - 1;
        int right = Mathf.FloorToInt(Mathf.Max(centre.x, point.x));
        int bottom = Mathf.CeilToInt(Mathf.Min(centre.y, point.y)) - 1;
        int top = Mathf.FloorToInt(Mathf.Max(centre.y, point.y));
        var start = new AbilityCapsule(0, centre, centre, 0f, null);
        var end = new AbilityCapsule(0, point, point, 0f, null);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            if (Passes(map.GetTile(column, row), order)) continue;
            Vector3 cellCentre = new(column + .5f, row + .5f, 0f);
            var wall = new AbilityCapsule(0, cellCentre, cellCentre, 0f, null, halfExtents: Vector3.one * .5f);
            if (AbilityPairSweep.Find(start, end, wall, wall, out _, out _, out _)) return false;
        }
        return !ConstructedAbilityService.TryClipSweepRay(centre, point, kingdom, source, out _);
    }

    /// <summary>原版墙、山和任务禁止的地块都会截断这条光路。</summary>
    /// <param name="tile">经过的地图格。</param><param name="target">本次任务许可。</param>
    internal static bool Passes(WorldTile tile, in ActiveAbilityTarget target) =>
        tile?.Type is { block: false, wall: false, mountains: false } &&
        tile.top_type is not ({ wall: true } or { block: true }) &&
        target.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>灯只能落在可通光的实地。</summary>
    /// <param name="tile">选中的地图格。</param><param name="target">本次任务许可。</param>
    internal static bool IsLand(WorldTile tile, in ActiveAbilityTarget target) =>
        Passes(tile, target) && tile.Type is { ground: true, liquid: false };

    /// <summary>把准确平面坐标换成原版地图格。</summary>
    /// <param name="map">本次世界。</param><param name="point">实际平面位置。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
}
