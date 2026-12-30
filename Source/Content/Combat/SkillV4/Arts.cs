using System;
using System.Collections.Generic;
using Cultiway.Content.Artifacts;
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

/// <summary>依托来自本人的术。形状、时序、命中后的作用与画法独立选取。</summary>
internal sealed partial class ArtField(ArtRoot root, InkPattern paint, Pigment color, float radius,
    float damage, ElementComposition element, ArtField.Path path = ArtField.Path.Site, int beats = 1,
    float displacement = 0, Func<Cultiway.Core.Libraries.StatusEffectAsset> status = null, bool feed = false,
    Func<ActorAsset> creature = null, FieldOperation work = null) : SpellShape, IInkBody
{
    /// <summary>定点、逐拍缩圈、直行波锋、留下尾流、向外扩张的弧面。</summary>
    internal enum Path { Site, Enclose, Front, Stream, Fan }
    /// <summary>每一部成品保留原术的修行条件。</summary>
    internal readonly ArtRoot Root = root;

    /// <summary>全目录按原有登记顺序提供，学过的原术和创法仍用旧编号。</summary>
    internal static IEnumerable<(BasicSpellDefinition Spell, string Material, SpellRecipe Recipe)> Offerings()
    {
        yield return new ArtField(new(PracticeLine.Sword, ArtRoot.Blades, a => ArtRoot.Blades(a, false) > 0),
            ArtInk.Edge, Pigment.Glass, .92f, 24, Power.Iron, Path.Front)
            .Entry("flying_blade", "BladeCall", Ink.Metal, "iron", 6, SpellGesture.Blade);
        yield return new ArtField(new(PracticeLine.Blood, ArtRoot.Blood, PracticeShares.CanReform),
            ArtInk.Tide, new("#451735", "#74132f", "#bf163b", "#ff5345", "#ffdf99", "#ff8864"),
            1.18f, 7, Power.Neg, Path.Stream, 3, feed: true)
            .Entry("blood_river", "CrimsonRiver", Ink.Yin, "neg", 7, SpellGesture.Lash);
        yield return new ArtField(new(PracticeLine.Echo, ArtRoot.Echo, a => Pledges.Occupied(a) > 0),
            ArtInk.Wraith, Pigment.Spirit, 1.64f, 17, Power.Neg, displacement: -1.4f, status: () => StatusEffects.Daze)
            .Entry("call_echo", "GhostGate", Ink.Yin, "neg", 5, SpellGesture.Vortex);
        yield return new ArtField(ArtRoot.Course(PracticeLine.Strings, () => CultivateMethods.PineChord, ArtRoot.Chord),
            ArtInk.Strings, Pigment.Arc, 1.7f, 8, Power.Water, Path.Front, 3)
            .Entry("plucked_string", "StringSong", Ink.Water, "water", 5, SpellGesture.Barrage);
        yield return new ArtField(ArtRoot.Course(PracticeLine.Stones, () => CultivateMethods.Endgame),
            ArtInk.Stones, Pigment.Bronze, 2, 4, Power.Earth, Path.Enclose, 4, status: () => StatusEffects.Slow)
            .Entry("play_stone", "ClosingNet", Ink.Earth, "earth", 6, SpellGesture.Seal);
        yield return new ArtField(ArtRoot.Course(PracticeLine.Landscape, () => CultivateMethods.PaintedHills, ArtRoot.Ink),
            ArtInk.Scroll, new("#211f32", "#484258", "#8f8592", "#e7c699", "#fff4ce", "#ef5937"),
            1.22f, 10, Power.Wood, creature: () => Actors.Tiger)
            .Entry("brush_tiger", "InkTiger", Ink.Wood, "wood", 8, SpellGesture.Summon);
        yield return new ArtField(ArtRoot.Course(PracticeLine.Elixir, () => CultivateMethods.Furnace),
            ArtInk.Kiln, Pigment.Flame, 1.45f, 8, Power.Fire, beats: 3, work: WorkSpells.All[DeviceWork.Heat])
            .Entry("elixir_flame", "ElixirFlame", Ink.Fire, "fire", 5, SpellGesture.Pillar);
        yield return new ArtField(new(PracticeLine.None,
                (a, _) => ArtRoot.Dragon(a) && a.GetCultisys<Yao>().BodyStability >= 25 ? 1 : 0, ArtRoot.Dragon, true),
            ArtInk.Roar, Pigment.Jade, 2.12f, 20, Power.Water, Path.Fan, displacement: 2.25f)
            .Entry("dragon_cry", "DragonVoice", Ink.Water, "water", 7, SpellGesture.Thunder);
    }

    /// <summary>每次只开放一个本体。分拍属于本术，不借阵位复制一份寄念或一笔墨。</summary>
    private (BasicSpellDefinition, string, SpellRecipe) Entry(string key, string label, string material,
        string icon, float cost, SpellGesture gesture)
    {
        Kind hit = Kind.Damage | Kind.Blocked;
        if (status != null) hit |= Kind.StatusApplied;
        if (displacement != 0) hit |= displacement < 0 ? Kind.Pulled : Kind.Arrived;
        Kind contact = Kind.Actor;
        if (creature != null) contact |= Kind.Arrived;
        if (work != null) contact |= work.Results;
        return (new BasicSpellDefinition("v4." + key, "Cultiway.SkillV4." + label, "element_root/" + icon, cost, 12, radius)
        {
            Channel = ActiveAbilityChannel.World | ActiveAbilityChannel.Combat,
            Relation = SkillUseTargetRelation.Hostile,
            Ready = actor => Root.Ready(actor) && (creature == null || actor.kingdom != null && SummonAndPortalV4.Free(actor)),
            AiWeight = Weight,
            Role = status != null ? BasicSpellRole.Control : BasicSpellRole.Attack
        }, material, new SpellRecipe(this)
        {
            SingleActivation = true,
            Gesture = gesture,
            Origin = SpellOrigins.AtSource,
            Windup = .44f,
            Duration = Lifetime,
            PulseInterval = Tick,
            Effects = [new(Kind.Released | Kind.Pulse, Advance, emits:contact), new(Kind.Actor, Strike, emits:hit),
                new(Kind.Damage, Receive)]
        });
    }

    /// <summary>在场敌情与库存影响出手意愿，濒临重塑时留血。只读已知对手。</summary>
    private int Weight(Actor actor, BaseSimObject target)
    {
        if (target == null || !Root.Ready(actor)) return 0;
        if (feed && PracticeShares.Read(actor.GetExtend()) is { Essence: >= 12 and < 14 } &&
            actor.getHealth() < actor.getMaxHealth() * .4f) return 0;
        float gap = (actor.current_position - target.current_position).magnitude;
        int crowded = Mathf.Min(4, actor._aggression_targets.Count);
        return 19 + (path is Path.Stream or Path.Enclose ? crowded * 4 : 0) +
            (displacement > 0 && gap < 4 || displacement < 0 && gap > 5 ? 14 : 0) +
            (path == Path.Front && gap > 4 ? 8 : 0);
    }
}
