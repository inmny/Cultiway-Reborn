using System.Collections.Generic;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>已学法术、魔网与封存物品共用的四代术式说明。</summary>
internal sealed class SpellV4Summary
{
    /// <summary>显示字段和接续时点的本地化前缀。</summary>
    internal const string Prefix = "Cultiway.SpellDetails.";
    /// <summary>带实际生效条件的后招顺序。</summary>
    internal readonly string Follow;
    /// <summary>短题签直接取首段的条件与术名，完整描述仍供详情和检索使用。</summary>
    internal readonly string FirstCondition, FirstSpell;
    internal readonly SpellEventKind FirstEvent;
    /// <summary>可用于筛选的稳定编号与词条名称。</summary>
    internal Dictionary<string, string> Affixes { get; private set; }

    /// <summary>沿登记时已经校验的接续关系读取成品。</summary>
    /// <param name="id">已学或已封存的法术编号。</param>
    internal SpellV4Summary(string id, SpellV4Design draft = null)
    {
        if ((draft ?? SpellV4Creations.DesignOf(id)) is not { } design) return;
        foreach (string key in design.Affixes)
            Add(key, "Cultiway.SkillV4.Interaction." + key);
        if (design.Swarm is { } swarm)
        {
            string Layout(SwarmLayout layout) => LMTools.GetOrKey(Prefix + "swarm." + layout);
            int volley = SpellV4Catalog.RecipeFor(design.Basis)?.Count ?? 1;
            string quantity = volley == 1 ? swarm.Count.ToString() : $"{swarm.Count}×{volley}";
            (Affixes ??= new())["swarm"] = Layout(swarm.From) + " → " + Layout(swarm.To) + " ×" + quantity;
        }
        if (design.Swarm is { Guided: true } guided)
        {
            if (guided.Returns > 0) Affixes["returns"] = LMTools.GetOrKey(Prefix + "returns") + " ×" + guided.Returns;
            if (guided.Bond != SwarmBond.Independent) Add("bond", Prefix + guided.Bond);
        }
        if (design.Companions != null)
            foreach (string member in design.Companions)
                if (SpellV4Catalog.TryGet(member, out var row)) Add(member, row.Label);
        if (design.Cadence is { } cadence)
        {
            Add("layout." + cadence.Layout, Prefix + "layout." + cadence.Layout);
            if (cadence.Together) Add("together", Prefix + "together");
        }
        else if (design.Arrangement is { } arrangement)
            Add("layout." + arrangement.Mode, Prefix + "layout." + arrangement.Mode);

        // 后招可以也是自创术。按接续顺序显示每段要求，使用基础术名避免泄漏内部编号。
        int depth = 0;
        while (design != null && depth++ < 12)
        {
            if (design.Stages != null)
                foreach (var stage in design.Stages)
                {
                    if (stage?.Spell == null || !SpellV4Catalog.TryGet(stage.Spell, out var destination)) continue;
                    string when = LMTools.GetOrKey(Prefix + "on." + stage.On);
                    if(stage.Use!=StageUse.Follow)
                        when=LMTools.GetOrKey(Prefix+"use."+stage.Use)+
                            (stage.Use is StageUse.Beat or StageUse.Post ? "" : "·"+when);
                    if (stage.Gather > 0) when += "·" + LMTools.GetOrKey(Prefix + "gather") + "≥" + stage.Gather;
                    if (stage.Condition != StageCondition.Always) when += "·" + LMTools.GetOrKey(Prefix + stage.Condition);
                    string name = LMTools.GetOrKey(destination.Label);
                    if (Follow == null)
                    {
                        FirstCondition = when;
                        FirstSpell = name;
                        FirstEvent = stage.On;
                    }
                    Follow += (Follow == null ? "" : " / ") + when + "·" + name;
                    if (stage.Repeat > 1) Follow += " ×" + stage.Repeat;
                }
            if (design.Follow is not { } next || !SpellV4Catalog.TryGet(next, out var child)) break;
            string trigger = design.DamageFrequency == SpellDamageFrequency.Legacy
                ? LMTools.GetOrKey(Prefix + "on." + design.On)
                : LMTools.GetOrKey("Cultiway.SkillV4.DamageFollow." + design.DamageFrequency);
            if (design.Imprint != ImprintTiming.Default) trigger += "·" + LMTools.GetOrKey(Prefix + "imprint." + design.Imprint);
            string nextName = LMTools.GetOrKey(child.Label);
            if (Follow == null)
            {
                FirstCondition = trigger;
                FirstSpell = nextName;
                FirstEvent = design.On;
            }
            Follow += (Follow == null ? "" : " → ") + trigger + "·" + nextName;
            design = SpellV4Creations.DesignOf(next);
        }

        void Add(string id, string key) => (Affixes ??= new())[id] = LMTools.GetOrKey(key);
    }
}
