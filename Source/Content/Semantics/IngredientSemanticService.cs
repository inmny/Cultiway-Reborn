using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Semantics;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Semantics;

/// <summary>
/// 从材料实体的固有组件和来源资产声明即时构建语义档案，不持有独立缓存或存档数据。
/// </summary>
public static class IngredientSemanticService
{
    private const string ShapeContributorId = "content.ingredient.shape";
    private const string SourceSpeciesContributorId = "content.ingredient.source_species";
    private const string ElementRootContributorId = "content.ingredient.element_root";
    private const string XianBaseContributorId = "content.ingredient.xian_base";
    private const string JindanContributorId = "content.ingredient.jindan";
    private const string QualityContributorId = "content.ingredient.quality";

    /// <summary>
    /// 构建材料当前的语义档案。无效、已回收或缺少形态的实体返回空档案。
    /// </summary>
    public static SemanticProfile Build(Entity ingredient)
    {
        var builder = new SemanticProfileBuilder(ModClass.L.SemanticLibrary);
        if (ingredient.IsNull ||
            ingredient.Tags.Has<TagRecycle>() ||
            !ingredient.Tags.Has<TagIngredient>() ||
            !ingredient.TryGetComponent(out ItemShape itemShape))
        {
            return builder.Build();
        }

        var facts = new MaterialFacts(ingredient);
        AddShape(builder, ingredient, itemShape);
        if (facts.Lot.Batch != null)
        {
            var source = new SemanticSourceRef(ShapeContributorId, ingredient, facts.Lot.Form);
            float fraction = facts.Lot.Units * .01f;
            if (facts.Lot.Activity > 0) builder.Add(CultivationSemantics.Resource.Vitality,
                fraction * facts.Lot.Activity, SemanticScope.Intrinsic, source);
            if (facts.Lot.Conduction > 0) builder.Add(CultivationSemantics.Resource.Spirituality,
                fraction * facts.Lot.Conduction, SemanticScope.Intrinsic, source);
            if (facts.Lot.Supports(MaterialStructure.Charged))
                SemanticContributorTools.AddElements(builder, ElementComposition.Static.Lightning, fraction, SemanticScope.Intrinsic, source);
            if (facts.Lot.Supports(MaterialStructure.Cold))
                SemanticContributorTools.AddElements(builder, ElementComposition.Static.Ice, fraction, SemanticScope.Intrinsic, source);
            if (facts.Lot.Supports(MaterialStructure.Heat))
                SemanticContributorTools.AddElements(builder, ElementComposition.Static.Fire, fraction, SemanticScope.Intrinsic, source);
        }
        AddSourceSpecies(builder, ingredient, facts);
        AddElementRoot(builder, ingredient, facts);
        AddXianBase(builder, ingredient, facts);
        AddJindan(builder, ingredient, facts);
        AddQuality(builder, ingredient, facts);
        return builder.Build();
    }

    private static void AddShape(SemanticProfileBuilder builder, Entity ingredient, ItemShape itemShape)
    {
        var shape = itemShape.Type;
        if (shape == null) return;

        builder.Add(shape.semantics, 1f, SemanticScope.Intrinsic,
            new SemanticSourceRef(ShapeContributorId, ingredient, shape.id));
    }

    private static void AddSourceSpecies(SemanticProfileBuilder builder, Entity ingredient, in MaterialFacts facts)
    {
        var creation = facts.Creation;
        if (string.IsNullOrEmpty(creation.creator_asset_id)) return;

        var sourceAsset = AssetManager.actor_library.get(creation.creator_asset_id);
        if (sourceAsset == null) return;

        builder.Add(sourceAsset.GetExtend<ActorAssetExtend>().semantics, 1f, SemanticScope.Historical,
            new SemanticSourceRef(SourceSpeciesContributorId, ingredient, sourceAsset.id));
    }

    private static void AddElementRoot(SemanticProfileBuilder builder, Entity ingredient, in MaterialFacts facts)
    {
        if (facts.Root is not { } root) return;

        var rootType = root.Type;
        var source = new SemanticSourceRef(ElementRootContributorId, ingredient, rootType?.id);
        var multiplier = 1f + Mathf.Log(1f + root.GetStrength(), 2f) * 0.25f;
        if (rootType != null) builder.Add(rootType.Semantics, multiplier, SemanticScope.Intrinsic, source);
        SemanticContributorTools.AddElements(builder,
            new ElementComposition(root.Iron, root.Wood, root.Water, root.Fire, root.Earth, root.Neg, root.Pos,
                root.Entropy),
            multiplier, SemanticScope.Intrinsic, source);
    }

    private static void AddXianBase(SemanticProfileBuilder builder, Entity ingredient, in MaterialFacts facts)
    {
        if (facts.Foundation is not { } xianBase) return;

        var source = new SemanticSourceRef(XianBaseContributorId, ingredient);
        var elementTotal = Mathf.Max(0f, xianBase.iron)
                           + Mathf.Max(0f, xianBase.wood)
                           + Mathf.Max(0f, xianBase.water)
                           + Mathf.Max(0f, xianBase.fire)
                           + Mathf.Max(0f, xianBase.earth);
        if (elementTotal > 0f)
        {
            SemanticContributorTools.AddElements(builder,
                new ElementComposition(xianBase.iron, xianBase.wood, xianBase.water, xianBase.fire,
                    xianBase.earth),
                1f, SemanticScope.Intrinsic, source);
        }

        var jing = Mathf.Max(0f, xianBase.jing);
        var qi = Mathf.Max(0f, xianBase.qi);
        var shen = Mathf.Max(0f, xianBase.shen);
        var threeHuaTotal = jing + qi + shen;
        if (threeHuaTotal <= 0f) return;

        builder.Add(CultivationSemantics.Resource.Vitality, (jing + qi) / threeHuaTotal,
            SemanticScope.Intrinsic, source);
        builder.Add(CultivationSemantics.Resource.Spirituality, shen / threeHuaTotal,
            SemanticScope.Intrinsic, source);
    }

    private static void AddJindan(SemanticProfileBuilder builder, Entity ingredient, in MaterialFacts facts)
    {
        if (facts.Core is not { } jindan) return;

        var multiplier = 1f + Mathf.Log(1f + Mathf.Max(0f, jindan.strength), 2f) * 0.25f
                         + jindan.stage * 0.2f;
        builder.Add(CultivationSemantics.Realm.Jindan, multiplier, SemanticScope.Intrinsic,
            new SemanticSourceRef(JindanContributorId, ingredient, jindan.formation.signature));
        builder.Add(SemanticDescriptor.Weighted(jindan.formation.semantics), multiplier,
            SemanticScope.Intrinsic,
            new SemanticSourceRef(JindanContributorId, ingredient, jindan.formation.signature));
    }

    private static void AddQuality(SemanticProfileBuilder builder, Entity ingredient, in MaterialFacts facts)
    {
        if (!ingredient.HasComponent<ItemLevel>()) return;
        var level = facts.Level;

        builder.Add(CultivationSemantics.Material.Quality, (int)level / 9f,
            SemanticScope.Intrinsic, new SemanticSourceRef(QualityContributorId, ingredient));
    }
}
