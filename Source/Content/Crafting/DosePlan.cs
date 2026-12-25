using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Libraries;
using Cultiway.Content.Semantics;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Crafting;

/// <summary>作用对应真实的资源、状态、丹方操作或原术。层位由起始时间、次数和触发决定。</summary>
public enum DoseAction { Formula, Spirit, Health, ClearMind, Detox, Purify, Empower, Spell, Focus, Conserve, Anchor, Temper, Wash, Mend, Longevity, Sustain }

/// <summary>一段药性。丹方中的份额是相对权重，成品中是本丸确定的预算。</summary>
public struct DosePart
{
    /// <summary>实际作用。</summary>
    public DoseAction Action;
    /// <summary>丹方中已审核的属性或一次性操作序号。</summary>
    public int Binding;
    /// <summary>释放开始时刻和分几次。</summary>
    public int Start, Count;
    /// <summary>投入份额、每次间隔由统一药力时钟解释。</summary>
    public float Share;
    /// <summary>可选的前序丹纹，从一开始编号。</summary>
    public int After;
    /// <summary>前序实际改变条件。</summary>
    public EffectLink Link;
    /// <summary>定时或受击。</summary>
    public EffectMoment Moment;
    /// <summary>只有生命比例低于此值才触发，零表示不限。</summary>
    public float Below;
    /// <summary>完整原术编号。</summary>
    public string Spell;
}

/// <summary>把成品材料与已掌握原理转为一组可独立释放的层。只在定型时查询材料和人物。</summary>
internal static class DosePlan
{
    /// <summary>每单位药力可承载的预付力量，所有术按同一换算，分丸后再次检查。</summary>
    internal const float Capacity = 10f;

    /// <summary>材料对应的共用作用。</summary>
    internal static DoseAction Action(MedicineKind kind) => kind switch
    {
        MedicineKind.Blood => DoseAction.Health,
        MedicineKind.Mind => DoseAction.ClearMind,
        MedicineKind.Marrow => DoseAction.Detox,
        MedicineKind.Storm => DoseAction.Empower,
        _ => DoseAction.Spirit
    };

    /// <summary>指定配伍优先用实际生效的根本作用题名，避免采用已被替换的候选属性。</summary>
    internal static string Name(DosePart[] parts, string fallback)
    {
        if (parts == null || parts.Length == 0) return fallback;
        var chosen = parts.OrderByDescending(p => p.Action >= DoseAction.Spell).ThenByDescending(p => p.Share).First();
        string stem = chosen.Spell == null ? ("Cultiway.Dose." + chosen.Action).Localize() : ArrayDrawing.SpellName(chosen.Spell);
        return string.Format("Cultiway.Dose.Title".Localize(), stem);
    }

    /// <summary>物品、书页与配伍选项读取真实时机。只在展示时生成文本。</summary>
    internal static string Describe(DosePart[] parts) => string.Join(" · ", parts.Select(p =>
    {
        string name = p.Action == DoseAction.Spell ? ArrayDrawing.SpellName(p.Spell) :
            ("Cultiway.Dose." + p.Action).Localize();
        string timing = p.Moment != EffectMoment.Timed ? p.Moment.ToString() : p.Start > 0 ? "Delay" : p.Count > 1 ? "Slow" : "Now";
        return string.Format(("Cultiway.Dose." + timing).Localize(), name, p.Count, p.Start);
    }));

    /// <summary>旧丸与旧疗程按旧份额还原，首次清神、次剂净化、末剂排渣均不重放。</summary>
    internal static DosePart[] Original(ElixirAsset asset, float value, ElixirProfile profile)
    {
        if (asset.effect_type != ElixirEffectType.Restore)
            return [new() { Action = DoseAction.Formula, Count = 1, Share = value }];
        return Recovery(value, profile.Kind, profile.Sustained ? 3 : 1, profile.Purifying);
    }

    /// <summary>旧格式的附带作用与恢复共用一份输入，转换时只保留未结算的次数。</summary>
    internal static DosePart[] Recovery(float value, MedicineKind kind, int count, bool clean)
    {
        List<DosePart> parts = [new() { Action = DoseAction.Spirit, Count = count, Share = value }];
        if (kind == MedicineKind.Blood || count == 3 && kind != MedicineKind.Restore)
            parts.Add(new() { Action = Action(kind), Count = kind == MedicineKind.Blood ? count : 1, Share = value });
        if (clean && count >= 2) parts.Add(new() { Action = DoseAction.Purify, Count = 1, Start = count - 2, Share = value });
        return parts.ToArray();
    }

    /// <summary>先按实际投入归类，再按药方或加工自动安排，最后扣除封存占用的份额。</summary>
    internal static DosePart[] Brew(ActorExtend maker, Entity item, ElixirAsset asset, float value) =>
        Compile(maker, item.GetComponent<CraftIngredients>().Inputs, asset, value);

    /// <summary>缺少封存原术或替代材料不够时，在锁料前拒绝。分丸后按实际剂量复核。</summary>
    internal static bool CanBrew(ActorExtend maker, Entity[] materials, ElixirAsset asset)
    {
        if (asset.Weave == null) return true;
        try
        {
            Compile(maker, MaterialFacts.Record(materials).Inputs, asset, ElixirAsset.CalculateBatchPotency(materials));
            return true;
        }
        catch (ArgumentException) { return false; }
    }

    /// <summary>开炉前和定型时用同一份能力检查。持有完整实物时才可提交。</summary>
    internal static DosePart[] Compile(ActorExtend maker, MaterialLot[] lots, ElixirAsset asset, float value,
        DosePart[] requested = null)
    {
        var profile = new ElixirProfile(lots);
        if (asset.Principles == null) return Original(asset, value, profile);
        var weights = new Dictionary<DoseAction, float>();
        bool conductive = false;
        foreach (var lot in lots)
        {
            var action = Action(ElixirProfile.Property(lot, out float amount));
            conductive |= lot.Conductive;
            weights.TryGetValue(action, out float current);
            weights[action] = current + Math.Max(1f, amount);
        }
        if (profile.Purifying) weights[DoseAction.Purify] = 1;
        int pulses = profile.Sustained || weights.Count > 1 ? 3 : 1;
        List<DosePart> available = new();
        for (int i = 0; i < asset.Bindings.Length; i++)
        {
            bool restore = asset.Bindings[i].Mode == ElixirEffectType.Restore;
            available.Add(new DosePart { Action = restore ? DoseAction.Spirit : DoseAction.Formula,
                Binding = i, Count = restore ? pulses : 1, Share = 1 });
        }
        foreach (var pair in weights.OrderBy(p => p.Key))
        {
            if (available.Any(p => p.Action == pair.Key)) continue;
            available.Add(new DosePart { Action = pair.Key, Share = .5f + pair.Value / 100f,
                Start = pair.Key == DoseAction.Purify ? 1 : 0,
                Count = pair.Key is DoseAction.Spirit or DoseAction.Health ? pulses : 1 });
        }
        var deep = MedicinePrinciples.Available(lots).ToArray();
        // 已学术只在实际能传导的炉料上刻入。兼容性来自配方和部位，选择顺序可复现。
        float reserve = value;
        var spells = conductive ? StoredSpell.Known(maker).Where(p => p.Spell.Cost <= value * Capacity * .75f)
            .OrderByDescending(p => asset.recipe_context.GetSemanticScore(SpellV4Catalog.ResolveElement(p.Recipe)).Net)
            .ThenBy(p => p.Spell.Id, StringComparer.Ordinal).ToArray() : [];
        var layout = requested ?? asset.Weave;
        var parts = layout?.ToArray() ?? available.ToArray();
        if (layout == null && deep.Length > 0)
        {
            int limit = Math.Min(deep.Length, 1 + asset.recipe_context.quality_stage);
            parts = [.. parts, .. deep.OrderBy(p => (uint)(asset.composition_seed ^ ((int)p.Action * 7919))).Take(limit)];
        }
        available.AddRange(deep);
        if (layout == null && spells.Length > 0)
        {
            var port = spells[0];
            parts = [.. parts, new DosePart { Action = DoseAction.Spell, Spell = port.Spell.Id,
                Moment = EffectMoment.Hurt, Count = 1, Start = port.Recipe.WornProtection ? 0 : pulses - 1 }];
        }
        var direct = new List<int>();
        var used = new HashSet<int>();
        for (int i = 0; i < parts.Length; i++)
        {
            ref var part = ref parts[i];
            if (!Valid(part, i) || parts.Length > 32 || part.After > 0 && part.Link != EffectLink.Always &&
                parts[part.After - 1].Action == DoseAction.Spell)
                throw new ArgumentException("丹纹次序或次数无效");
            if (part.Action == DoseAction.Spell)
            {
                string id = part.Spell;
                var port = spells.FirstOrDefault(p => p.Spell.Id == id);
                if (port == null || part.Moment == EffectMoment.Timed && !port.Recipe.SelfTarget)
                    throw new ArgumentException("炉料、药力、目标或已学原术不足");
                part.Share = port.Spell.Cost * part.Count / Capacity;
                reserve -= part.Share;
                continue;
            }
            var act = part.Action;
            var moment = part.Moment;
            int index = part.Binding;
            if (act is not (DoseAction.Health or DoseAction.Spirit or DoseAction.Formula) &&
                (!used.Add(~(int)act) || part.Count > 1) ||
                !available.Any(p => p.Action == act && (act != DoseAction.Formula || index == p.Binding) && (act < DoseAction.Focus || p.Moment == moment)) ||
                act == DoseAction.Formula && (!used.Add(index) || part.Count != 1) || part.Share <= 0)
                throw new ArgumentException("本炉缺少药性或重复使用一次性操作");
            direct.Add(i);
        }
        if (reserve < 0 || direct.Count > 0 && reserve <= 0 || parts.Length == 0) throw new ArgumentException("超出本丸药力");
        var shares = EffectSequence.Divide(reserve, direct.Select(i => parts[i].Share).ToArray());
        for (int i = 0; i < direct.Count; i++) parts[direct[i]].Share = shares[i];
        return parts;
    }

    /// <summary>成品与未完疗程只允许调用本方已经编译的效果。</summary>
    internal static bool ValidBindings(ElixirAsset asset, DosePart[] parts)
    {
        if (parts == null || parts.Length is < 1 or > 32) return false;
        for (int i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            if (!Valid(part, i) || part.Action == DoseAction.Formula &&
                (asset?.Bindings == null || (uint)part.Binding >= asset.Bindings.Length || asset.Bindings[part.Binding].Apply == null ||
                 part.Count != 1)) return false;
        }
        return true;
    }

    /// <summary>只允许有限的向前依赖，定时段永远不会等待自身。</summary>
    internal static bool Valid(DosePart part, int index) => part.Count is >= 1 and <= 64 &&
        part.Start is >= 0 and <= 3600 && part.After >= 0 && part.After <= index &&
        part.Below is >= 0 and <= 1 && part.Share is >= 0 and <= float.MaxValue &&
        part.Moment is >= EffectMoment.Timed and <= EffectMoment.Lethal &&
        part.Link is >= EffectLink.Always and <= EffectLink.Unchanged &&
        part.Action is >= DoseAction.Formula and <= DoseAction.Sustain &&
        (part.Action != DoseAction.Spell || !string.IsNullOrEmpty(part.Spell)) &&
        (part.Moment != EffectMoment.Lethal || part.Action == DoseAction.Sustain) &&
        (part.Moment != EffectMoment.Attempt || part.Action == DoseAction.Focus);
}
