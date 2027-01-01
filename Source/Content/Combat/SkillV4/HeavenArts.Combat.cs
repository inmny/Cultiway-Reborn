using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Usage;
using UnityEngine;
using M = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using E = Cultiway.Core.ElementComposition.Static;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using G = Cultiway.Core.Skills.Spells.SpellGesture;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>原术各自声明触点和结果。原有的接续、挡面、阵形和分拍继续处理新原术。</summary>
internal static partial class HeavenArts
{
    internal static IEnumerable<(BasicSpellDefinition Spell, string Material, SpellRecipe Recipe)> Supplement()
    {
        var sun = new ElementComposition(pos:1);
        var chaos = new ElementComposition(entropy:1);
        var strip = new EffectRule(K.Damage, Strip, SpellRepeat.OncePerTarget, emits:K.StatusCleared);
        var splinter = ArtFlight.Bind(() => StatusEffects.ArmorBreak);
        var shock = ArtFlight.Bind(() => StatusEffects.Stagger);
        yield return Bolt("split_mail","SplitMail",M.Metal,"iron",G.Press,
            ThreadInk.Flight(ArtTiles.Serration,2,.7f),.53f,.4f,.61f,.36f,.39f,6,10,E.Iron,splinter);
        yield return Bolt("thunder_finger","ThunderFinger",M.Lightning,"fire",G.Bolt,
            ThreadInk.Flight(ArtTiles.Needle,1,1.4f,true),.39f,.18f,.32f,0,.08f,5,13,E.Lightning,shock);
        yield return Field("fulgur_net","FulgurNet",M.Lightning,"fire",
            ThreadInk.Court(ArtTiles.Writ,6,.4f,threads:true),2.4f,4,.33f,.71f,9,4,E.Lightning,
            ArtFlight.Bind(() => StatusEffects.Bound),6,18,3);
        yield return Field("sinkhole","Sinkhole",M.Earth,"earth",
            ThreadInk.Eddy(ArtTiles.Shale,9,-.38f,0,true),2.55f,4,.39f,.49f,9,4,E.Earth,
            new(K.Actor,DrawIn,emits:K.Pulled));
        yield return Field("wind_eye","WindEye",M.Wind,"wood",
            ThreadInk.Eddy(ArtTiles.Breeze,4,4.2f,.68f),2.77f,4,.47f,1,7,2,E.Wind,
            new(K.Actor,Deflect,emits:K.Arrived));
        yield return Field("ice_cell","IceCell",M.Ice,"water",
            ThreadInk.Court(ArtTiles.Glacier,7,1.15f),1.82f,3,.62f,.85f,8,4,E.Ice,
            ArtFlight.Bind(() => StatusEffects.Imprisoned),7,21,4);
        var mirror = ReturnMirrorV4.Frost();
        yield return (new BasicSpellDefinition("v4.cold_mirror","Cultiway.SkillV4.ColdMirror","element_root/water",
            8,ReturnMirrorCast.Registration.Range,0,ActiveAbilityTargetMode.Point)
        {
            Role = BasicSpellRole.Guard, Mobility = ActiveAbilityCastMobility.Mobile,
            AimRule = ReturnMirrorCast.Registration.AimRule
        },M.Ice,mirror);
        yield return Field("caustic","Caustic",M.Poison,"wood",
            ThreadInk.Eddy(ArtTiles.Cyst,6,-1.1f,.18f),1.96f,4,.57f,.83f,8,4,E.Poison,splinter);
        yield return Bolt("grave_wind","GraveWind",M.Yin,"neg",G.Drift,
            ThreadInk.Flight(ArtTiles.EchoRobe,3,.9f),.69f,.49f,.93f,-1.14f,.12f,6,9,E.Neg,
            ArtFlight.Bind(()=>StatusEffects.Slow));
        yield return Bolt("soul_snare","SoulSnare",M.Yin,"neg",G.Lash,
            ThreadInk.Flight(ArtTiles.NightBlade,2,1.12f,true),.56f,.52f,.66f,1.25f,.81f,8,8,E.Neg,
            ArtFlight.Move(-3.23f));
        yield return Bolt("solar_flare","SolarFlare",M.Yang,"pos",G.Thunder,
            ThreadInk.Flight(ArtTiles.SunVane,4,.83f),.72f,.41f,.74f,.27f,1.5f,7,15,sun,
            new(K.Damage,Ignite,SpellRepeat.OncePerTarget,emits:K.StatusApplied));
        yield return Field("exorcise","Exorcise",M.Yang,"pos",
            ThreadInk.Court(ArtTiles.Lamp,4,.65f,spin:.5f),2.51f,2,.47f,1,8,6,sun,strip);
        yield return Bolt("sever","Sever",M.Chaos,"entropy",G.Vortex,
            ThreadInk.Flight(ArtTiles.ShardViolet,3,1.32f,true),.48f,.35f,.54f,-.64f,.32f,7,7,chaos,strip);
        yield return Field("sense","Sense",M.Yang,"pos",
            ThreadInk.Search,3.7f,3,.42f,1,5,0,sun,
            new(K.Actor,Reveal,emits:K.StatusCleared));
        foreach (var art in Invocations()) yield return art;
        foreach (var art in Passages()) yield return art;
        foreach (var art in Labours()) yield return art;
    }

    private static void Strip(SpellEffectContext effect) =>
        SpellOperations.Affect(effect,"guard",0,actor=>CombatStatusEffects.DispelResult(actor,2));

    // 在阵眼周围取径向或切向。实际位置、阻挡与抗性由共用位移结算。
    private static void DrawIn(SpellEffectContext effect) => Drift(effect,false);
    private static void Deflect(SpellEffectContext effect) => Drift(effect,true);
    private static void Drift(SpellEffectContext effect, bool tangent)
    {
        var cast = (WorldSpellCast)effect.World;
        Vector2 delta = effect.Part.Step.Origin - effect.Result.Point;
        if (delta.sqrMagnitude < .01f) return;
        var axis = tangent ? Vector2.Perpendicular(delta) : delta;
        SpellOperations.Slide(effect,new(cast,effect.Result.Target),axis.normalized,
            tangent ? 1.48f : Mathf.Min(delta.magnitude,1.26f),.29f,.09f,.28f,pull:!tangent);
    }
}
