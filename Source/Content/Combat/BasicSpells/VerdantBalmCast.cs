using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一枚薄叶送到点中植被的枝干，按叶片携带的补量恢复生命。</summary>
internal static class VerdantBalmCast {
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.VerdantBalm", "element_root/wood",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
    };

    /// <summary>登记编号、灵力消耗、点选距离及一次最多补回的原版生命。</summary>
    internal const string AbilityId = "basic.verdant_balm";
    internal const float Cost = 3f, Range = 5f;
    internal const int RestoreLimit = 3;

    /// <summary>薄叶成形、贴到枝干、消退所用的世界秒数。</summary>
    internal const float ReleaseAt = .10f, ContactAt = .46f, SettleFor = .34f, EmptyFor = .16f;
    /// <summary>深伤分拍时，第一道绿脉亮起到第二拍复查的间隔。</summary>
    internal const float RecheckAfter = .28f;

    /// <summary>记住植被种类是否有原版游戏内置的图片。</summary>
    private static readonly Dictionary<BuildingAsset, bool> NativePlants = new();

    /// <summary>供正式入口在支付前检查点选。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">地块点选和可选的世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => FindSite(source, target) != null;

    /// <summary>原来的点选入口另查世界许可。</summary>
    /// <param name="source">用于量点选距离的施术者。</param>
    /// <param name="target">只接受地图点选。</param>
    private static WorldTile FindSite(Actor source, in ActiveAbilityTarget target) =>
        target.Object == null && FindSite(source, (Vector2)target.Position) is { } site &&
        Permits(target.WorldScope, site) ? site : null;

    /// <summary>原版每格只有一个建筑栏位，此处只选根部在该格的植被。</summary>
    /// <param name="source">用于量点选距离的施术者。</param>
    /// <param name="point">地图或阵位上的点选位置。</param>
    internal static WorldTile FindSite(Actor source, Vector2 point)
    {
        if (source?.data == null || !source.isAlive()) return null;
        if (!((point - source.current_position).sqrMagnitude <= Range * Range)) return null;
        Vector2Int cell = Vector2Int.FloorToInt(point);
        WorldTile tile = World.world?.GetTile(cell.x, cell.y);
        return tile?.building is { } candidate && candidate.current_tile == tile && CanRestore(candidate, tile) &&
               IsNativePlant(candidate.asset) ? tile : null;
    }

    /// <summary>按原版植被标记和内置资源辨认植被，其他模组的同类物件也需通过本检查。</summary>
    /// <param name="asset">植被的种类资料。</param>
    private static bool IsNativePlant(BuildingAsset asset)
    {
        if (!NativePlants.TryGetValue(asset, out bool native))
        {
            native = asset is { flora: true, is_vegetation: true, city_building: false } &&
                     !asset.isTemplateAsset() &&
                     Resources.LoadAll<Sprite>(asset.main_path + asset.id).Length > 0;
            NativePlants.Add(asset, native);
        }
        return native;
    }

    /// <summary>只补仍活着、尚有缺口且未在燃烧的植被。</summary>
    /// <param name="candidate">将要接触的原版植被。</param>
    /// <param name="tile">植被的根部格。</param>
    internal static bool CanRestore(Building candidate, WorldTile tile) =>
        candidate.data != null && candidate.isUsable() && candidate.isNormal() && !candidate.chopped &&
        !candidate.isUnderConstruction() && !candidate.hasStatus("burning") && !tile.isOnFire() &&
        candidate.hasHealth() && candidate.getHealth() < candidate.getMaxHealth();

    /// <summary>确认本次世界许可仍有效，且允许作用于根部格。</summary>
    /// <param name="scope">可选的世界许可。</param>
    /// <param name="tile">将要接触的根部格。</param>
    private static bool Permits(ConstructionWorldScope scope, WorldTile tile) =>
        scope == null || scope.IsValid() && scope.Allows(AbilityId, tile);

    /// <summary>复核活对象、根格和编号。原版更新同株资料时仍可继续。</summary>
    /// <param name="site">受理时的根部格。</param>
    /// <param name="plant">受理时的原株。</param>
    /// <param name="plantId">受理时的原株编号。</param>
    /// <param name="plantAsset">受理时的原株种类。</param>
    internal static string PlantIdentityFailure(WorldTile site, Building plant, long plantId, BuildingAsset plantAsset)
    {
        if (!ReferenceEquals(plant.current_tile, site)) return "养枝原株根格改变";
        if (!ReferenceEquals(site.building, plant)) return "养枝原格已换株";
        if (plant.data == null || plant.data.id != plantId) return "养枝原株编号失效";
        if (plant.asset != plantAsset) return "养枝原株种类改变";
        return null;
    }

    /// <summary>只补到生命上限，返回原版接口确认的增量。</summary>
    /// <param name="plant">已经复查的原株。</param>
    /// <param name="limit">这一拍的最高补量。</param>
    internal static int RestoreHealth(Building plant, int limit)
    {
        int before = plant.getHealth();
        plant.changeHealth(Mathf.Min(limit, plant.getMaxHealth() - before));
        return plant.getHealth() - before;
    }
}
