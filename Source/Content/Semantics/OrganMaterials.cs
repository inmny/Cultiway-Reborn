using Cultiway.Content.Components;
using Cultiway.Content.CreatureCompositions.Components;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using UnityEngine;

namespace Cultiway.Content.Semantics;

/// <summary>只取当前实际表达的一个部位。形状、导灵和加工资格都来自这条记录。</summary>
internal readonly struct OrganMaterial(string id, ItemShapeAsset shape, MaterialStructure structure,
    float conduction, float activity, int priority)
{
    internal readonly string Id = id;
    internal readonly ItemShapeAsset Shape = shape;
    internal readonly MaterialStructure Structure = structure;
    internal readonly float Conduction = conduction, Activity = activity;
    internal readonly int Priority = priority;

    internal static OrganMaterial For(string id) => id switch
    {
        "yao.horn.thunder" => new(id, ItemShapes.Horn, MaterialStructure.ThunderVein, 1, .25f, 10),
        "yao.heart.nirvana" => new(id, ItemShapes.Blood, MaterialStructure.Living, .9f, 1, 9),
        "yao.feather.fire" => new(id, ItemShapes.Feather, MaterialStructure.Fibre | MaterialStructure.Plume, .8f, .65f, 8),
        "yao.crown.tails" or "yao.fur.moonlight" => new(id, ItemShapes.Fur, MaterialStructure.Fibre, .65f, .72f, 7),
        "yao.eye.insight" or "yao.eye.dragon" or "yao.eye.illusion" => new(id, ItemShapes.Eye, MaterialStructure.Living, .6f, .9f, 6),
        "yao.shell.black" or "yao.scale.jiaolong" => new(id, ItemShapes.Shell, MaterialStructure.Grain, .6f, .22f, 5),
        _ => default
    };

    internal static OrganMaterial Select(ActorExtend actor, out int rank, string consumed = null)
    {
        rank = 0;
        OrganMaterial result = default;
        if (!actor.E.TryGetComponent(out CreaturePhenotype body) || !body.IsValid) return result;
        foreach (var organ in body.Organs)
        {
            var candidate = For(organ.OrganId);
            if (organ.OrganId == consumed || organ.Rank <= 0 || candidate.Priority <= result.Priority) continue;
            result = candidate;
            rank = organ.Rank;
        }
        return result;
    }

    internal MaterialLot Harvest(string origin, int rank)
    {
        var lot = MaterialFacts.Harvest(Shape, origin, Id);
        lot.Rank = rank;
        lot.Activity = Mathf.Min(1, lot.Activity * (.8f + .1f * rank));
        if (rank == 1)
        {
            lot.Structure &= ~(MaterialStructure.ThunderVein | MaterialStructure.Plume);
            lot.Units = 55;
        }
        return lot;
    }
}
