using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.CreatureCompositions.Components;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Performance;
using Cultiway.Content.YaoBeasts;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Cultiway.Core.Libraries;
using UnityEngine;

namespace Cultiway.Content.Semantics;

/// <summary>按实际表达的部位逐件取材。形状、导灵和加工资格都来自这条记录。</summary>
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
        "yao.scale.basic" or "yao.scale.fine" or "yao.shell.black" or "yao.scale.jiaolong" => new(id, ItemShapes.Shell, MaterialStructure.Grain, .6f, .22f, 5),
        "yao.horn.evilspotter" => new(id, ItemShapes.Horn, MaterialStructure.Grain, .7f, .35f, 7),
        "yao.gland.foxfire" or "yao.vent.truefire" => new(id, ItemShapes.Blood, MaterialStructure.Living | MaterialStructure.Heat, .8f, .8f, 6),
        "yao.heart.warbeast" => new(id, ItemShapes.Blood, MaterialStructure.Living, .5f, .85f, 6),
        "yao.claw.windrift" => new(id, ItemShapes.Claw, MaterialStructure.Grain, .55f, .25f, 4),
        "yao.wing.fierce" or "yao.wing.fupeng" => new(id, ItemShapes.Wing, MaterialStructure.Fibre | MaterialStructure.Plume, .7f, .55f, 4),
        "yao.venom.gland" => new(id, ItemShapes.Liquid, MaterialStructure.Living, .4f, .85f, 4),
        "yao.fang.basic" or "yao.venom.fang" => new(id, ItemShapes.Tooth, MaterialStructure.Grain, .3f, .45f, 3),
        "yao.lung.darkwater" or "yao.lung.aquatic" or "yao.lung.cloud" => new(id, ItemShapes.Ball, MaterialStructure.Living, .55f, .65f, 3),
        "yao.tail.snake" => new(id, ItemShapes.Vine, MaterialStructure.Fibre, .45f, .6f, 3),
        _ => default
    };

    /// <summary>同一死亡只发放已经长出的器官，直接吞掉的部位没有第二份。</summary>
    internal static IEnumerable<(OrganMaterial Organ, int Rank)> Parts(ActorExtend actor, string consumed)
    {
        if (!actor.E.TryGetComponent(out CreaturePhenotype body) || !body.IsValid) yield break;
        foreach (var part in body.Organs)
        {
            if (part.Rank <= 0 || part.OrganId == consumed) continue;
            var organ = For(part.OrganId);
            if (organ.Priority > 0) yield return (organ, part.Rank);
        }
    }

    /// <summary>同一器官在形态切换后沿用破损记录。再次需要实物前检查是否已经再生。</summary>
    private static bool Missing(ActorExtend owner, string organId)
    {
        string key = "cultiway.injury." + organId;
        owner.Base.data.get(key, out float until, 0f);
        if (until <= 0) return false;
        if (SimulationTime.Now < until || !owner.Base.hasHealth() || !YaoResourceService.TrySpend(owner, 5)) return true;
        owner.Base.data.set(key, 0f);
        return false;
    }

    /// <summary>只缩减可取得的实物和连续纹理，器官原有等级由身体方案管理。</summary>
    internal MaterialLot Remaining(ActorExtend owner, string origin, int rank)
    {
        var lot = Harvest(origin, rank);
        if (!Missing(owner, Id)) return lot;
        lot.Units = 55;
        lot.Structure &= ~(MaterialStructure.ThunderVein | MaterialStructure.Plume);
        return lot;
    }

    /// <summary>存活时单次实伤达到三成生命上限才会折损一处外露器官。残部保留五十五份。</summary>
    internal static void OnInjury(Actor animal, BaseSimObject attacker, int lost, Vector3? contact)
    {
        if (animal == null || animal.isRekt() || !animal.isAlive() || !animal.hasHealth() ||
            lost < animal.getMaxHealth() * .3f || attacker == null || attacker.isRekt() || !attacker.isActor() ||
            !attacker.isAlive() || !animal.TryGetExtend(out var source) || !source.E.TryGetComponent(out YaoBody body) ||
            !body.TryGetActiveForm(out var form) || YaoNirvanaService.CapturePhase(source).HasValue) return;
        foreach (var organ in form.Organs)
        {
            var material = For(organ.OrganId);
            if (organ.Rank < 2 || material.Priority == 0 || material.Shape != ItemShapes.Horn &&
                material.Shape != ItemShapes.Shell && material.Shape != ItemShapes.Feather) continue;
            if (Missing(source, organ.OrganId)) continue;
            string injury = "cultiway.injury." + organ.OrganId;
            animal.data.set(injury, (float)SimulationTime.Now + 3 * Cultiway.Const.TimeScales.SecPerYear);
            var lot = material.Harvest($"{MapBox.current_world_seed_id}/{animal.id}/{organ.SlotId}", organ.Rank);
            lot.Units = 45;
            lot.Structure &= MaterialStructure.Grain | MaterialStructure.Fibre;
            lot.Form = "Scrap";
            var broken = SpecialItemUtils.StartBuild(material.Shape, SimulationTime.Now, animal.getName(), 100, animal.asset.id)
                .AddComponent(lot).AddComponent(ItemLevel.FromValue(organ.Rank))
                .AddComponent(new EntityName(("Cultiway.CreatureOrgan." + organ.OrganId).Localize() + " · " +
                    "Cultiway.Inspect.Material.Scrap".Localize())).AddTag<TagIngredient>().Build();
            IngredientColorService.Apply(broken);
            try { attacker.a.GetExtend().AddSpecialItem(broken); }
            catch
            {
                animal.data.set(injury, 0f);
                if (!broken.IsNull) broken.DeleteEntity();
                throw;
            }
            return;
        }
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
