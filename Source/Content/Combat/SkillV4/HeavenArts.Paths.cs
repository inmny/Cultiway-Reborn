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
internal static partial class HeavenArts
{
    private static IEnumerable<(BasicSpellDefinition,string,SpellRecipe)> Passages()
    {
        yield return Step("wood_pass","WoodPass",M.Wood,"wood",.27f,.46f,1.4f,
            ThreadInk.Court(ArtTiles.FleckLeaf,6,.49f,3),
            new EffectRule(K.Arrived, effect =>
            {
                var target = new SpellOperations.Recipient((WorldSpellCast)effect.World,effect.Result.Target);
                target.Restore(effect,Mathf.Min(9,effect.Result.Amount*1.6f),effect.Result.Point);
            },emits:K.Healed));
        yield return Step("earth_pass","EarthPass",M.Earth,"earth",.4f,.38f,1.05f,
            ThreadInk.Court(ArtTiles.Shale,5,.19f,inward:true),
            new EffectRule(K.Arrived, effect=>SpellOperations.Affect(effect,"guard",2,
                actor=>BarkShelterCast.ApplyGuard(actor,actor,10)),emits:K.StatusApplied));
        yield return Step("fire_pass","FirePass",M.Fire,"fire",.18f,.32f,2.25f,
            ThreadInk.Flight(ArtTiles.Fire,4,1.2f),Wake(1.69f,Ignite));
        yield return Step("storm_pass","StormPass",M.Lightning,"fire",.29f,.15f,1.82f,
            ThreadInk.Flight(ArtTiles.Writ,2,1.35f,true),Wake(1.97f,effect=>
                SpellOperations.Affect(effect,"stagger",.63f,actor=>CombatStatusEffects.ApplyStatusResult(
                    actor,StatusEffects.Stagger,.63f,((WorldSpellCast)effect.World).PresentAuthor))));
        yield return (new BasicSpellDefinition("v4.ride_gale","Cultiway.SkillV4.RideGale","element_root/wood",6,
            StoneHopCast.Range,0,ActiveAbilityTargetMode.Point) { AimRule = StoneHopCast.Registration.AimRule },
            M.Wind,FootJumpV4.Soar(ThreadInk.Court(ArtTiles.Breeze,4,.16f,-3.6f),SpellSkin.For(M.Wind).Color));
    }

    internal static (BasicSpellDefinition,string,SpellRecipe) Step(string id,string name,string material,string icon,
        float load,float duration,float power,InkPattern ink,params EffectRule[] landing)
    {
        var recipe = GroundStepV4.Passage(load,duration,power,ink,SpellSkin.For(material).Color,landing);
        var spell = new BasicSpellDefinition("v4."+id,"Cultiway.SkillV4."+name,"element_root/"+icon,6,
            WindStepCast.Range,0,ActiveAbilityTargetMode.Point)
        {
            AimRule = (actor,order)=>WindStepCast.CanReach(actor,order,"v4."+id)
        };
        return (spell,material,recipe);
    }

    internal static EffectRule[] Wake(float reach,Action<SpellEffectContext> contact,K outcome=K.StatusApplied) =>
        [new(K.Arrived,effect=>
        {
            var cast = (WorldSpellCast)effect.World;
            Vector2 point = effect.Result.Point;
            foreach (var enemy in cast.Opponents(point,reach))
                if (cast.Allows(enemy.Foot) && GroundCoverageV4.Clear(cast,point,enemy.Foot,direct:true))
                    effect.Emit(new(K.Actor,enemy.Foot,enemy.Id,subject:SpellSubject.Actor));
        },emits:K.Actor),new(K.Actor,contact,SpellRepeat.OncePerTarget,emits:outcome)];
}
