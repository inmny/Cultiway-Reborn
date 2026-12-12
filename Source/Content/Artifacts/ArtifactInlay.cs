using System.Linq;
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

    /// <summary>只在正式炼制定型时结合所选模型和实物装入。</summary>
    internal static void Install(Entity item, ArtifactMaterialData data)
    {
        if (!item.TryGetComponent(out ArtifactAppearance appearance)) return;
        foreach (var part in appearance.parts)
        {
            var variant = ArtifactAppearanceCatalogLoader.Current.Modules[part.module].GetVariant(part.variant);
            if (variant == null || variant.MaterialStructure == MaterialStructure.None || string.IsNullOrEmpty(variant.Conducts)) continue;
            foreach (var input in data.materials)
            {
                if ((input.lot.Structure & variant.MaterialStructure) != variant.MaterialStructure) continue;
                item.AddComponent(new ArtifactInlay
                {
                    Slot = part.slot, Variant = part.variant, Element = variant.Conducts,
                    Source = input.lot.Batch, Remaining = Capacity
                });
                return;
            }
        }
    }

    /// <summary>真正出手才磨损。来自上一件法宝的延迟通知不能改动新部件。</summary>
    internal static void Released(Entity item, string source, string element)
    {
        if (item.IsNull || !item.TryGetComponent(out ArtifactInlay inlay) || inlay.Source != source ||
            inlay.Remaining <= 0 || inlay.Element != element) return;
        inlay.Releases++;
        if (--inlay.Remaining == 0) inlay.SetAppearance(item, false);
        item.Set(inlay);
    }

    /// <summary>只在离身且没有部署时维修。用量与导灵要求按功能判断。</summary>
    internal static bool TryRepair(ActorExtend owner, Entity item, Entity filler)
    {
        if (!item.IsAvailable() || !item.TryGetComponent(out ArtifactInlay inlay) || inlay.Remaining == Capacity ||
            owner.IsArtifactEquipped(item) || item.HasComponent<ArtifactDeployment>() ||
            !owner.GetItems().Contains(item) || !owner.GetItems().Contains(filler) || !CanRepair(filler)) return false;
        var lot = filler.GetComponent<MaterialLot>();
        inlay.LastRepair = lot.Batch;
        inlay.Remaining = Capacity;
        inlay.SetAppearance(item, true);
        item.Set(inlay);
        filler.DeleteEntity();
        return true;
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
        if (!item.IsAvailable() || !item.TryGetComponent(out ArtifactInlay inlay) || inlay.Remaining == Capacity ||
            owner.IsArtifactEquipped(item) || item.HasComponent<ArtifactDeployment>() || !owner.GetItems().Contains(item) ||
            supply.IsNull || FindSupply(owner) != supply || SectTreasurePolicy.GetClaimCost(owner.Base, supply) != price ||
            !SectTreasureService.TryClaim(owner.Base, supply)) return false;
        return TryRepair(owner, item, supply);
    }

    /// <summary>只有已加工且导灵充足的粉料才能补纹。</summary>
    internal static bool CanRepair(Entity item) => item.TryGetComponent(out MaterialLot lot) && lot.Form == "Powder" &&
        lot.Units >= 20 && lot.Conduction >= .5f && MaterialWorkshop.Available(item);

    /// <summary>复制部件数组，正在飞行的原模型继续使用出手时的结构。</summary>
    private readonly void SetAppearance(Entity item, bool intact)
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
            appearance.parts = parts;
            item.Set(appearance);
            return;
        }
    }
}
