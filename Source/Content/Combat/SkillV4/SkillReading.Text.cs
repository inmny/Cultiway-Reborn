using System;
using Cultiway.Core.Visuals.ActorActions;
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
            var meaning = Facts.Rules.FirstOrDefault(r=>r.Meaning.Verb!=null).Meaning;
            string element = Term("element."+Facts.Material);
            if (element.Length==0) element=Name;
            if (meaning.Verb=="Aid") return Say("Aid",Term(meaning.Subject),meaning.Value?.ToString("0.##"));
            if (meaning.Verb=="Hinder")
            {
                var status = Term(meaning.Subject);
                return meaning.Value.HasValue ? Say(meaning.Scaled?"HinderScale":"HinderFor",status,meaning.Value.Value.ToString("0.##"))
                    : Say("Hinder",status);
            }
            if (meaning.Verb!=null && Term(meaning.Verb).Length>0) return Say(meaning.Verb,element);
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
            string move = Facts.Gesture switch
            {
                SpellGesture.Veil => Say("Intercept",element),
                SpellGesture.Ward => Say("ShieldProtect",element),
                SpellGesture.Barrage when Facts.Count>1 => Say("volley",Number(Facts.Count)),
                SpellGesture.Seal or SpellGesture.Strike or SpellGesture.Bolt or SpellGesture.Field or SpellGesture.Falling => null,
                _ => Term(Facts.Gesture.ToString())
            };
            if (string.IsNullOrWhiteSpace(move)) move=null;
            if (move!=null && Facts.Gesture!=SpellGesture.Barrage) return move;
            bool Has(SpellEventKind effect) => (Facts.Results & effect)!=0;
            if (Facts.Reflects) return Term("ShieldReflect");
            if (Has(SpellEventKind.Braked)) return Term("Brake");
            if (Has(SpellEventKind.Healed)) return Say("CastHeal",element);
            if (Has(SpellEventKind.Grown)) return Say("CastGrowth",element);
            if (Has(SpellEventKind.StatusCleared)) return Say("CastClean",element);
            if (Has(SpellEventKind.Pulled)) return Say("Pull",element);
            if (Has(SpellEventKind.Damage))
            {
                string actionVerb = action switch
                {
                    ActorActionId.Thrust or ActorActionId.Slash or ActorActionId.FoldedElbow or ActorActionId.Heavy
                        or ActorActionId.PalmPush or ActorActionId.Channel or ActorActionId.Shoot or ActorActionId.Throw
                        => action.ToString(),
                    _ when Facts.Gesture==SpellGesture.Falling && Facts.Route==SpellFlightRoute.Native => "Descent",
                    _ when Facts.Self => "AtFeet",
                    _ when Facts.Pursuit>0 => "Chase",
                    _ when Facts.Gesture==SpellGesture.Strike => "Blow",
                    _ when Facts.Gesture==SpellGesture.Bolt => "Directed",
                    _ when Facts.Gesture==SpellGesture.Field => "CastArea",
                    _ when Radius>0 => "StrikeArea",
                    _ => "AtTarget"
                };
                move ??= Say(Facts.Behind ? "StrikeBack" : actionVerb,element);
                var hit = Facts.Rules.FirstOrDefault(r=>r.Amount.HasValue);
                if (!hit.Amount.HasValue) return move;
                string damage=hit.Amount.Value.ToString("0.##");
                return Chinese ? Say(hit.Scales?"DamageBody":"DamageClause",move.TrimEnd('。'),damage)
                    : Join(new[]{move,Say(hit.Scales?"heavy":"HitValue",damage)});
            }
            if (Has(SpellEventKind.ResourceRestored)) return Term("ResourceRestored");
            if (Has(SpellEventKind.ResourceDrained)) return Term("ResourceDrained");
            if (Has(SpellEventKind.Repaired)) return Term("Repaired");
            if (Has(SpellEventKind.Extinguished)) return Term("Extinguished");
            if (Has(SpellEventKind.Blocked)) return Say("Intercept",element);
            if (Has(SpellEventKind.Ignited)) return Term("ignite");
            return move ?? (Term(Facts.Gesture.ToString()) is { Length: > 0 } phrase ? phrase : Term("Unavailable"));
        }
    }

    /// <summary>按实际成员和数量选择量词。英文单个成员与复数分开。</summary>
    private static string Quantity(SpellGesture gesture,int count,string name)
    {
        string prefix=count==1?"one.":"qty.";
        string key=prefix+gesture;
        return Say(Term(key).Length>0?key:prefix+"other",Number(count),name);
    }

    private string Members()
    {
        var picture=Facts.Formation;
        if (picture==null) return Quantity(Facts.Gesture,Facts.Count,Name);
        string names="";
        for(int i=0;i<picture.Numbers.Length;i++)
        {
            int count=picture.Numbers[i];
            if(count==0) continue;
            string title=i==0?Name:Title(Design?.Companions?.ElementAtOrDefault(i-1));
            var unit=Quantity(i==0?Facts.Gesture:picture.Gestures[i],count,title);
            names=names.Length==0?unit:Say("conjunction",names,unit);
        }
        return names;
    }

    private string WaveText => Facts.Waves>1?Say("waves",Number(Facts.Waves)):Term("together");

    /// <summary>按组计数。主术本就一次打出数枚时，不把一组说成一枚。</summary>
    private IEnumerable<string> Movement()
    {
        if (Facts == null) yield break;
        if (Facts.Source.HasValue) yield return Term(Facts.Source.Value.ToString());
        var swarm=Design?.Swarm;
        if (Facts.Formation?.Slots.Length>1)
        {
            string layout=Design?.Cadence?.Layout.ToString() ?? Facts.Layout;
            string from=swarm!=null ? Details("swarm."+swarm.From) : Details("layout."+layout);
            if (layout is "Tempo" or "Pulse")
                yield return Say("launch",Members(),WaveText);
            else yield return swarm!=null && swarm.From!=swarm.To
                ? Say("arrayShift",Members(),from,Details("swarm."+swarm.To),WaveText)
                : Say("arrayKeep",Members(),from,WaveText);
        }
        if (Facts.Distributed && Facts.Formation?.Slots.Length>1)
            yield return Term(Facts.Gesture is SpellGesture.Field or SpellGesture.Pillar or SpellGesture.Thunder
                ? "groundTarget" : "diffuse");
        if (Facts.Formation?.Path is { Length: > 0 } path)
            yield return Say("detailTrip", string.Join(Chinese?"、":" → ",path.Select(way=>Term("direction."+way))));
        else if (Facts.Route != SpellFlightRoute.Native) yield return Term(Facts.Route.ToString());
        if (Facts.Bond != SwarmBond.Independent) yield return Term(Facts.Bond.ToString());
        if (Facts.Returns > 0) yield return Say("regroup",Number(Facts.Returns));
        if (Facts.Penetrations > 0) yield return Term("pierce");
        if (Facts.Growth > 0 && surface == null) yield return Term("grow");
        if (Facts.Reflects && Facts.Formation!=null) yield return Term("Reflected");
        if ((Facts.Results & SpellEventKind.Split) != 0) yield return Term("Split");
    }

    /// <summary>同一个受击条件在预览、搜索和正文中使用相同口径。</summary>
    private static string Condition(SpellEventKind on, SpellDamageFrequency frequency, SpellStage stage)
    {
        string when = on == SpellEventKind.Damage ? Term(frequency switch
        {
            SpellDamageFrequency.Every => "perHit", SpellDamageFrequency.FirstPerTarget => "eachHit",
            _ => stage == null ? "firstHit" : "repeatHit"
        }) : Say("event",Details("on."+on));
        if (stage != null && stage.Condition != StageCondition.Always)
            when = Chinese ? when.TrimEnd('时')+Term(stage.Condition.ToString()) : when+" "+Term(stage.Condition.ToString());
        return when;
    }

    /// <summary>阶段的参与人、响应上限和连发份数分开表述。递归仅走当前路径，兄弟节点可以引用同一后招。</summary>
    private static IEnumerable<string> Chain(SpellV4Design design, string parent, HashSet<string> path, bool ground)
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
            if (stage?.Delay > 0) when = Say("afterWait",when,(stage.Delay*.001f).ToString("0.###"));
            string name = Title(next);
            bool impact = stage == null && ground && on == SpellEventKind.Damage;
            yield return parent == null ? Say(impact?"groundNext":"follow",when,name) : Say("next",parent,when,name);
            if (stage?.Gather > 0) yield return Say("gather",Number(stage.Gather));
            if (stage?.Repeat > 1)
                yield return Say("stageLimit",Number(stage.Limit),Number(stage.Repeat),(stage.Interval*.001f).ToString("0.###"));
            else if (stage != null && stage.Gather == 0)
                yield return stage.Limit==1 ? Term("stageOne") : Say("limit",Number(stage.Limit));
            if (stage == null && design.Imprint != ImprintTiming.Default)
                yield return Say("imprint",Details("imprint."+design.Imprint));
            foreach (var child in Chain(SpellV4Creations.DesignOf(next),name,path,false)) yield return child;
            path.Remove(next);
        }
    }

    internal string MovementText => Join(Movement());
    internal string Continuation => Design == null ? "" : Join(Chain(Design,null,new HashSet<string>(),
        Facts?.Rules.Any(r=>r.AtGround && r.On==Design.On)==true));

    /// <summary>成阵后以全阵作主语，基础单体的命中限制另放在详读中。</summary>
    internal string Lead => Facts?.Formation?.Slots.Length>1 ? MovementText : Join(new[]{Short,MovementText});
    internal string Body => Join(new[]{Lead,Continuation});

    internal string Mechanism
    {
        get
        {
            if (Facts?.Formation is not { } formation || formation.Slots.Length<=1) return "";
            string detail=Design?.Swarm is { } swarm && swarm.Spacing>0 && Facts.Waves>1
                ? Say("detailBeat",Number(swarm.Wave),(swarm.Spacing*.001f).ToString("0.###")) : "";
            return Join(new[]{Short,detail});
        }
    }

    /// <summary>视觉相同时仍可在题签区分实际扣血门槛。</summary>
    internal string Gate => Design?.DamageFrequency switch
    {
        SpellDamageFrequency.First => Term("headFirst"),
        SpellDamageFrequency.FirstPerTarget => Term("headEach"),
        SpellDamageFrequency.Every => Term("headEvery"),
        _ => null
    };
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
            foreach (var rule in Facts.Rules)
                if (rule.Meaning.Subject!=null) subject += " "+Term(rule.Meaning.Subject);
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
        if (Facts?.Formation!=null && before.Facts?.Formation!=null && before.Facts.Layout==Facts.Layout &&
            before.Facts.Destination==Facts.Destination && before.Facts.Bond==Facts.Bond &&
            before.Facts.Source==Facts.Source && before.Facts.Returns==Facts.Returns &&
            before.Facts.Route==Facts.Route && before.Facts.Distributed==Facts.Distributed)
        {
            if (before.Facts.Count!=Facts.Count)
                changes.Add(Say(before.Facts.Count<Facts.Count?"deltaCount":"deltaLess",before.Members(),Members()));
            else Compare(before.Members(),Members());
            if (before.Facts.Waves!=Facts.Waves) changes.Add(Say("deltaWave",WaveText));
            Compare(before.Mechanism,Mechanism);
        }
        else Compare(before.MovementText,MovementText);
        if (before.Design?.Affixes.Length > 0 || Design?.Affixes.Length > 0)
        {
            string Traits(SpellV4Design d) => string.Join(" · ",(d?.Affixes ?? [])
                .Select(key => LMTools.GetOrFallback("Cultiway.SkillV4.Interaction."+key,"")));
            Compare(Traits(before.Design),Traits(Design));
        }
        if (before.Continuation.Length==0 && Continuation.Length>0) changes.Add(Say("deltaAdd",Continuation));
        else if (Continuation.Length==0 && before.Continuation.Length>0) changes.Add(Say("deltaRemove",before.Continuation));
        else if (Design?.Follow!=null && Design.Follow==before.Design?.Follow && Design.DamageFrequency!=before.Design.DamageFrequency
            && Design.Stages==null && before.Design.Stages==null)
            changes.Add(Say("deltaGate",Condition(Design.On,Design.DamageFrequency,null),Title(Design.Follow)));
        else Compare(before.Continuation,Continuation,"back");
        if (Cost!=before.Cost) changes.Add(Say("deltaCost",before.Cost.ToString("0.##"),Cost.ToString("0.##")));
        Compare(before.OnEffect ? Term("then") : Term("now"), OnEffect ? Term("then") : Term("now"));
        return changes.Count == 0 ? Term("deltaSame") : string.Join(" / ",changes);
    }
}
