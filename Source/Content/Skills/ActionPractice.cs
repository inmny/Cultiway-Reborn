using System;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;

namespace Cultiway.Content.Skills;

public static partial class ActionLessons
{
    /// <summary>用共享执行需要的接触与用途定义课程，角色仅保存已学技能实体。</summary>
    private static void RegisterDailyLessons()
    {
        foreach (string resource in new[] { "wakan", "yao_power" })
        {
            Add(resource, "travel", "踏隙双门", Travel);
            if (resource == "wakan") Add(resource, "focus", "凝神吐纳诀", Focus);
            foreach (EquipmentType slot in Enum.GetValues(typeof(EquipmentType)))
                Add(resource, "repair." + slot, "固器修复诀 · " + LocalizedTextManager.getText("Cultiway.Construction.EquipmentSlot." + slot), d => Repair(d, slot));
            Add(resource, "nature.grow", "催生地息诀", d => Work(d, "nature.grow"));
            Add(resource, "crop.mature", "催熟诀", d => Work(d, "crop.mature"));
            Add(resource, "land.cleanse", "净土诀", d => Work(d, "land.cleanse"));
        }

        void Add(string resource, string key, string name, Action<AbilityDefinition> configure)
        {
            var draft = new AbilityDefinition
            {
                Id = "Cultiway.Practice." + resource + "." + key, Name = name,
                Resource = resource, Power = 1f, Lifetime = .28f, TargetRange = 8f,
                Use = new ConstructionUse { Channels = ActiveAbilityChannel.World, Target = ActiveAbilityTargetMode.Self },
                Binding = new ConstructionBinding { Anchor = AbilityAnchor.Source, Height = .22f },
                Root = Surface("contact", "fireball", "wood"),
                Impact = new ConstructionImpact { Targets = SkillUseTargetRelation.Self, DamageScale = 0f }
            };
            configure(draft);
            Register(ConstructionPricing.Price(draft));
        }

        ConstructionNode Surface(string id, string form, string matter) => new()
        {
            Id = id, Form = form, Matter = matter, Scale = 0.82f,
            OnContact = ConstructionContactResponse.Continue
        };

        void Travel(AbilityDefinition draft)
        {
            draft.Use.Target = ActiveAbilityTargetMode.Point;
            draft.Binding.FaceTarget = true;
            var entry = Surface("entry", "fireball", draft.Root.Matter);
            var exit = Surface("exit", "fireball", draft.Root.Matter);
            exit.Offset = new[] { 0f, 0f, 4.85f };
            exit.ContactRole = ConstructionContactRole.Decoration;
            draft.Root = new ConstructionNode { Id = "gates", Form = "pivot", ContactRole = ConstructionContactRole.Decoration,
                Children = new[] { entry, exit } };
            draft.Steps = new[]
            {
                new ConstructionStep { Id = "travel", Operation = new ConstructionOperation
                    { Kind = ConstructionOperationKind.MapActor, MappingRadius = 1f }, Inputs = new()
                    { ["part"] = new() { Node = "root/entry" }, ["exit"] = new() { Node = "root/exit" } } }
            };
        }

        void Focus(AbilityDefinition draft)
        {
            draft.Impact.Statuses = new[]
            {
                new ConstructionStatus { Id = StatusEffects.CultivationFocus.id, Duration = 5.25f, Potency = 1f,
                    Stats = new() { [BaseStatses.MeditationFocus.id] = 0.8f } }
            };
        }

        void Repair(AbilityDefinition draft, EquipmentType slot)
        {
            draft.Root.Matter = "iron";
            draft.Inventory = new[] { new ConstructionInventoryInput { Id = "repair", Shape = ConstructionInventoryInput.AnyMaterial, Count = 1 } };
            draft.Impact.EquipmentRepair = new ConstructionEquipmentRepair
            {
                Slot = slot, MaterialInput = "repair", Durability = 7
            };
        }

        void Work(AbilityDefinition draft, string action)
        {
            draft.Power = 0f;
            draft.TargetRange = 14.0f;
            draft.Use.Target = ActiveAbilityTargetMode.Point;
            draft.Binding = new ConstructionBinding { Anchor = AbilityAnchor.Target };
            draft.Root = Surface("ground", "fireball", action == "land.cleanse" ? "water" : "wood");
            draft.Root.Scale = 1.4f;
            draft.Impact.WorldEffects = new[]
            {
                new ConstructionWorldEffect { Action = action, MaximumTiles = 14 }
            };
        }
    }

    /// <summary>仅在真实修炼机会抽取可持握、可支付或确实有材料的课程。练招不参与这里的抽取。</summary>
    internal static string ChooseLesson(ActorExtend owner, int seed, string channel)
    {
        var random = new Random(seed ^ 0x3273abd5);
        double choice = random.NextDouble();
        if (choice >= .45) return null;
        bool practice = choice >= .30;
        string selected = null;
        int count = 0;
        foreach (var pair in compiled)
        {
            var plan = pair.Value;
            if ((plan.Body != null) != practice || Knows(owner, pair.Key)) continue;
            if (practice)
            {
                if (!BodyActionBinding.CanBind(owner, plan.Body) || !ConstructionResources.CanPay(owner, plan)) continue;
            }
            else
            {
                if (plan.Resources[0] != channel) continue;
                if (plan.Inventory.Length != 0)
                {
                    var repair = ActionSimulation.OwnEquipmentRepairRule(plan);
                    if (repair == null || owner.Base.equipment?.getSlot(repair.Slot)?.getItem() == null ||
                        !ConstructedInventoryInputs.CanAcquire(owner, plan)) continue;
                }
            }
            if (random.Next(++count) == 0) selected = pair.Key;
        }
        return selected;
    }
}
