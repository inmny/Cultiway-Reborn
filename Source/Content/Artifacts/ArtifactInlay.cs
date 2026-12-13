using System.Linq;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Content.Sects;
using Cultiway.Core.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Artifacts;

/// <summary>实际装入的导灵部件。记录完整度和真实接通次数，设计图不携带活动部件。</summary>
internal struct ArtifactInlay : IComponent
{
    /// <summary>供查看与维修使用的槽位、完好模型和材料来源。</summary>
    internal const int Capacity = 24;
    public string Slot, Variant, Source, Element;
    /// <summary>剩余承载次数、累计释放和上一次维修用料。</summary>
    public int Remaining, Releases;
    public string LastRepair;
    public int Repairs;
    public MaterialLot Replacement;
    // 每满一轮真实接招，下次修补可多承载四次，最多三阶。
    internal readonly int Limit => Capacity + 4 * System.Math.Min(3, Releases / Capacity);

    /// <summary>旧器物以首路保存，其余部位独立计数。数组只位于根部，改动时复制。</summary>
    public ArtifactInlay[] Other;

    internal readonly IEnumerable<ArtifactInlay> Paths()
    {
        yield return this;
        if (Other != null) foreach (var path in Other) yield return path;
    }

    internal readonly ArtifactInlay Match(string element)
    {
        var match = Element == element && Remaining > 0 ? this : default;
        if (Other != null)
            foreach (var path in Other)
                if (path.Element == element && path.Remaining > match.Remaining) match = path;
        return match;
    }

    internal readonly bool Connected
    {
        get
        {
            if (Remaining > 0) return true;
            if (Other != null) foreach (var path in Other) if (path.Remaining > 0) return true;
            return false;
        }
    }

    internal readonly bool Worn => Paths().Any(path => path.Remaining < path.Limit);

    /// <summary>整矿与分离出的主晶共用原矿的主晶形态。研磨和伴生矿只贡献加工物性。</summary>
    internal static int MountCode(ArtifactAppearanceVariantDef variant, MaterialLot lot) =>
        variant.Inlay != null && lot.Form == "Whole" && !lot.NaturalSide &&
        (new NaturalForm(lot.NaturalCode) is { Valid: true, Ore: true } ||
         lot.NaturalCode >> 26 == 2 && lot.Supports(MaterialStructure.ThunderVein)) ? lot.NaturalCode : 0;

    /// <summary>装配和定型按同一顺序分配已投入的实物，一份材料只交给一个槽位。</summary>
    internal static void Install(Entity item, ArtifactMaterialData data)
    {
        if (!item.TryGetComponent(out ArtifactAppearance appearance)) return;
        var used = new HashSet<string>();
        var paths = new List<ArtifactInlay>();
        foreach (var part in appearance.parts)
        {
            var variant = ArtifactAppearanceCatalogLoader.Current.Modules[part.module].GetVariant(part.variant);
            if (variant == null || variant.MaterialStructure == MaterialStructure.None) continue;
            foreach (var input in data.materials)
            {
                if (!input.lot.Supports(variant.MaterialStructure, 20) || string.IsNullOrEmpty(input.lot.Batch) ||
                    !used.Add(input.lot.Batch)) continue;
                if (!string.IsNullOrEmpty(variant.Conducts)) paths.Add(new ArtifactInlay
                {
                    Slot = part.slot, Variant = part.variant, Element = variant.Conducts,
                    Source = input.lot.Batch, Remaining = Capacity
                });
                break;
            }
        }
        if (paths.Count == 0) return;
        var root = paths[0];
        if (paths.Count > 1) root.Other = paths.Skip(1).ToArray();
        item.AddComponent(root);
    }

    private static void Store(Entity item, ArtifactInlay root, ArtifactInlay path, string previous = null)
    {
        previous ??= path.Source;
        if (previous == root.Source) item.Set(path);
        else
        {
            root.Other = root.Other.ToArray();
            root.Other[System.Array.FindIndex(root.Other, p => p.Source == previous)] = path;
            item.Set(root);
        }
    }

    /// <summary>真实出手仅磨损当时选中的通路，同一器物上的其他部件保持独立。</summary>
    internal static void Released(Entity item, string source, string element)
    {
        if (item.IsNull || !item.TryGetComponent(out ArtifactInlay root)) return;
        var path = root.Paths().FirstOrDefault(p => p.Source == source && p.Element == element);
        if (path.Remaining <= 0) return;
        path.Releases++;
        if (--path.Remaining == 0) path.SetAppearance(item, false);
        Store(item, root, path);
    }

    /// <summary>一次用一份粉料修补最缺损的一路。</summary>
    internal static bool TryRepair(ActorExtend owner, Entity item, Entity filler)
    {
        if (!item.IsAvailable() || !item.TryGetComponent(out ArtifactInlay inlay) || !inlay.Worn ||
            owner.IsArtifactEquipped(item) || item.HasComponent<ArtifactDeployment>() ||
            !owner.GetItems().Contains(item) || !owner.GetItems().Contains(filler) || !CanRepair(filler)) return false;
        var path = inlay.Paths().OrderBy(p => p.Remaining).First();
        path.LastRepair = filler.GetComponent<MaterialLot>().Batch;
        path.Remaining = path.Limit;
        path.Repairs++;
        path.SetAppearance(item, true);
        Store(item, inlay, path);
        filler.DeleteEntity();
        return true;
    }

    /// <summary>旧部件退出当前通路，炼制时的投入记录仍保存在器物上。新件按新批号重新磨合。</summary>
    internal static bool Replace(ActorExtend owner, Entity item, string source, Entity stock)
    {
        if (!item.IsAvailable() || !item.TryGetComponent(out ArtifactInlay root) || !MaterialWorkshop.Available(stock) ||
            !stock.TryGetComponent(out MaterialLot lot) || string.IsNullOrEmpty(lot.Batch) ||
            owner.IsArtifactEquipped(item) || item.HasComponent<ArtifactDeployment>() ||
            !owner.GetItems().Contains(item) || !owner.GetItems().Contains(stock)) return false;
        var path = root.Paths().FirstOrDefault(p => p.Source == source);
        if (path.Source == null || path.Remaining > 0 || !Fits(item, path, lot)) return false;
        path.SetAppearance(item, true, lot);
        path.Replacement = lot;
        path.Releases = path.Repairs = 0;
        path.LastRepair = null;
        path.Remaining = Capacity;
        path.Source = lot.Batch;
        Store(item, root, path, source);
        stock.DeleteEntity();
        return true;
    }

    internal static bool Fits(Entity item, ArtifactInlay path, MaterialLot lot)
    {
        if (!item.TryGetComponent(out ArtifactAppearance appearance)) return false;
        foreach (var part in appearance.parts)
        {
            if (part.slot != path.Slot) continue;
            var module = ArtifactAppearanceCatalogLoader.Current.Modules[part.module];
            return module.GetVariant(path.Variant) is { } variant && lot.Supports(variant.MaterialStructure, 20);
        }
        return false;
    }

    /// <summary>库内按贡献消耗选能修复当前断纹的替料。借用品不得拆解。</summary>
    internal static Entity FindSupply(ActorExtend owner)
    {
        var sect = owner.sect;
        if (sect == null || sect.isRekt()) return default;
        return sect.Treasures.GetStoredItems()
            .Where(candidate => CanRepair(candidate) && SectTreasurePolicy.CanClaim(owner.Base, candidate) &&
                ModClass.L.SpecialItemCategoryLibrary.Resolve(candidate)?.withdrawalMode == SpecialItemWithdrawalMode.Transfer)
            .OrderBy(candidate => SectTreasurePolicy.GetClaimCost(owner.Base, candidate))
            .FirstOrDefault();
    }

    /// <summary>玩家确认时重新核对价格和状态。实际领到的粉料仍走随身维修。</summary>
    internal static bool ClaimAndRepair(ActorExtend owner, Entity item, Entity supply, int price)
    {
        if (!item.IsAvailable() || !item.TryGetComponent(out ArtifactInlay inlay) || !inlay.Worn ||
            owner.IsArtifactEquipped(item) || item.HasComponent<ArtifactDeployment>() || !owner.GetItems().Contains(item) ||
            supply.IsNull || FindSupply(owner) != supply || SectTreasurePolicy.GetClaimCost(owner.Base, supply) != price ||
            !SectTreasureService.TryClaim(owner.Base, supply)) return false;
        return TryRepair(owner, item, supply);
    }

    /// <summary>只有已加工且导灵充足的粉料才能补纹。</summary>
    internal static bool CanRepair(Entity item) => item.TryGetComponent(out MaterialLot lot) && lot.Form == "Powder" &&
        lot.Conductive && MaterialWorkshop.Available(item);

    /// <summary>复制部件数组，正在飞行的原模型继续使用出手时的结构。</summary>
    private readonly void SetAppearance(Entity item, bool intact, MaterialLot? replacement = null)
    {
        var appearance = item.GetComponent<ArtifactAppearance>();
        var parts = appearance.parts.ToArray();
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].slot != Slot) continue;
            var module = ArtifactAppearanceCatalogLoader.Current.Modules[parts[i].module];
            string damaged = module.GetVariant(Variant)?.BrokenVariant;
            if (string.IsNullOrEmpty(damaged) || module.GetVariant(damaged) == null) return;
            parts[i].variant = intact ? Variant : damaged;
            if (replacement.HasValue)
                parts[i].natural_code = MountCode(module.GetVariant(Variant), replacement.Value);
            appearance.parts = parts;
            item.Set(appearance);
            return;
        }
    }
}
