using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Artifacts;
using Cultiway.Core.Language;
using Cultiway.Core.Skills.Spells;
using Newtonsoft.Json;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>原术只交付一次动作、结果和接续。载体提供从何处施放、谁付费等关系。</summary>
internal sealed partial class SkillReading
{
    /// <summary>法宝使用器身实际投射的配方和阵位，不能套用持有者所学的同名术。</summary>
    internal static SkillReading Projection(ArtifactProjection shot) =>
        SpellV4Catalog.TryGet(shot.Id, out var definition) && shot.Recipe != null
            ? new SkillReading(shot.Id, Title(shot.Id), shot.Id, shot.Recipe, null, null, 0, false,
                range: shot.Range, radius: definition.Radius) : null;

    /// <summary>选材时优先保留作用。接续中的条件、对象和次数一起取舍。</summary>
    internal ContentPlan DescribeUse(Phrase source = default, bool exact = false, bool follow = true)
    {
        var subject = new Referent(Id, Name);
        var plan = new ContentPlan();
        plan.Add(new Evidence(subject, Meaning.Relation, "source"), source, 92);
        if (Facts?.Formation?.Slots.Length > 1)
        {
            plan.Add(new Evidence(subject, Meaning.Ability, "formation"), Phrase.Literal(MovementText), 99);
            plan.Add(new Evidence(subject, Meaning.Ability, "mechanism"), Phrase.Literal(exact ? Mechanism : Purpose), 98);
        }
        else
        {
            plan.Add(new Evidence(subject, Meaning.Ability, "effect"),
                Phrase.Literal(exact ? Short : Purpose), 100);
            int stepIndex = 0;
            foreach (var line in Movement())
                plan.Add(new Evidence(subject, Meaning.Property, "route/" + stepIndex++), Phrase.Literal(line), 64);
        }
        if (follow && Design != null)
            plan.Add(new Evidence(subject, Meaning.Relation, "condition"), Phrase.Literal(Continuation), 88);
        return plan;
    }

    /// <summary>记录实际可比项目。保留每一段的门槛和时序，禁止比较渲染后的句子。</summary>
    internal ChangeSet Measures()
    {
        var d = Design;
        var set = new ChangeSet
        {
            ["Cost"] = Cost, ["Range"] = Range, ["Radius"] = Radius, ["Payment"] = OnEffect,
            ["Art"] = basis ?? Id, ["Modifiers"] = JsonConvert.SerializeObject(new { Affixes = d?.Affixes ?? [], Traits = d?.MemberTraits }),
            ["Follow"] = d?.Follow, ["Stages"] = d?.Stages == null ? null : JsonConvert.SerializeObject(d.Stages),
            ["Gate"] = (d?.On ?? default, d?.DamageFrequency ?? default, d?.Imprint ?? default,
                d?.DirectionalFollow ?? false, d?.AutoFollow ?? false)
        };
        if (Facts is not { } f) return set;
        set["Shape"] = f.Gesture;
        set["Element"] = f.Material;
        set["Effect"] = (f.Results, f.Terrain, f.Behind, f.Self, f.Target, change);
        set["Trigger"] = f.Triggers;
        set["Waves"] = (float)f.Waves;
        set["Count"] = (float)f.Count;
        set["Duration"] = f.Duration;
        set["Path"] = (f.Route, f.Returns, f.Penetrations, f.Layout, f.Source, f.Distributed, f.Bond, f.Destination);
        set["Formation"] = JsonConvert.SerializeObject(new { Members = d?.Companions, Parts = d?.Weights, Timing = d?.Cadence, Motion = d?.Swarm, Layout = d?.Arrangement });
        set["Power"] = f.Rules.FirstOrDefault(r => r.Amount.HasValue).Amount;
        return set;
    }

    /// <summary>作品改动和书稿改订读取同一份比较。篇幅充足时保留数值和接续条件。</summary>
    internal string Difference(SkillReading before)
    {
        if (before == null) return Body;
        var differences = Measures().ComparedWith(before.Measures()).ToList();
        var result = new ContentPlan();
        var subject = new Referent(Id, Name);
        bool chain = false, path = false;
        foreach (var delta in differences)
        {
            var changeText = delta.Describe(true);
            if (delta.Aspect is "Gate" or "Stages" or "Follow")
            {
                if (chain) continue;
                chain = true;
                changeText = string.IsNullOrEmpty(before.Continuation) ? Say("deltaAdd", Continuation) :
                    string.IsNullOrEmpty(Continuation) ? Say("deltaRemove", before.Continuation) :
                    Say("changed", before.Continuation, Continuation);
            }
            else if (delta.Aspect is "Formation" or "Path" && !string.IsNullOrEmpty(MovementText))
            {
                if (path) continue;
                path = true;
                changeText = Words.Current.Sentences([changeText, MovementText]);
            }
            else if (delta.Aspect == "Cost") changeText = Say("deltaCost", before.Cost.ToString("0.##"), Cost.ToString("0.##"));
            else if (delta.Aspect == "Payment") changeText = Say("changed", before.OnEffect ? Term("then") : Term("now"),
                OnEffect ? Term("then") : Term("now"));
            else if (delta.Aspect == "Modifiers" && Design?.Affixes is { Length: > 0 } traits)
                changeText += " · " + Words.Current.Names(traits.Select(key => Words.Term("Cultiway.SkillV4.Interaction." + key)));
            result.Add(new Evidence(subject, Meaning.Change, delta.Aspect), Phrase.Literal(changeText), 100, result.Count);
        }
        var text = result.Write(WritingStyle.Plain).Text;
        return text.Length == 0 ? Term("deltaSame") : text;
    }
}
