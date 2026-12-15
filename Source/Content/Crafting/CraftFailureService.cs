using System;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Crafting;

public static class CraftFailureService
{
    private const string ElixirNameKey = "Cultiway.CraftWaste.Name.Elixir";
    private const string ElixirNameFormatKey = "Cultiway.CraftWaste.Name.Elixir.Format";
    private const string ArtifactNameKey = "Cultiway.CraftWaste.Name.Artifact";
    private const string ArtifactNameFormatKey = "Cultiway.CraftWaste.Name.Artifact.Format";

    public static bool Fail(Entity craftingItem, CraftFailureReason reason)
    {
        if (!TryResolveProcess(craftingItem, out CraftProcessType process, out string originalName)) return false;
        return FailCore(craftingItem, process, reason, originalName);
    }

    public static bool Fail(Entity craftingItem, CraftProcessType process, CraftFailureReason reason)
    {
        if (craftingItem.IsNull || craftingItem.HasComponent<CraftWaste>()) return false;
        string originalName = ResolveOriginalName(craftingItem, process);
        return FailCore(craftingItem, process, reason, originalName);
    }

    private static bool FailCore(Entity craftingItem, CraftProcessType process,
        CraftFailureReason reason, string originalName)
    {
        if (craftingItem.IsNull || craftingItem.HasComponent<CraftWaste>()) return false;
        var ingredients = craftingItem.GetRelations<CraftOccupyingRelation>();
        var inputs = new CraftOccupyingRelation[ingredients.Length];
        for (int i = 0; i < ingredients.Length; i++) inputs[i] = ingredients[i];
        // 已完成的步骤才算投入。预留中的余料解除占用后仍归原持有人。
        int committed = inputs.Length;
        if (craftingItem.TryGetComponent(out CraftSession current))
            Core.Testing.ExperimentSession.Current?.Record($"failed.{process}.{reason}", current.actor_id, craftingItem.Pid);
        if (reason == CraftFailureReason.Interrupted && craftingItem.HasComponent<CraftSession>())
        {
            if (craftingItem.TryGetComponent(out CraftingElixir pill)) committed = pill.progress;
            if (craftingItem.TryGetComponent(out CraftingArtifact artifact)) committed = artifact.progress;
        }
        for (int i = 0; i < inputs.Length; i++)
        {
            var item = inputs[i].item;
            int step = inputs[i].sequence > 0 ? inputs[i].sequence - 1 : i;
            if (item.IsNull) continue;
            if (step < committed) item.DeleteEntity();
            else
            {
                craftingItem.RemoveRelation<CraftOccupyingRelation>(item);
                item.RemoveTag<TagConsumed>();
            }
        }

        // 尚未投入任何东西时只撤销订单。否则可反复开工凭空复制带完整部件的废品。
        if (reason == CraftFailureReason.Interrupted && committed == 0 && craftingItem.HasComponent<CraftSession>())
        {
            craftingItem.DeleteEntity();
            return true;
        }
        if (craftingItem.HasComponent<CraftingElixir>()) craftingItem.RemoveComponent<CraftingElixir>();
        if (craftingItem.HasComponent<CraftingArtifact>()) craftingItem.RemoveComponent<CraftingArtifact>();
        if (craftingItem.HasComponent<CraftSession>()) craftingItem.RemoveComponent<CraftSession>();
        if (craftingItem.HasComponent<Elixir>()) craftingItem.RemoveComponent<Elixir>();
        if (craftingItem.HasComponent<Artifact>()) craftingItem.RemoveComponent<Artifact>();
        craftingItem.RemoveTags(Tags.Get<TagElixirRestore, TagElixirStatusGain, TagElixirDataGain>());
        if (!craftingItem.Tags.Has<TagUncompleted>()) craftingItem.AddTag<TagUncompleted>();
        craftingItem.AddComponent(new CraftWaste
        {
            process = process,
            reason = reason,
        });

        string wasteName = ComposeWasteName(process, originalName);
        if (craftingItem.HasName)
            craftingItem.GetComponent<EntityName>().value = wasteName;
        else
            craftingItem.AddComponent(new EntityName(wasteName));

        ModClass.LogWarning($"炼制品 {craftingItem.Id} 转为 {wasteName}，原因: {reason}");
        return true;
    }

    private static bool TryResolveProcess(Entity craftingItem,
        out CraftProcessType process, out string originalName)
    {
        process = default;
        originalName = null;
        if (craftingItem.IsNull || craftingItem.HasComponent<CraftWaste>()) return false;
        if (craftingItem.TryGetComponent(out CraftingElixir _))
            process = CraftProcessType.Alchemy;
        else if (craftingItem.HasComponent<CraftingArtifact>())
            process = CraftProcessType.ArtifactRefining;
        else if (craftingItem.TryGetComponent(out CraftSession session))
            process = session.process;
        else
            return false;
        originalName = ResolveOriginalName(craftingItem, process);
        return true;
    }

    private static string ResolveOriginalName(Entity craftingItem, CraftProcessType process)
    {
        if (process == CraftProcessType.Alchemy &&
            craftingItem.TryGetComponent(out CraftingElixir craftingElixir))
        {
            ElixirAsset asset = string.IsNullOrEmpty(craftingElixir.elixir_id)
                ? null
                : Libraries.Manager.ElixirLibrary.get(craftingElixir.elixir_id);
            if (asset != null) return asset.GetName();
        }
        return craftingItem.HasName ? craftingItem.Name.value : null;
    }

    private static string ComposeWasteName(CraftProcessType process, string originalName)
    {
        string nameKey = process == CraftProcessType.Alchemy ? ElixirNameKey : ArtifactNameKey;
        if (string.IsNullOrWhiteSpace(originalName)) return nameKey.Localize();
        string formatKey = process == CraftProcessType.Alchemy ? ElixirNameFormatKey : ArtifactNameFormatKey;
        return string.Format(formatKey.Localize(), originalName);
    }
}
