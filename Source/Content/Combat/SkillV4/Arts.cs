using Cultiway.Content.Artifacts;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Usage;
using Cultiway.Utils.Extension;
using UnityEngine;
using Ink = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using Kind = Cultiway.Core.Skills.Spells.SpellEventKind;
using Power = Cultiway.Core.ElementComposition.Static;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>法门只登记来历、动作、默认编排和真实作用。编排仍可由创法覆盖。</summary>
internal static class Arts
{
    /// <summary>沿用已学术和存档编号。</summary>
    internal static IEnumerable<(BasicSpellDefinition Spell, string Material, SpellRecipe Recipe)> Offerings()
    {
        var blade = SpiritBladeV4.Recipe.Copy();
        blade.Windup = .38f;
        blade.Duration = .76f;
        blade.Trajectory = ArtFlight.Bend(blade.Duration, .57f, .36f);
        blade.Effects = [WorldSpellEffects.Damage(22, Power.Iron, true)];
        yield return Entry("flying_blade", "BladeCall", Ink.Metal, "iron", 6, .95f,
            new(PracticeLine.Sword, ArtRoot.Blades, a => ArtRoot.Blades(a, false) > 0) { Array = Blades }, blade);

        var tide = new Pigment("#451735", "#74132f", "#bf163b", "#ff5345", "#ffdf99", "#ff8864");
        yield return Entry("blood_river", "CrimsonRiver", Ink.Yin, "neg", 7, 1.18f,
            new(PracticeLine.Blood, ArtRoot.Blood, PracticeShares.CanReform),
            ArtFlight.Launch(SpellGesture.Lash, ArtInk.Tide, tide, .86f, .41f, 1.26f, 3, .27f,
                ArtFlight.Bend(1.26f, 1.52f, 0, true), 1.34f, false, true,
                WorldSpellEffects.Damage(7, Power.Neg), new EffectRule(Kind.Damage, ArtFlight.Feed, emits:Kind.Healed)),
            crowds:true);

        yield return Entry("call_echo", "GhostGate", Ink.Yin, "neg", 5, 1.22f,
            new(PracticeLine.Echo, ArtRoot.Echo, a => Pledges.Occupied(a) > 0),
            ArtFlight.Launch(SpellGesture.Vortex, ArtInk.Wraith, Pigment.Spirit, .71f, .67f, 1.06f, 1, 0,
                ArtFlight.Bend(1.06f, 1.61f, 1.22f), 1.27f, true, false,
                WorldSpellEffects.Damage(17, Power.Neg, true), ArtFlight.Bind(() => StatusEffects.Daze),
                ArtFlight.Move(-1.4f)), control:true, distance:1);

        yield return Entry("plucked_string", "StringSong", Ink.Water, "water", 5, 1.7f,
            ArtRoot.Course(PracticeLine.Strings, () => CultivateMethods.PineChord, ArtRoot.Chord),
            ArtFlight.Launch(SpellGesture.Barrage, ArtInk.Strings, Pigment.Arc, .82f, .43f, .89f, 3, .37f,
                SpellTrajectories.LevelToAim(.89f), 2.06f, false, false, WorldSpellEffects.Damage(8, Power.Water)), distance:1);

        yield return Entry("play_stone", "ClosingNet", Ink.Earth, "earth", 6, 2,
            ArtRoot.Course(PracticeLine.Stones, () => CultivateMethods.Endgame),
            PlacedArt.Link(PlacedArt.Course(SpellGesture.Seal, ArtInk.Stones, Pigment.Bronze, 2, .32f, .49f, 4, .56f, 4,
                WorldSpellEffects.Damage(5, Power.Earth, repeat:SpellRepeat.EveryEvent),
                ArtFlight.Bind(() => StatusEffects.Slow)), 18), control:true, crowds:true);

        yield return Entry("brush_tiger", "InkTiger", Ink.Wood, "wood", 8, 1.22f,
            ArtRoot.Course(PracticeLine.Landscape, () => CultivateMethods.PaintedHills, ArtRoot.Ink),
            PlacedArt.Summon(ArtInk.Scroll, new("#211f32", "#484258", "#8f8592", "#e7c699", "#fff4ce", "#ef5937"),
                () => Actors.Tiger));

        var heat = WorkSpells.All[DeviceWork.Heat];
        yield return Entry("elixir_flame", "ElixirFlame", Ink.Fire, "fire", 5, 1.45f,
            ArtRoot.Course(PracticeLine.Elixir, () => CultivateMethods.Furnace),
            PlacedArt.Course(SpellGesture.Pillar, ArtInk.Kiln, Pigment.Flame, 1.45f, .38f, .57f, 3, .68f, 0,
                WorldSpellEffects.Damage(8, Power.Fire, repeat:SpellRepeat.EveryEvent),
                new EffectRule(Kind.Released, heat.Release, SpellRepeat.OncePerCast, emits:heat.Results)));

        yield return Entry("dragon_cry", "DragonVoice", Ink.Water, "water", 7, 2.12f,
            new(PracticeLine.None, (a, _) => ArtRoot.Dragon(a) && a.GetCultisys<Yao>().BodyStability >= 25 ? 1 : 0,
                ArtRoot.Dragon, ArtSource.Yao),
            ArtFlight.Launch(SpellGesture.Thunder, ArtInk.Roar, Pigment.Jade, .66f, .73f, .91f, 1, 0,
                SpellTrajectories.LevelToAim(.91f), 3.2f, false, false, WorldSpellEffects.Damage(20, Power.Water),
                ArtFlight.Move(2.25f)), distance:-1);
    }

    /// <summary>以器为骨，以修为分光。双翼交锋、七星拱卫、游龙衔尾、天门垂剑共用阵势控制。</summary>
    private static SpellSwarm Blades(float strength, int bodies)
    {
        float area = strength * strength;
        int count = area < 1.26f ? 1 : area < 2 ? 2 : area < 3.3f ? 7 : area < 5.7f ? 12 : 24;
        if (count == 1) return null;
        int wave = area < 2 ? 2 : area < 3.3f ? 1 : area < 5.7f ? 2 : 5;
        return new SpellSwarm
        {
            From = count < 10 ? SwarmLayout.Wings : SwarmLayout.Spiral,
            To = count == 2 ? SwarmLayout.Wings : count < 10 ? SwarmLayout.Halo :
                count < 20 ? SwarmLayout.Funnel : SwarmLayout.Dome,
            Bond = count is >= 10 and < 20 ? SwarmBond.Train : SwarmBond.Converge,
            Beat = 60, Window = (count - 1) * 60, Wave = wave, Spacing = 177 - Mathf.Min(3, bodies) * 13,
            Extent = count == 2 ? 6 : count < 10 ? 9 : 13, Shift = count < 3 ? 330 : 620,
            Distribute = true
        };
    }

    /// <summary>同一登记供领悟、人物技能、创法和实际选招使用。</summary>
    internal static (BasicSpellDefinition, string, SpellRecipe) Entry(string key, string label, string material,
        string icon, float cost, float radius, ArtRoot root, SpellRecipe recipe, bool control = false,
        bool crowds = false, int distance = 0)
    {
        recipe.Requirement = "v4." + key;
        SpellV4Catalog.Traditions.Add(recipe.Requirement, root);
        bool Ready(Actor a) => root.Ready(a) && (!recipe.SingleActivation || a.kingdom != null && SummonAndPortalV4.Free(a));
        int Weight(Actor actor, BaseSimObject target)
        {
            if (target == null || !Ready(actor)) return 0;
            if (root.Matches(PracticeLine.Blood) && PracticeShares.Read(actor.GetExtend()) is { Essence: >= 12 and < 14 } &&
                actor.getHealth() < actor.getMaxHealth() * .4f) return 0;
            float gap = (actor.current_position - target.current_position).magnitude;
            return 19 + (crowds ? Mathf.Min(4, actor._aggression_targets.Count) * 4 : 0) +
                (distance < 0 && gap < 4 || distance > 0 && gap > 5 ? 14 : 0);
        }
        return (new BasicSpellDefinition(recipe.Requirement, "Cultiway.SkillV4." + label, "element_root/" + icon, cost, 12, radius)
        {
            Channel = ActiveAbilityChannel.World | ActiveAbilityChannel.Combat,
            Relation = SkillUseTargetRelation.Hostile, Ready = Ready, AiWeight = Weight,
            Role = control ? BasicSpellRole.Control : BasicSpellRole.Attack
        }, material, recipe);
    }
}
