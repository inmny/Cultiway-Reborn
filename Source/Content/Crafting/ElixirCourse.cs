using System;
using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Skills.Spells;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Performance;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>按实际药性分组，同一味药换方仍有耐受。</summary>
internal enum MedicineKind { Restore, Blood, Mind, Marrow, Storm }

/// <summary>从实际投炉的各份药材取样。只有加工过的药材参与缓释，药方身份由原丹方管理。</summary>
internal readonly struct ElixirProfile
{
    internal readonly float Impurity;
    internal readonly MedicineKind Kind;
    internal readonly float Strength;
    internal readonly bool Purifying, Sustained;

    /// <summary>成丹剖面和实际服用共用相同的药性来源与权重。</summary>
    internal static MedicineKind Property(MaterialLot input, out float weight)
    {
        var form = new NaturalForm(input.NaturalCode);
        var kind = input.Supports(MaterialStructure.Charged) ? MedicineKind.Storm :
            form.Valid ? form.Medicine(input.NaturalSide) : input.Part switch
        {
            "ore.magnet" => MedicineKind.Storm,
            "vine.sap" or "red.fruit" or "yao.heart.warbeast" => MedicineKind.Blood,
            "soul.resin" or "moon.pollen" or "tea.bud" => MedicineKind.Mind,
            "fungus.cap" => MedicineKind.Marrow,
            _ => MedicineKind.Restore
        };
        weight = input.Units * (kind == MedicineKind.Storm ? input.Conduction : input.Activity);
        return kind;
    }

    internal ElixirProfile(Entity item)
    {
        if (!item.TryGetComponent(out CraftIngredients batch) || batch.Inputs == null) return;
        int units = 0;
        float impurity = 0, activity = 0, strongest = 0;
        MaterialStructure properties = 0;
        foreach (var input in batch.Inputs)
        {
            units += input.Units;
            properties |= input.Structure;
            activity += input.Units * input.Activity;
            var kind = Property(input, out float weight);
            if (kind != MedicineKind.Restore && weight > strongest)
            {
                Kind = kind;
                strongest = weight;
            }
            impurity += input.Impurity * input.Units;
            if (input.Form is "Extract" or "Refined" or "Powder" or "Petals") Sustained = true;
            if (input.Form == "Refined" && input.Activity >= .5f && input.Units >= 20) Purifying = true;
        }
        bool clash = (properties & (MaterialStructure.Heat | MaterialStructure.Cold)) == (MaterialStructure.Heat | MaterialStructure.Cold);
        Impurity = units > 0 ? Mathf.Clamp01(impurity / units + (clash ? .25f : 0)) : 0;
        Strength = units > 0 ? Mathf.Clamp01((activity + strongest) / units) : 0;
        if (Kind != MedicineKind.Restore) Sustained = true;
    }
}

/// <summary>服用后只有人物持有余量。剂量到期即结算，溢出不返还，离身丹丸不会再次给药。</summary>
internal struct ElixirCourse : IComponent
{
    /// <summary>首剂实收的史册序号，随疗程保存。</summary>
    public long Dose;
    public string Formula;
    public MedicineKind Kind;
    public float Potency;

    /// <summary>药渣与分药进程独立，停药期间按世界时间自然代谢。</summary>
    private static float Residue(Actor actor, string key)
    {
        actor.data.get(key, out float amount, 0f);
        actor.data.get(key + ".at", out float at, 0f);
        return Mathf.Max(0, amount - Mathf.Max(0, (float)SimulationTime.Now - at) / 60f);
    }

    private static void Store(Actor actor, string key, float amount)
    {
        actor.data.set(key, Mathf.Clamp01(amount));
        actor.data.set(key + ".at", (float)SimulationTime.Now);
    }

    private const string Waste = "cultiway.medicine.waste";

    /// <summary>即使灵力已满，仍可服用确实能处理当前伤病的配伍。</summary>
    internal static bool CanTake(ActorExtend owner, Entity item, float value)
    {
        if (!(value > 0) || float.IsInfinity(value) || owner.E.HasComponent<ElixirCourse>()) return false;
        if (owner.HasCultisys<Xian>() && owner.GetCultisys<Xian>().wakan < owner.GetWakanRestoreLimit()) return true;
        var actor = owner.Base;
        return new ElixirProfile(item).Kind switch
        {
            MedicineKind.Blood => actor.getHealth() < actor.getMaxHealth(),
            MedicineKind.Mind => CombatStatusEffects.HasStatus(actor, StatusEffects.Daze) || CombatStatusEffects.HasStatus(actor, StatusEffects.SoulTrauma),
            MedicineKind.Marrow => Residue(actor, Waste) > 0 || CombatStatusEffects.HasStatus(actor, StatusEffects.Poison),
            MedicineKind.Storm => ThunderMightCast.CanStart(actor),
            _ => false
        };
    }
    public float Remaining, Applied, Impurity;
    public int Portions;
    public double NextAt;
    public bool Purify;

    internal static bool Take(ActorExtend owner, Entity item, ref Elixir pill)
    {
        var profile = new ElixirProfile(item);
        if (!profile.Sustained) return Restore(owner, pill.value) > 0;
        if (owner.E.HasComponent<ElixirCourse>() || pill.value <= 0) return false;
        string tolerance = "cultiway.medicine." + profile.Kind;
        float previous = Residue(owner.Base, tolerance);
        float strength = 1 - .55f * previous;
        var course = new ElixirCourse
        {
            Formula = pill.elixir_id, Remaining = pill.value * strength, Portions = 3,
            Kind = profile.Kind, Potency = profile.Strength * strength,
            NextAt = SimulationTime.Now, Purify = profile.Purifying, Impurity = profile.Impurity
        };
        course.Settle(owner);
        if (course.Applied <= 0) return false;
        Store(owner.Base, tolerance, previous + .25f);
        Store(owner.Base, Waste, Residue(owner.Base, Waste) + course.Impurity);
        owner.E.AddComponent(course);
        return true;
    }

    private static float Restore(ActorExtend owner, float amount)
    {
        if (!owner.HasCultisys<Xian>()) return 0;
        float room = owner.GetWakanRestoreLimit() - owner.GetCultisys<Xian>().wakan;
        float restored = CombatResourceEffects.RestoreWakan(owner.Base, Mathf.Min(room, amount));
        SpellInsights.Witness(owner.Base, RecipientSpellV4.SpiritPearl, restored);
        return restored;
    }

    internal void Settle(ActorExtend owner)
    {
        float amount = Remaining / Portions;
        Applied += Restore(owner, amount);
        var actor = owner.Base;
        if (Kind == MedicineKind.Blood)
        {
            float healed = CombatResourceEffects.RestoreHealthResult(actor, Mathf.Min(amount, actor.getMaxHealth() * .08f) * Potency);
            Applied += healed;
            if (healed > 0) SpellInsights.FromResult(actor, SpellEventKind.Healed, BasicSpellRole.Support);
        }
        if (Portions == 3)
        {
            switch (Kind)
            {
                case MedicineKind.Mind:
                    int cleared = CombatStatusEffects.RemoveStatus(actor, StatusEffects.Daze, null, 1) +
                        CombatStatusEffects.RemoveStatus(actor, StatusEffects.SoulTrauma, null, 1);
                    Applied += cleared;
                    if (cleared > 0) SpellInsights.FromResult(actor, SpellEventKind.StatusCleared, BasicSpellRole.Support);
                    break;
                case MedicineKind.Marrow:
                    float waste = Residue(actor, Waste);
                    float removed = Mathf.Min(waste, Potency * .5f);
                    if (removed > 0) Store(actor, Waste, waste - removed);
                    int poison = CombatStatusEffects.RemoveStatus(actor, StatusEffects.Poison, null, 1);
                    Applied += removed + poison;
                    SpellInsights.Witness(actor, RecipientSpellV4.CleansePoison, poison);
                    break;
                case MedicineKind.Storm:
                    var stats = new BaseStats();
                    for (int i = 0; i < Cultiway.Const.ElementIndex.Count; i++)
                        stats[WorldboxGame.BaseStats.MasterStats[i]] = ElementComposition.Static.Lightning[i] * 60 * Potency;
                    if (CombatStatusEffects.ApplyStrongestStats(actor, StatusEffects.BattleBlessing, 8, Potency, actor, stats).Changed)
                    {
                        Applied++;
                        SpellInsights.Witness(actor, ThunderMightV4.Recipe, 1);
                    }
                    break;
            }
        }
        Remaining = Mathf.Max(0, Remaining - amount);
        Portions--;
        NextAt += 1;
        if (Portions == 1 && Purify)
            SpellInsights.Witness(actor, RecipientSpellV4.CleansePoison, CombatStatusEffects.RemoveStatus(actor, StatusEffects.Poison, null, 1));
        if (Portions == 0)
        {
            float accumulated = Residue(actor, Waste);
            if (Impurity >= .25f || accumulated >= .5f)
                VenomPouchCast.PutPoison(actor, actor, owner.GetPowerLevel(), Mathf.Max(Impurity, accumulated));
        }
    }
}

internal sealed class ElixirCourseSystem : QuerySystem<ActorBinder, ElixirCourse>
{
    private readonly List<Entity> due = new();

    protected override void OnUpdate()
    {
        double now = SimulationTime.Now;
        due.Clear();
        Query.ForEachEntity((ref ActorBinder _, ref ElixirCourse course, Entity entity) =>
        {
            if (course.NextAt <= now) due.Add(entity);
        });
        foreach (var entity in due)
        {
            if (entity.IsNull || !entity.TryGetComponent(out ElixirCourse course)) continue;
            var actor = entity.GetComponent<ActorBinder>().Actor;
            if (actor != null && !actor.isRekt() && actor.isAlive())
            {
                while (course.Portions > 0 && course.NextAt <= now) course.Settle(actor.GetExtend());
                if (course.Portions > 0) { entity.Set(course); continue; }
                if (course.Applied > 0 && course.Dose > 0 && Core.Chronicles.WorldChronicle.CanWrite(actor))
                {
                    var book = Core.Chronicles.WorldChronicle.Book;
                    var first = book.Find(course.Dose);
                    if (first?.Kind == "Consume" && first.Lead.Key == Core.Chronicles.WorldChronicle.Person(actor.id))
                    {
                        var parties = Core.Chronicles.WorldChronicle.Context(actor);
                        parties.Add(first.Role("item"));
                        book.Append(new Core.Chronicles.Fact(Core.Chronicles.WorldChronicle.Stamp(actor), "Course",
                            parties.ToArray(), cause: course.Dose));
                    }
                }
            }
            if (!entity.IsNull) entity.RemoveComponent<ElixirCourse>();
        }
        due.Clear();
    }
}
