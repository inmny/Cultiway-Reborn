using ai.behaviours;
using Cultiway.Abstract;
using Cultiway.Content.AIGC;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Artifacts.ActiveAbilities;
using Cultiway.Content.Components;
using Cultiway.Content.Events;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using NeoModLoader.api.attributes;
using NeoModLoader.General;
using UnityEngine;

namespace Cultiway.Content.Behaviours;

public class BehCraftTalisman : BehaviourActionActor
{
    internal static bool CanCraft(ActorExtend actor)
    {
        if (actor == null || actor.Base.isRekt() || !actor.HasCultisys<Xian>()) return false;

        ref var xian = ref actor.GetCultisys<Xian>();
        float available = Autonomy.GrowthPreparation.Discretionary(actor, xian);
        foreach (var skill in actor.GetLearnedSkillsInOrder())
            if (CanEngrave(actor, skill, available)) return true;
        return false;
    }

    [Hotfixable]
    public override BehResult execute(Actor pObject)
    {
        var ae = pObject.GetExtend();
        if (!ae.HasCultisys<Xian>()) return BehResult.Stop;
        ref var xian = ref ae.GetCultisys<Xian>();
        string prepared = pObject.ai.task == ActorTasks.CraftTalisman
            ? Autonomy.WorkshopTime.PreparedSpell(pObject, "seal") : "";
        float available = Autonomy.GrowthPreparation.Discretionary(ae, xian);
        using var candidates = new ListPool<Entity>();
        foreach (var skill in ae.GetLearnedSkillsInOrder())
        {
            if (!string.IsNullOrEmpty(prepared) && skill.GetComponent<SkillContainer>().SkillEntityAssetID != prepared) continue;
            if (CanEngrave(ae, skill, available)) candidates.Add(skill);
        }
        if (!candidates.Any()) return BehResult.Stop;

        return Engrave(pObject, candidates.GetRandom());
    }

    /// <summary>指定刻术与自主选术共用同一次实付、封存和成品交付。</summary>
    internal static BehResult Engrave(Actor pObject, Entity chosen) => Engrave(pObject, chosen, false, out _);

    /// <summary>自用只封一份，照常预付法术和消耗纸墨。</summary>
    internal static BehResult Engrave(Actor pObject, Entity chosen, bool personal, out Entity product)
    {
        product = default;
        var ae = pObject.GetExtend();
        ref var xian = ref ae.GetCultisys<Xian>();
        if (!ae.OwnsLearnedSkill(chosen) || !CanEngrave(ae, chosen, xian.wakan)) return BehResult.Stop;
        var recipe = ConsumableSpellSnapshot.Recipe(chosen, mana: false);
        float wakan_to_take = recipe?.Cost ?? BasePrice(ae);
        Entity engravedSkill = ConsumableSpellSnapshot.Capture(chosen);
        WakanResourceService.Spend(ae, ref xian, wakan_to_take);
        var power_level = ae.GetPowerLevel();
        var skillContainer = engravedSkill.GetComponent<SkillContainer>();
        var colorPalette = skillContainer.ColorPalette;

        string skill_name = engravedSkill.HasName ? engravedSkill.Name.value : skillContainer.Asset.id;
        var item = SpecialItemUtils.StartBuild(ItemShapes.Talisman, WorldboxGame.I.GetWorldTime(), pObject.getName(), Mathf.Pow(power_level, 2) * 10)
            .AddComponent(new Talisman()
            {
                PowerLevel = power_level - 1,
                Strength = recipe == null ? wakan_to_take : SkillContext.DefaultStrength,
                SkillContainer = engravedSkill
            })
            .AddComponent(new ItemIconData()
            {
                ColorHex1 = colorPalette.GetHex(0),
                ColorHex2 = colorPalette.GetHex(1),
                ColorHex3 = colorPalette.GetHex(2)
            })
            .AddComponent(new EntityName(TalismanNameGenerator.Instance.GenerateName([skill_name])))
            .Build();
        item.AddRelation(new SkillMasterRelation()
        {
            SkillContainer = engravedSkill
        });
        ArtifactProductionResultEvent result = ArtifactProductionService.DispatchResult(
            ae,
            ArtifactProductionProcesses.TalismanCrafting,
            engravedSkill,
            item);
        bool graded = item.TryGetComponent(out ItemLevel level);
        var grade = ArtifactProductionService.Grade(result, level + result.QualityBonus);
        if (graded) item.GetComponent<ItemLevel>() = grade;
        else if ((int)grade != 0) item.AddComponent(grade);
        Crafting.MaterialWorkshop.Inscribe(ae, item);
        product = item;
        int outputCount = personal || item.HasComponent<CraftIngredients>() ? 1 : Mathf.Min(
            ArtifactProductionService.BatchOutput(result),
            1 + Mathf.FloorToInt(xian.wakan / wakan_to_take));
        if (outputCount > 1) WakanResourceService.Spend(ae, ref xian, (outputCount - 1) * wakan_to_take);
        IHasInventory receiver = !personal && pObject.city != null && Randy.randomChance(0.6f)
            ? pObject.city.GetExtend()
            : ae;
        ArtifactProductionService.AddOutputs(receiver, item, outputCount, clone =>
        {
            Testing.SimulationLab.Active?.Finished(clone, pObject, "talisman");
            ref var copy = ref clone.GetComponent<Talisman>();
            Entity engravedSkill = copy.SkillContainer = ConsumableSpellSnapshot.Capture(copy.SkillContainer);
            clone.AddRelation(new SkillMasterRelation { SkillContainer = engravedSkill });
        });
        result.Feedback.Publish(ArtifactVisualChannels.CraftResult);
        Crafting.Workload.Complete(pObject, "seal");
        ProductionLifecycle.PublishCompleted(new ProductionCompletedEvent(ae, ArtifactProductionProcesses.TalismanCrafting,
            engravedSkill, item, item.TryGetComponent(out ItemLevel final) ? final : default, outputCount));
        return BehResult.Continue;
    }

    /// <summary>先核对已学术能封存，再检查能否把整次释放预付进符。</summary>
    internal static bool CanEngrave(ActorExtend actor, Entity skill, float available)
    {
        if (!ConsumableSpellSnapshot.Supports(skill, mana: false) ||
            skill.GetComponent<SkillContainer>().Asset.SealedOnly ||
            !SkillCastResourceResolver.UsesResource(skill, SkillCastResources.Wakan)) return false;
        float cost = ConsumableSpellSnapshot.Recipe(skill, mana: false)?.Cost ?? BasePrice(actor);
        return cost > 0f && available >= cost;
    }

    private static float BasePrice(ActorExtend actor) => actor.Base.stats[BaseStatses.MaxWakan.id] * .01f;
}
