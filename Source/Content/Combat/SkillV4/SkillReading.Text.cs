using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SkillReading
{
    private const string Prefix = SpellV4Summary.Prefix;
    private static bool Chinese => LocalizedTextManager.instance.language == "cz";
    private static string Number(int value) => !Chinese ? value.ToString() : value == 2 ? "两" : Narrator.Number(value);
    private static string Term(string key) => LMTools.GetOrFallback("Cultiway.Reading."+key, "");
    private static string Say(string key, params object[] values) => string.Format(Term(key), values);
    private static string Details(string key) => LMTools.GetOrFallback(Prefix+key, Term("no"));
    private static string Title(string id) => id != null && SpellV4Catalog.TryGet(id,out var definition)
        ? LMTools.GetOrFallback(definition.Label,Term("no")) : Term("no");
    private static string Join(IEnumerable<string> parts) => string.Join(Chinese ? "" : " ", parts.Where(p=>!string.IsNullOrEmpty(p)));

    /// <summary>主句优先解释会影响操作的时机。在起手前不能承诺任何一个受击者必定掉血。</summary>
    internal string Short
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Authored)) return Authored;
            if (Facts == null) return Authored ?? Name;
            if (Facts.Terrain != null && Term(Facts.Terrain) is { Length: > 0 } work) return work;
            if (step != null && Term("step."+step) is { Length: > 0 } travel) return travel;
            if (Facts.Gesture == SpellGesture.Drift)
                return Join(new[]{Term("Drift"),Term(Facts.Material=="fire"?"burning":"chilling")});
            if (change is { } op && Term(op.Key) is { Length: > 0 } what)
            {
                string value = op.Amount.ToString("0.##");
                return op.Kind switch
                {
                    SpellEventKind.ResourceDrained => Say("Take",value,what),
                    SpellEventKind.ResourceRestored => Say("Give",value,what),
                    SpellEventKind.StatusApplied => Say(op.Friendly?"Bless":"Apply",what,value),
                    _ => Say("Clear",what)
                };
            }
            if (surface != null && Term("pool."+surface) is { Length: > 0 } area)
                return Join(new[]{area,Say("areaTime",Facts.Duration.ToString("0.##"))});
            string key = Facts.Behind ? "Behind" : Facts.Self && Facts.Gesture == SpellGesture.Seal ? "Self" : Facts.Gesture.ToString();
            string move = Term(key);
            if (Facts.Gesture is SpellGesture.Blade or SpellGesture.Orb or SpellGesture.Pillar or
                SpellGesture.ArcSplash or SpellGesture.Lash or SpellGesture.Drift or SpellGesture.Vortex or
                SpellGesture.Revive or SpellGesture.Summon or SpellGesture.Passage or SpellGesture.Petrify or
                SpellGesture.Charm or SpellGesture.Stasis or SpellGesture.Wall or SpellGesture.Thunder or SpellGesture.Lift or SpellGesture.Press) return move;
            if ((Facts.Results & SpellEventKind.Extinguished) != 0 && (Facts.Results & SpellEventKind.Damage) == 0)
                return Term("Extinguished");
            if (Facts.Results == SpellEventKind.Blocked) return Term("line");
            if (Facts.Gesture == SpellGesture.Barrage && Facts.Count > 1 && Design == null)
                move = Say("volley",Number(Facts.Count));
            if (Facts.Gesture == SpellGesture.Bolt && Facts.Pursuit > 0) move = Term("homing");
            if ((Facts.Results & SpellEventKind.Damage) != 0)
            {
                var hit = Facts.Rules.FirstOrDefault(r=>r.Amount.HasValue);
                if (hit.Amount.HasValue)
                    return Join(new[]{move,Say(hit.Scales?"heavy":"harm",hit.Amount.Value.ToString("0.##"))});
                if (Facts.Gesture == SpellGesture.Strike && !Facts.Behind) return Term("Near");
                if (Facts.Gesture == SpellGesture.Bolt) return Term("Contact");
                if (Facts.Gesture == SpellGesture.Seal && Radius > 0) return Term("SurfaceDamage");
            }
            foreach (var effect in Effects)
                if ((Facts.Results & effect) != 0)
                    return Join(new[]{move,Term(effect.ToString())});
            return move.Length > 0 ? move : Name;
        }
    }

    private static readonly SpellEventKind[] Effects = [SpellEventKind.Healed,SpellEventKind.Repaired,SpellEventKind.Grown,
        SpellEventKind.StatusCleared, SpellEventKind.Pulled,SpellEventKind.ResourceRestored,SpellEventKind.ResourceDrained,
        SpellEventKind.Damage,SpellEventKind.Ignited];

    /// <summary>按组计数。主术本就一次打出数枚时，不把一组说成一枚。</summary>
    private IEnumerable<string> Movement()
    {
        if (Facts == null) yield break;
        if (Facts.Source.HasValue) yield return Term(Facts.Source.Value.ToString());
        var swarm = Design?.Swarm;
        int count = swarm?.Count ?? Design?.Cadence?.Count ?? Design?.Arrangement?.Slots.Length ?? 1;
        if (count > 1)
        {
            bool mixed = Design?.Companions is { Length: > 0 };
            if (mixed)
                yield return Say("mixed",Title(Design.Basis),string.Join(Chinese?"、":" / ",Design.Companions.Select(Title)));
            string unit = mixed || count != Facts.Count ? "sets" : Facts.Gesture switch
            {
                SpellGesture.Blade=>"swords", SpellGesture.Orb=>"balls", SpellGesture.ArcSplash=>"shots",
                SpellGesture.Pillar=>"pillars",_=>"sets"
            };
            string members = Say(unit,Number(count));
            string from = swarm != null ? Details("swarm."+swarm.From) : Details("layout."+Emblem.Layout);
            string wave = Facts.Waves > 1 ? Say("waves", Number(Facts.Waves)) : Term("together");
            if (Emblem.Layout is "Tempo" or "Pulse")
                yield return Say("launch",members,wave);
            else yield return swarm != null && swarm.From != swarm.To
                ? Say("arrange",members,from,Details("swarm."+swarm.To),wave)
                : Say("form",members,from,wave);
        }
        if (swarm?.Distribute == true) yield return Term("Strikes");
        if (Facts.Route != SpellFlightRoute.Native) yield return Term(Facts.Route.ToString());
        if (Facts.Bond != SwarmBond.Independent) yield return Term(Facts.Bond.ToString());
        if (Facts.Returns > 0) yield return Say("regroup",Number(Facts.Returns));
        if (Facts.Penetrations > 0) yield return Term("pierce");
        if (Facts.Growth > 0 && surface == null) yield return Term("grow");
        if (Facts.Reflects) yield return Term("Reflected");
        if ((Facts.Results & SpellEventKind.Split) != 0) yield return Term("Split");
    }

    /// <summary>同一个受击条件在预览、搜索和正文中使用相同口径。</summary>
    private static string Condition(SpellEventKind on, SpellDamageFrequency frequency, SpellStage stage)
    {
        string when = on == SpellEventKind.Damage ? Term(frequency switch
        {
            SpellDamageFrequency.Every => "every", SpellDamageFrequency.FirstPerTarget => "target",
            _ => stage == null ? "first" : "repeatHit"
        }) : Say("event",Details("on."+on));
        if (stage != null && stage.Condition != StageCondition.Always)
            when = Chinese ? when.TrimEnd('时')+Term(stage.Condition.ToString()) : when+" "+Term(stage.Condition.ToString());
        return when;
    }

    /// <summary>阶段的参与人、响应上限和连发份数分开表述。递归仅走当前路径，兄弟节点可以引用同一后招。</summary>
    private static IEnumerable<string> Chain(SpellV4Design design, string parent, HashSet<string> path)
    {
        if (design == null) yield break;
        foreach (var stage in design.Stages ?? [])
            if (stage != null)
                foreach (var sentence in Branch(stage.Spell,stage.On,stage)) yield return sentence;
        if (design.Follow != null)
            foreach (var sentence in Branch(design.Follow,design.On,null)) yield return sentence;

        IEnumerable<string> Branch(string next, SpellEventKind on, SpellStage stage)
        {
            if (next == null || path.Count >= 12 || !SpellV4Catalog.TryGet(next,out _) || !path.Add(next))
            {
                yield return Term("missing");
                yield break;
            }
            string when = Condition(on,stage == null ? design.DamageFrequency : SpellDamageFrequency.Legacy,stage);
            if (stage?.Member >= 0)
            {
                string member = stage.Member == 0 ? design.Basis : design.Companions?.ElementAtOrDefault(stage.Member-1);
                when = Say("member",Title(member),when);
            }
            if (stage?.Delay > 0) when += (Chinese ? "，" : " ") + Say("delay",(stage.Delay*.001f).ToString("0.###"));
            string name = Title(next);
            yield return parent == null ? Say("follow",when,name) : Say("next",parent,when,name);
            if (stage?.Gather > 0) yield return Say("gather",Number(stage.Gather));
            if (stage?.Repeat > 1) yield return Say("repeat",Number(stage.Repeat),(stage.Interval*.001f).ToString("0.###"));
            if (stage != null && stage.Gather == 0) yield return Say("limit",Number(stage.Limit));
            if (stage == null && design.Imprint != ImprintTiming.Default)
                yield return Say("imprint",Details("imprint."+design.Imprint));
            foreach (var child in Chain(SpellV4Creations.DesignOf(next),name,path)) yield return child;
            path.Remove(next);
        }
    }

    internal string MovementText => Join(Movement());
    internal string Continuation => Design == null ? "" : Join(Chain(Design,null,new HashSet<string>()));
    internal string Body => Join(new[]{Short,MovementText,Continuation});
    internal string Search
    {
        get
        {
            var summary = Design == null ? null : new SpellV4Summary(Id,Design);
            string traits = summary?.Affixes == null ? "" : string.Join(" ",summary.Affixes.Values);
            // 检索由短词和事件标签构成，不为目录中每一行生成多段正文。
            string main = Name + " " + Say("mainKey",Name);
            if (Facts == null) return string.Join(" ", main,Id,traits,Trigger,summary?.Follow,Authored);
            string mask = string.Join(" ", SpellV4Catalog.IndividualResults(Facts.Results & SpellV4Catalog.ConfirmedResults)
                .Select(kind => Details("on."+kind)));
            string subject = change.HasValue ? Term(change.Value.Key) : null;
            return string.Join(" ",main, Design?.Basis, Id, Facts.Material, traits, Trigger, subject, mask,
                Facts.Source?.ToString(), Facts.Gesture.ToString(), Facts.Target, summary?.Follow,
                summary?.FirstSpell == null ? null : Say("followKey",summary.FirstSpell));
        }
    }

    /// <summary>只描述有变化的部分。相同主式更改施放与接续时，保留条件的原始归属。</summary>
    internal string Difference(SkillReading before)
    {
        if (before == null) return Body;
        var changes = new List<string>();
        void Compare(string a,string b,string label = null)
        {
            if (a == b) return;
            string change = Say("changed",string.IsNullOrEmpty(a)?Term("no"):a,string.IsNullOrEmpty(b)?Term("no"):b);
            changes.Add(label == null ? change : Say("colon",Term(label),change));
        }
        Compare(before.Name,Name);
        Compare(before.MovementText,MovementText);
        if (before.Design?.Affixes.Length > 0 || Design?.Affixes.Length > 0)
        {
            string Traits(SpellV4Design d) => string.Join(" · ",(d?.Affixes ?? [])
                .Select(key => LMTools.GetOrFallback("Cultiway.SkillV4.Interaction."+key,"")));
            Compare(Traits(before.Design),Traits(Design));
        }
        Compare(before.Continuation,Continuation,"back");
        Compare(before.Cost.ToString("0.##"),Cost.ToString("0.##"),"cost");
        Compare(before.OnEffect ? Term("then") : Term("now"), OnEffect ? Term("then") : Term("now"));
        return changes.Count == 0 ? Term("same") : string.Join(" / ",changes);
    }
}
