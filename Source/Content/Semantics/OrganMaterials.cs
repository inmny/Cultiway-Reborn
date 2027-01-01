using System.Collections.Generic;
using Cultiway.Content.Crafting;
using Cultiway.Content.CreatureCompositions.Visuals;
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
    internal static IEnumerable<(OrganMaterial Organ, int Rank, string Slot)> Parts(ActorExtend actor, string consumed)
    {
        if (!actor.E.TryGetComponent(out CreaturePhenotype body) || !body.IsValid) yield break;
        foreach (var part in body.Organs)
        {
            if (part.Rank <= 0 || part.OrganId == consumed) continue;
            var organ = For(part.OrganId);
            if (organ.Priority > 0) yield return (organ, part.Rank, part.SlotId);
        }
    }

    /// <summary>由世界和个体确定角形。构造码第二版高位保留器官种类，低位保留左右受损与实物角形。</summary>
    internal static int Seed(Actor actor) => NaturalForm.Seed(actor.id, 851) & 65535;

    internal static int Code(Actor actor, int rank, int damage) =>
        (2 << 26) | (Mathf.Clamp(rank, 0, 7) << 23) | ((damage & 127) << 16) | Seed(actor);

    /// <summary>真形页和空间视角使用同一组可见器官。</summary>
    internal static int BodyCode(ActorExtend owner, CreaturePhenotype body)
    {
        int mask = 0, rank = 0;
        foreach (var organ in body.Organs)
        {
            mask |= Damage(owner.Base, organ.SlotId, organ.OrganId);
            var shape = For(organ.OrganId).Shape;
            if (shape == ItemShapes.Wing) mask |= 32;
            if (shape == ItemShapes.Horn) rank = organ.Rank;
        }
        return Code(owner.Base, rank, mask);
    }

    private static readonly Dictionary<(string Slot, string Organ), string> keys = new();
    private static readonly Dictionary<string, string> legacyKeys = new();

    private static string Wound(string slot, string organ)
    {
        if (keys.TryGetValue((slot, organ), out var key)) return key;
        legacyKeys[organ] = "cultiway.injury." + organ;
        return keys[(slot, organ)] = "cultiway.injury." + slot + "/" + organ;
    }

    /// <summary>原来按种类保存的伤在第一次自然恢复前仍按一次折损处理。</summary>
    internal static int Damage(Actor actor, string slot, string organ)
    {
        actor.data.get(Wound(slot, organ), out int mask, 0);
        if (mask != 0) return mask;
        actor.data.get(legacyKeys[organ], out float until, 0f);
        if (until <= 0) return 0;
        var shape = For(organ).Shape;
        return shape == ItemShapes.Horn ? 1 : shape == ItemShapes.Wing ? 8 : 4;
    }

    /// <summary>世界逻辑负责扣除再生消耗。观察、战斗采样和死亡取材只读伤口。</summary>
    internal static void Regrow(ActorExtend owner)
    {
        var actor = owner.Base;
        if (!actor.isAlive() || !owner.E.TryGetComponent(out CreaturePhenotype body) || !body.IsValid) return;
        foreach (var organ in body.Organs)
        {
            string key = Wound(organ.SlotId, organ.OrganId);
            actor.data.get(key, out float until, 0f);
            string legacy = legacyKeys[organ.OrganId];
            if (until <= 0) actor.data.get(legacy, out until, 0f);
            if (until <= 0 || SimulationTime.Now < until || !YaoResourceService.TrySpend(owner, 5)) continue;
            actor.data.set(legacy, 0f);
            actor.data.set(key, 0f);
            actor.data.set(key, 0);
            owner.MarkCultiwayStatsDirty();
            actor.setStatsDirty();
        }
    }

    internal MaterialLot Remaining(ActorExtend owner, string origin, int rank, string slot)
    {
        var lot = Harvest(origin, rank);
        int damage = Damage(owner.Base, slot, Id);
        if (Shape == ItemShapes.Horn) lot.NaturalCode = Code(owner.Base, rank, damage);
        if (damage == 0) return lot;
        lot.Units = 55;
        lot.Structure &= ~(MaterialStructure.ThunderVein | MaterialStructure.Plume);
        return lot;
    }

    /// <summary>主动舍去器官与实战折损共用伤口和再生账。舍去不额外掉落一份材料。</summary>
    internal static bool Shed(ActorExtend owner,in YaoOrganRecord organ,int mask)
    {
        var animal=owner.Base;
        if(mask==0 || Damage(animal,organ.SlotId,organ.OrganId)!=0)return false;
        Mark(animal,Wound(organ.SlotId,organ.OrganId),mask);
        owner.MarkCultiwayStatsDirty();
        animal.setStatsDirty();
        return true;
    }

    private static void Mark(Actor animal,string injury,int damage)
    {
        animal.data.set(injury,(float)SimulationTime.Now+3*Cultiway.Const.TimeScales.SecPerYear);
        animal.data.set(injury,damage);
    }

    /// <summary>存活时单次实伤达到三成生命上限才会折损一处外露器官。残部保留五十五份。</summary>
    internal static void OnInjury(Actor animal, BaseSimObject attacker, int lost, Vector3? contact)
    {
        if (animal == null || animal.isRekt() || !animal.isAlive() || !animal.hasHealth() ||
            lost < animal.getMaxHealth() * .3f || attacker == null || attacker.isRekt() || !attacker.isActor() ||
            !attacker.isAlive() || !animal.TryGetExtend(out var source) || !source.E.TryGetComponent(out YaoBody body) ||
            !body.TryGetActiveForm(out var form) || YaoNirvanaService.CapturePhase(source).HasValue) return;
        if (!contact.HasValue || !CreatureAppearanceService.TryContact(animal, contact.Value, out var touched, out int side)) return;
        foreach (var organ in form.Organs)
        {
            if (touched.OrganId != organ.OrganId || touched.SlotId != organ.SlotId) continue;
            var material = For(organ.OrganId);
            if (organ.Rank < 2 || material.Priority == 0 || material.Shape != ItemShapes.Horn &&
                material.Shape != ItemShapes.Shell && material.Shape != ItemShapes.Feather && material.Shape != ItemShapes.Wing) continue;
            if (Damage(animal, organ.SlotId, organ.OrganId) != 0) continue;
            int damage = material.Shape == ItemShapes.Horn ? side : material.Shape == ItemShapes.Wing ? side << 3 : 4;
            string injury = Wound(organ.SlotId, organ.OrganId);

            var lot = material.Harvest($"{MapBox.current_world_seed_id}/{animal.id}/{organ.SlotId}", organ.Rank);
            if (material.Shape == ItemShapes.Horn) lot.NaturalCode = Code(animal, organ.Rank, damage | 64);
            lot.Units = 45;
            lot.Structure &= MaterialStructure.Grain | MaterialStructure.Fibre;
            lot.Form = "Scrap";
            var broken = SpecialItemUtils.StartBuild(material.Shape, SimulationTime.Now, animal.getName(), 100, animal.asset.id)
                .AddComponent(lot).AddComponent(ItemLevel.FromValue(organ.Rank))
                .AddComponent(new EntityName(("Cultiway.CreatureOrgan." + organ.OrganId).Localize() + " · " +
                    "Cultiway.Inspect.Material.Scrap".Localize())).AddTag<TagIngredient>().Build();
            IngredientColorService.Apply(broken);
            Mark(animal,injury,damage);
            try { attacker.a.GetExtend().AddSpecialItem(broken); }
            catch
            {
                animal.data.set(injury, 0f);
                animal.data.set(injury, 0);
                if (!broken.IsNull) broken.DeleteEntity();
                throw;
            }
            source.MarkCultiwayStatsDirty();
            animal.setStatsDirty();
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
