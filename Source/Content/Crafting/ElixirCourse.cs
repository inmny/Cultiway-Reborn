using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.Libraries;
using System;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Skills.Spells;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>按实际药性分组，同一味药换方仍有耐受。</summary>
internal enum MedicineKind { Restore, Blood, Mind, Marrow, Storm }

/// <summary>从实际投炉的各份药材取样。只有加工过的药材参与缓释，药方身份由原丹方管理。</summary>
internal readonly struct ElixirProfile
{
    /// <summary>本炉实际寒热、带电等物性。</summary>
    internal readonly MaterialStructure Structure;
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

    /// <summary>已离炉的器影只读取表面杂质和缓释结构。</summary>
    internal ElixirProfile(float impurity, bool sustained) : this()
    {
        Impurity = impurity;
        Sustained = sustained;
    }

    internal ElixirProfile(Entity item) : this(item.TryGetComponent(out CraftIngredients batch) ? batch.Inputs : null)
    {
        if(item.TryGetComponent(out Elixir medicine))Impurity*=1-Math.Clamp(medicine.Purity,0,.5f);
    }

    /// <summary>开炉前与实际成丹共用材料取样。</summary>
    internal ElixirProfile(MaterialLot[] inputs)
    {
        if (inputs == null) return;
        int units = 0;
        float impurity = 0, activity = 0, strongest = 0;
        MaterialStructure properties = 0;
        foreach (var input in inputs)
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
        Structure = properties;
        bool clash = (properties & (MaterialStructure.Heat | MaterialStructure.Cold)) == (MaterialStructure.Heat | MaterialStructure.Cold);
        Impurity = units > 0 ? Mathf.Clamp01(impurity / units + (clash ? .25f : 0)) : 0;
        Strength = units > 0 ? Mathf.Clamp01((activity + strongest) / units) : 0;
        if (Kind != MedicineKind.Restore) Sustained = true;
    }
}

/// <summary>只在体内持有的进度，同炉成品从不修改。一次有限释放使用一份份额。</summary>
internal struct DoseProgress
{
    /// <summary>已释放次数和实际结果。</summary>
    public int Done;
    /// <summary>已实际改变的总量。</summary>
    public float Applied;
}

/// <summary>受击与时间共用一份已服记录，无需为每丸登记回调。</summary>
internal sealed class DoseTrack
{
    /// <summary>首剂史册序号，仅用于叙事。</summary>
    public long Dose;
    /// <summary>只有正式诊疗绑定的那丸药可向原医案登记疗效。</summary>
    public long Physician;
    public int Visit;
    /// <summary>稳定丹方编号与耐药归属。</summary>
    public string Formula;
    /// <summary>实际主要药性。</summary>
    public MedicineKind Kind;
    /// <summary>已服下的实际药性和本次配伍变化。</summary>
    public MaterialStructure Structure;
    /// <summary>药性相助或相冲的结果。</summary>
    public float Interaction;
    /// <summary>记录上一轮运功，限制同一时刻重复催动。</summary>
    public double WorkedAt;
    /// <summary>仅改变定时层的等效吸收时间，潜伏期限始终按个人时钟。</summary>
    public double Acceleration;
    /// <summary>药力系数、杂质与实收。</summary>
    public float Potency, Impurity, Applied;
    /// <summary>开始时间与唯一的下次预约。</summary>
    public double Since, NextAt;
    /// <summary>未结算的最大分段数。</summary>
    public int Portions;
    /// <summary>每层的实际份额和触发条件。</summary>
    public DosePart[] Parts;
    /// <summary>与每层一一对应的个人进度。</summary>
    public DoseProgress[] Progress;

    internal const string Waste = "cultiway.medicine.waste";
    private const string Prefix = "cultiway.medicine.";

    /// <summary>个人时间，不能借用其他地图的推进量。</summary>
    internal static double Now(Actor actor) => ModClass.I.SubWorldManager.TimeOf(actor);

    /// <summary>人物在不同空间的时间差也适用于尚未代谢完的记录。</summary>
    internal static void Shift(ActorExtend owner, double delta)
    {
        var actor = owner.Base;
        foreach (MedicineKind kind in Enum.GetValues(typeof(MedicineKind))) ShiftKey(Prefix + kind + ".at");
        ShiftKey(Waste + ".at");
        ShiftKey(Autonomy.Medicine.LastDose);
        if (Clinic.Chart(owner) is {} visit)
        {
            visit.ReviewAt+=delta;
            visit.Expires+=delta;
        }
        if (!owner.E.TryGetComponent(out ElixirCourse course)) return;
        foreach (var track in course.Tracks)
        {
            track.Since += delta;
            track.NextAt += delta;
            track.WorkedAt += delta;
        }
        course.NextAt += delta;
        owner.E.Set(course);
        ElixirCourseSystem.Rebind(owner);

        void ShiftKey(string key)
        {
            actor.data.get(key, out float at, float.NaN);
            if (!float.IsNaN(at)) actor.data.set(key, (float)(at + delta));
        }
    }

    /// <summary>只在读取时折算自然代谢。</summary>
    internal static float Residue(Actor actor, string key)
    {
        actor.data.get(key, out float amount, 0f);
        actor.data.get(key + ".at", out float at, 0f);
        return Mathf.Max(0, amount - Mathf.Max(0, (float)Now(actor) - at) / 60f);
    }

    /// <summary>保存已折算代谢的现值和最后变动的当地时刻。</summary>
    internal static void Store(Actor actor, string key, float amount)
    {
        actor.data.set(key, Mathf.Clamp01(amount));
        actor.data.set(key + ".at", (float)Now(actor));
    }

    /// <summary>检查任一独立作用能否接收，实际预付且有期限的潜伏层也可单独服用。</summary>
    internal static bool CanTake(ActorExtend owner, Entity item, ref Elixir pill)
    {
        if (!(pill.value > 0 && pill.value <= float.MaxValue)) return false;
        if (owner.E.TryGetComponent(out ElixirCourse active) && !active.Allows(pill.elixir_id)) return false;
        var actor = owner.Base;
        var asset = pill.Type;
        var life = SpringHealCast.ReadLife(actor);
        var parts = pill.Parts ?? DosePlan.Original(asset, pill.value, new ElixirProfile(item));
        if (!DosePlan.ValidBindings(asset, parts)) return false;
        foreach (var part in parts)
        {
            if (part.After > 0 && part.Link == EffectLink.Changed) continue;
            if (part.Action == DoseAction.Spell)
            {
                if (SpellV4Catalog.TryGet(part.Spell, out var spell) && StoredSpell.Accepts(SpellPort.For(spell)) &&
                    part.Share * DosePlan.Capacity >= spell.Cost * part.Count) return true;
                continue;
            }
            if (part.Action >= DoseAction.Focus)
            {
                if (MedicinePrinciples.Accepts(owner, part.Action) &&
                    (part.Action != DoseAction.Longevity || part.Share * 1.5f >= 1)) return true;
                continue;
            }
            if (part.Moment == EffectMoment.Hurt && part.Action != DoseAction.Formula &&
                (part.Action != DoseAction.Spirit || owner.HasCultisys<Xian>())) return true;
            bool helpful = part.Action switch
            {
                DoseAction.Spirit => owner.HasCultisys<Xian>() && owner.GetCultisys<Xian>().wakan < owner.GetWakanRestoreLimit(),
                DoseAction.Health => life.Current < life.Maximum,
                DoseAction.ClearMind => CombatStatusEffects.HasStatus(actor, StatusEffects.Daze) || CombatStatusEffects.HasStatus(actor, StatusEffects.SoulTrauma),
                DoseAction.Detox => Residue(actor, Waste) > 0 || CombatStatusEffects.HasStatus(actor, StatusEffects.Poison),
                DoseAction.Purify => CombatStatusEffects.HasStatus(actor, StatusEffects.Poison),
                DoseAction.Empower => ThunderMightCast.CanStart(actor),
                DoseAction.Formula => asset.Bindings[part.Binding].Check(owner, item, ref pill),
                _ => false
            };
            if (helpful) return true;
        }
        return false;
    }

    /// <summary>以成品记录建疗程，耐受只折算一次。无效首段且没有合法潜伏层时保留实物。</summary>
    internal static bool Take(ActorExtend owner, Entity item, ref Elixir pill)
    {
        var profile = new ElixirProfile(item);
        var parts = pill.Parts ?? DosePlan.Original(pill.Type, pill.value, profile);
        bool metabolism = pill.Type.Principles != null || pill.Type.effect_type == ElixirEffectType.Restore && profile.Sustained;
        string tolerance = Prefix + profile.Kind;
        float previous = metabolism ? Residue(owner.Base, tolerance) : 0;
        owner.E.TryGetComponent(out ElixirCourse active);
        var blend = active.Mix(profile);
        float strength = (1 - .55f * previous) * blend.Efficiency;
        if (strength != 1)
        {
            parts = (DosePart[])parts.Clone();
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Action != DoseAction.Spell) parts[i].Share *= strength;
        }
        var course = new DoseTrack
        {
            Formula = pill.elixir_id, Kind = profile.Kind, Parts = parts, Progress = new DoseProgress[parts.Length],
            Structure = profile.Structure, Interaction = blend.Efficiency - 1,
            Potency = profile.Strength * (pill.Type.Principles == null ? strength : 1), Since = Now(owner.Base),
            WorkedAt = Now(owner.Base) - 1, Impurity = metabolism ? Mathf.Clamp01(profile.Impurity + blend.Waste) : 0
        };
        if (Clinic.Chart(owner) is { Bound:false } visit && visit.Formula==pill.elixir_id && visit.Batch==pill.Batch)
        {
            course.Physician=visit.Physician;
            course.Visit=visit.Number;
            visit.Bound=true;
        }
        course.Advance(owner, course.Since, false, null);
        if (course.Applied <= 0 && (course.Portions == 0 || pill.Type.Principles == null ||
            !Array.Exists(parts, part => part.Start > 0 || part.Moment != EffectMoment.Timed))) return false;
        if (metabolism)
        {
            Store(owner.Base, tolerance, previous + .25f);
            Store(owner.Base, Waste, Residue(owner.Base, Waste) + course.Impurity);
        }
        if (course.Portions > 0)
        {
            active.Add(owner, course);
        }
        else if (metabolism) course.Finish(owner.Base);
        if (blend.Waste > 0) Knowledge.Inquiry.Observe(owner, Knowledge.Motive.Shortage, 2);
        return true;
    }

    /// <summary>事件到达时核对时限、前序实收和条件。受击与进阶不能互相冒领。</summary>
    internal bool Ready(int i, double now, EffectMoment moment, Actor actor)
    {
        var part = Parts[i];
        int before = part.After - 1;
        return part.Moment == moment && Progress[i].Done < part.Count &&
            now >= Since + part.Start + Progress[i].Done && now < Deadline &&
            (part.Below <= 0 || actor.getHealthRatio() <= part.Below) &&
            (before < 0 || Progress[before].Done == Parts[before].Count &&
                EffectSequence.Allows(part.Link, Progress[before].Applied));
    }

    /// <summary>潜伏期限上限随最晚一层推后。</summary>
    internal double Deadline
    {
        get
        {
            double until = Since + 120;
            foreach (var part in Parts) until = Math.Max(until, Since + part.Start + part.Count + 30);
            return until;
        }
    }

    /// <summary>确认单次实际改变。寿元、神魂和突破均不能重复支取。</summary>
    internal void Commit(int i, float amount)
    {
        Progress[i].Done++;
        Progress[i].Applied += amount;
        Applied += amount;
    }

    /// <summary>所有层按到期时刻、原方顺序推进。同一击最多消耗各层一份，失去目标不扣潜伏份额。</summary>
    internal void Advance(ActorExtend owner, double now, bool hurt, Actor attacker)
    {
        double until = Deadline;
        // 补算时在每个时间点交错推进各层，依赖项只在前序真正结束后检查。
        double step = NextAt == 0 ? Since : Math.Min(now, NextAt);
        while (true)
        {
            NextAt = double.MaxValue;
            Portions = 0;
            bool changed = false;
            for (int i = 0; i < Parts.Length; i++)
            {
                var part = Parts[i];
                ref var state = ref Progress[i];
                if (state.Done >= part.Count) continue;
                int before = part.After - 1;
                if (before >= 0)
                {
                    if (Progress[before].Done < Parts[before].Count) continue;
                    if (!EffectSequence.Allows(part.Link, Progress[before].Applied))
                    {
                        state.Done = part.Count;
                        continue;
                    }
                }
                double due = Since + part.Start + state.Done;
                bool reactive = part.Moment != EffectMoment.Timed;
                if (!reactive) due -= Acceleration;
                if (reactive && step >= until) { state.Done = part.Count; continue; }
                if (due <= step && (!reactive || part.Moment == EffectMoment.Hurt && hurt && step == now))
                {
                    float result = part.Below > 0 && owner.Base.getHealthRatio() > part.Below
                        ? 0 : Apply(owner, part, attacker);
                    if (result > 0 || !reactive)
                    {
                        Commit(i, result);
                        changed = true;
                        continue;
                    }
                }
                NextAt = Math.Min(NextAt, reactive ? until : due);
                Portions = Math.Max(Portions, part.Count - state.Done);
            }
            if (step == now) hurt = false;
            if (changed) continue;
            if (NextAt <= now) { step = NextAt; continue; }
            if (hurt) { step = now; continue; }
            return;
        }
    }

    /// <summary>直接操作复用战斗和状态服务，施法只确认已提交的预付原术，命中由法体另行记录。</summary>
    private float Apply(ActorExtend owner, DosePart part, Actor attacker)
    {
        float amount = part.Share / part.Count;
        var actor = owner.Base;
        switch (part.Action)
        {
            case DoseAction.Formula:
                var asset = Libraries.Manager.ElixirLibrary.get(Formula);
                var dose = new Elixir { value = amount, elixir_id = Formula };
                var binding = asset.Bindings[part.Binding];
                return binding.Check(owner, default, ref dose) && binding.Apply(owner, default, ref dose) ? 1 : 0;
            case DoseAction.Spell:
                return StoredSpell.Release(actor, attacker, part.Spell, amount * DosePlan.Capacity, OutletMotion.Inner) ? 1 : 0;
            case DoseAction.Spirit:
                if (!owner.HasCultisys<Xian>()) return 0;
                float room = owner.GetWakanRestoreLimit() - owner.GetCultisys<Xian>().wakan;
                float restored = CombatResourceEffects.RestoreWakan(actor, Mathf.Min(room, amount));
                SpellInsights.Witness(actor, RecipientSpellV4.SpiritPearl, restored);
                return restored;
            case DoseAction.Health:
                float healed = SpellOperations.Heal(actor,
                    Mathf.Min(amount, SpringHealCast.ReadLife(actor).Maximum * .08f) * Potency);
                if(healed>0 && Physician>0 && Clinic.Chart(owner) is {} visit &&
                   visit.Physician==Physician && visit.Number==Visit)visit.Applied+=healed;
                if (healed > 0) SpellInsights.FromResult(actor, SpellEventKind.Healed, BasicSpellRole.Support);
                return healed;
            case DoseAction.ClearMind:
                int cleared = CombatStatusEffects.RemoveStatus(actor, StatusEffects.Daze, null, 1) +
                    CombatStatusEffects.RemoveStatus(actor, StatusEffects.SoulTrauma, null, 1);
                if (cleared > 0) SpellInsights.FromResult(actor, SpellEventKind.StatusCleared, BasicSpellRole.Support);
                return cleared;
            case DoseAction.Detox:
            case DoseAction.Purify:
                float waste = Residue(actor, Waste);
                float removed = part.Action == DoseAction.Detox ? Mathf.Min(waste, Potency * .5f) : 0;
                if (removed > 0) Store(actor, Waste, waste - removed);
                int poison = CombatStatusEffects.RemoveStatus(actor, StatusEffects.Poison, null, 1);
                SpellInsights.Witness(actor, RecipientSpellV4.CleansePoison, poison);
                return removed + poison;
            case DoseAction.Empower:
                var stats = new BaseStats();
                for (int i = 0; i < Cultiway.Const.ElementIndex.Count; i++)
                    stats[WorldboxGame.BaseStats.MasterStats[i]] = ElementComposition.Static.Lightning[i] * 60 * Potency;
                if (!CombatStatusEffects.ApplyStrongestStats(actor, StatusEffects.BattleBlessing, 8, Potency, actor, stats).Changed) return 0;
                SpellInsights.Witness(actor, ThunderMightV4.Recipe, 1);
                return 1;
            default: return MedicinePrinciples.Apply(owner, part.Action, amount);
        }
    }

    /// <summary>一丸只结一次残留与史册。</summary>
    internal void Finish(Actor actor)
    {
        float accumulated = Residue(actor, Waste);
        if (Impurity >= .25f || accumulated >= .5f)
            VenomPouchCast.PutPoison(actor, actor, actor.GetExtend().GetPowerLevel(), Mathf.Max(Impurity, accumulated));
        if (Applied <= 0 || Dose <= 0 || !Core.Chronicles.WorldChronicle.CanWrite(actor)) return;
        var book = Core.Chronicles.WorldChronicle.Book;
        var first = book.Find(Dose);
        if (first?.Kind != "Consume" || first.Lead.Key != Core.Chronicles.WorldChronicle.Person(actor.id)) return;
        var parties = Core.Chronicles.WorldChronicle.Context(actor);
        parties.Add(first.Role("item"));
        book.Append(new Core.Chronicles.Fact(Core.Chronicles.WorldChronicle.Stamp(actor), "Course",
            parties.ToArray(), cause: Dose));
    }
}
