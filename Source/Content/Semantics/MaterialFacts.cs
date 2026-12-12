using System;
using Cultiway.Content.Components;
using Cultiway.Content.CreatureCompositions.Components;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Semantics;

/// <summary>一次读出原料的实际组件。旧物品的查询只推导天然性质，不改写存档。</summary>
internal readonly struct MaterialFacts
{
    internal readonly ItemShape Shape;
    internal readonly ItemLevel Level;
    internal readonly ItemCreation Creation;
    internal readonly MaterialLot Lot;
    internal readonly ElementRoot? Root;
    internal readonly XianBase? Foundation;
    internal readonly Jindan? Core;

    /// <summary>读数只在本次选材或结算中使用。</summary>
    internal MaterialFacts(Entity item)
    {
        Shape = item.GetComponent<ItemShape>();
        item.TryGetComponent(out Level);
        item.TryGetComponent(out Creation);
        if (item.TryGetComponent(out ElementRoot root)) Root = root;
        if (item.TryGetComponent(out XianBase foundation)) Foundation = foundation;
        if (item.TryGetComponent(out Jindan core)) Core = core;
        if (!item.TryGetComponent(out Lot)) Lot = Natural(Shape.Type, null);
    }

    /// <summary>确定已长成的实物部位，隐性血脉与未表达候选均不提供产物。</summary>
    internal static int Rank(ActorExtend actor, string organ)
    {
        if (actor.E.TryGetComponent(out CreaturePhenotype body) && body.IsValid)
            foreach (var part in body.Organs)
                if (part.OrganId == organ) return part.Rank;
        return 0;
    }

    /// <summary>来源确认取得实物后生成批号，采集和掉落共用。</summary>
    internal static MaterialLot Harvest(ItemShapeAsset shape, string source, string part = null)
    {
        var lot = Natural(shape, part);
        lot.Batch = Guid.NewGuid().ToString("N");
        lot.Origin = source;
        return lot;
    }

    /// <summary>同类材料共享天然结构，带特殊器官的实物另加结构。</summary>
    private static MaterialLot Natural(ItemShapeAsset shape, string part)
    {
        var lot = new MaterialLot { Units = 100, Part = part, Form = "Whole", Conduction = .2f };
        if (shape == ItemShapes.Horn || shape == ItemShapes.Bone || shape == ItemShapes.Shell)
            lot.Structure = MaterialStructure.Grain;
        if (shape == ItemShapes.Lotus || shape == ItemShapes.Herb || shape == ItemShapes.Flower)
        {
            lot.Structure = MaterialStructure.Living;
            lot.Activity = .8f;
            if (shape == ItemShapes.Lotus) lot.Structure |= MaterialStructure.Fibre;
        }
        if (shape == ItemShapes.Feather || shape == ItemShapes.Silk || shape == ItemShapes.Fur || shape == ItemShapes.Vine)
            lot.Structure = MaterialStructure.Fibre;
        if (shape == ItemShapes.Crystal || shape == ItemShapes.Stone)
        {
            lot.Structure = MaterialStructure.Mineral;
            lot.Conduction = shape == ItemShapes.Crystal ? .85f : .35f;
        }
        if (OrganMaterial.For(part) is { Priority: > 0 } organ)
        {
            lot.Structure |= organ.Structure;
            lot.Conduction = organ.Conduction;
            lot.Activity = organ.Activity;
            lot.Impurity = .18f;
        }
        if (shape == ItemShapes.Crystal) lot.Structure |= MaterialStructure.CrystalLattice;
        if (shape == ItemShapes.Lotus || part is "yao.crown.tails" or "yao.fur.moonlight")
            lot.Structure |= MaterialStructure.MoonSilk;
        return lot;
    }

    /// <summary>定型后即使原料销毁，也能核对药性和部件用量。</summary>
    internal static CraftIngredients Record(params Entity[] items)
    {
        var lots = new MaterialLot[items.Length];
        for (int i = 0; i < items.Length; i++) lots[i] = new MaterialFacts(items[i]).Lot;
        return new CraftIngredients { Inputs = lots };
    }
}
