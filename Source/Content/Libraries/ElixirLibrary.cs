using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Components;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Libraries;

public class ElixirLibrary : DynamicAssetLibrary<ElixirAsset>
{
    private readonly HashSet<string> _unusedRecipes = new(StringComparer.Ordinal);

    /// <summary>提交已验证的丹方定义；同签名丹方复用现有动态资产。</summary>
    public ElixirAsset GetOrAddDefinition(ElixirRecipeDefinition definition, out bool created)
    {
        if (definition == null || string.IsNullOrEmpty(definition.AssetId) ||
            definition.Ingredients == null || definition.Ingredients.Length == 0)
            throw new ArgumentException("丹方定义无效", nameof(definition));
        ElixirAsset existing = get(definition.AssetId);
        if (existing != null)
        {
            created = false;
            return existing;
        }

        var asset = new ElixirAsset
        {
            id = definition.AssetId,
            ingredients = definition.Ingredients,
            recipe_context = definition.Context,
            Title = definition.Title, composition_seed = definition.Seed, Principles = definition.Principles, Weave = definition.Weave
        };
        try
        {
            ElixirEffectGenerator.GenerateElixirActions(asset);
            AddDynamic(asset);
            created = true;
            return asset;
        }
        catch
        {
            ModClass.L.StatusEffectLibrary.RemoveAll(new[] { asset.id });
            throw;
        }
    }

    /// <summary>从材料构造并提交运行时丹方。</summary>
    public ElixirAsset NewElixir(Entity[] ingredients)
    {
        ElixirRecipeDefinition definition = ElixirRecipeBuilder.Build(ingredients);
        return GetOrAddDefinition(definition, out _);
    }

    protected override void RemoveUnknownAssets(IEnumerable<string> candidates)
    {
        _unusedRecipes.Clear();
        _unusedRecipes.UnionWith(candidates);

        var world = ModClass.I.W;
        var inactive = Tags.Get<TagPrefab, TagRecycle>();
        foreach (Entity entity in world.Query<Elixir>().Entities)
            if (!entity.Tags.HasAny(inactive))
                _unusedRecipes.Remove(entity.GetComponent<Elixir>().elixir_id);
        foreach (Entity entity in world.Query<CraftingElixir>().Entities)
            if (!entity.Tags.HasAny(inactive))
                _unusedRecipes.Remove(entity.GetComponent<CraftingElixir>().elixir_id);
        foreach (Entity entity in world.Query<StatusComponent>().Entities)
            if (!entity.Tags.HasAny(inactive))
                _unusedRecipes.Remove(entity.GetComponent<StatusComponent>().id);

        foreach (Entity entity in world.Query<Crafting.ElixirCourse>().Entities)
            if (!entity.Tags.HasAny(inactive))
                foreach (var track in entity.GetComponent<Crafting.ElixirCourse>().Tracks)
                    _unusedRecipes.Remove(track.Formula);
        Autonomy.PopulationRegister.KeepPrescriptions(_unusedRecipes);
        if (_unusedRecipes.Count > 0) RemoveAll(_unusedRecipes);
    }

    protected override void OnRemoveDynamic(ElixirAsset asset)
    {
        ModClass.L.StatusEffectLibrary.RemoveAll(new[] { asset.id });
        base.OnRemoveDynamic(asset);
    }
}
