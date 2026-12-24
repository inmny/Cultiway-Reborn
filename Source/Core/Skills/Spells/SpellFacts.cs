using System;
using System.Collections.Generic;

namespace Cultiway.Core.Skills.Spells;

/// <summary>补足委托无法反推出的基础动作。组合沿配方复制，主题和成品不需要另行登记。</summary>
internal enum SpellGesture { Unspecified, Blade, Orb, ArcSplash, Lash, Pillar, Needle, Veil, Field, Ward, Motion, Barrage, Bolt, Strike, Seal, Summon, Passage, Stasis, Revive, Vortex, Petrify, Charm, Drift, Wall, Thunder, Lift, Press, Falling }

/// <summary>效果操作的可读参数。缺少基数时保留空值，避免把动态量解释成零。</summary>
internal readonly struct EffectMeaning(string verb, string subject = null, float? value = null, bool scaled = false)
{
    internal readonly string Verb = verb, Subject = subject;
    internal readonly float? Value = value;
    internal readonly bool Scaled = scaled;
}

/// <summary>数值由构造操作提供，展示不执行碰撞、伤害委托或世界查询。</summary>
internal readonly struct RuleFact(SpellEventKind on, SpellEventKind result, SpellRepeat repeat,
    SpellDamageFrequency frequency, float? amount, bool scales, EffectMeaning meaning, bool ground)
{
    internal readonly SpellEventKind On = on, Result = result;
    internal readonly SpellRepeat Repeat = repeat;
    internal readonly SpellDamageFrequency Frequency = frequency;
    internal readonly float? Amount = amount;
    internal readonly bool Scales = scales, AtGround = ground;
    internal readonly EffectMeaning Meaning = meaning;
}

/// <summary>从编译后的实际阵位读取可复用的数值，不引用人物、画家或世界。</summary>
internal sealed class SpellFacts
{
    internal readonly SpellGesture Gesture;
    /// <summary>实际可出手的阵位、分组与各自的法体，完全沿用已编排的顺序。</summary>
    internal readonly CastPicture Formation;
    internal readonly bool Distributed;
    internal readonly SpellEventKind Results, Triggers;
    internal readonly RuleFact[] Rules;
    internal readonly string Material, Terrain, Target;
    internal readonly bool Self, Behind, Reflects;
    internal readonly float Range, Radius, Pulse, Growth, Pursuit;
    internal readonly SpellEventKind Contact;
    internal readonly SpellSourceKind? Source;
    internal readonly SpellFlightRoute Route;
    internal readonly string Layout;
    internal readonly int Count, Waves, Returns, Penetrations;
    internal readonly bool Radial, Guided, Simultaneous, Repeats;
    internal readonly float Duration, Windup, Cost, OnEffect;
    internal readonly SwarmBond Bond;
    internal readonly SwarmLayout? Destination;

    internal SpellFacts(SpellRecipe recipe)
    {
        Distributed = recipe.Swarm?.Distribute == true;
        if (recipe.Arrangement?.Slots is { Length: > 0 }) Formation = new CastPicture(recipe);
        var rules = new List<RuleFact>(recipe.ContactEvents.Count + recipe.Effects.Count);
        void Collect(IReadOnlyList<EffectRule> items)
        {
            foreach (var rule in items)
                rules.Add(new RuleFact(rule.Events, rule.Emits, rule.Repeat, rule.DamageFrequency,
                    rule.BaseDamage, rule.ScalesWithBody, rule.Meaning, rule.AtGround));
        }
        Collect(recipe.ContactEvents);
        Collect(recipe.Effects);
        Rules = rules.ToArray();
        foreach (var rule in Rules)
        {
            Results |= rule.Result;
            Triggers |= rule.On;
        }
        Results |= recipe.ExternalResults;
        Count = recipe.Count;
        Source = recipe.Source?.Kind;
        Route = recipe.FlightRoute;
        Material = recipe.Material;
        Terrain = recipe.TerrainOperation;
        Target = recipe.Relation?.ToString();
        Self = recipe.SelfTarget;
        Behind = recipe.StrikesBehind;
        Reflects = recipe.Reflects;
        Range = recipe.Range;
        Radius = recipe.Radius;
        Pulse = recipe.PulseInterval;
        Growth = recipe.GrowthSeconds;
        Pursuit = recipe.PursuitSpeed;
        Contact = recipe.Contact.Query;
        Duration = recipe.Duration;
        Windup = recipe.Preparation;
        Cost = recipe.UpfrontCost;
        OnEffect = recipe.EffectCost;
        Penetrations = recipe.Penetrations;
        Radial = recipe.BlastRadius != null;
        Returns = recipe.Swarm?.Returns ?? 0;
        Guided = recipe.Swarm?.Guided == true;
        Bond = recipe.Swarm?.Bond ?? SwarmBond.Independent;
        Destination = recipe.Swarm?.To;
        Layout = recipe.Swarm?.From.ToString() ?? recipe.Arrangement?.Mode.ToString() ?? recipe.Layout.ToString();
        Waves = 1;
        if (recipe.Swarm is { } swarm) Waves = swarm.Spacing == 0 ? 1 : (swarm.Count+swarm.Wave-1)/swarm.Wave;
        else if (recipe.Arrangement?.Slots is { Length: > 0 } slots)
        {
            for (int i = 1; i < slots.Length; i++)
                if (slots[i].Delay != slots[i-1].Delay) Waves++;
        }
        else if (recipe.Interval > 0f) Waves = Count;
        Simultaneous = Count > 1 && Waves == 1;
        Repeats = recipe.Contact.RepeatContacts || (Triggers & SpellEventKind.Pulse) != 0;
        Gesture = recipe.Gesture != SpellGesture.Unspecified ? recipe.Gesture :
            recipe.WornProtection ? SpellGesture.Ward :
            recipe.Contact.Barrier > 0 ? SpellGesture.Veil :
            recipe.NeedsMotion ? SpellGesture.Motion :
            recipe.Extent == SpellExtent.Strike ? SpellGesture.Strike :
            recipe.Extent == SpellExtent.Surface ? SpellGesture.Field :
            recipe.NativeCount > 1 ? SpellGesture.Barrage :
            recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still ? SpellGesture.Bolt : SpellGesture.Seal;
    }
}
