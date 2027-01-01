using Cultiway.Content.YaoBeasts;
using System.Linq;
using Friflo.Engine.ECS;
using Cultiway.Content.Crafting;
using Cultiway.Content.Behaviours;
using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Utils;
using System;
using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Usage;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;
using A = Cultiway.Core.Visuals.ActorActions.ActorActionId;
using E = Cultiway.Core.ElementComposition.Static;
using G = Cultiway.Core.Skills.Spells.SpellGesture;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using M = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using I = Cultiway.Content.Visuals.PixelFx.SectInk;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;
using R = Cultiway.Core.Skills.Spells.SpellRepeat;
using Art = System.ValueTuple<Cultiway.Content.Combat.BasicSpells.BasicSpellDefinition,string,Cultiway.Core.Skills.Spells.SpellRecipe>;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class ImmortalArts
{
    private sealed partial class School
    {
        /// <summary>借用既有镜面、降雨、魅惑等完整作用，保留原瞄准和结束规则，供力随本卷。</summary>
        internal Art Adapt(string key,BasicSpellDefinition source,SpellRecipe shape,int price,BasicSpellRole? role=null)
        {
            var skill=new BasicSpellDefinition("v4."+key,"Cultiway.SkillV4."+key,"element_root/"+icon,price,
                source.Range,source.Radius,source.TargetMode)
            {
                Channel=source.Channel,Relation=source.Relation,Role=role??source.Role,
                Mobility=source.Mobility,Ready=source.Ready,AiWeight=source.AiWeight,
                PrepareTarget=source.PrepareTarget,PrepareWithAim=source.PrepareWithAim,
                MinimumTargetLift=source.MinimumTargetLift,
                AimRule=source.AimRule,AlsoCheckDefaultAim=source.AlsoCheckDefaultAim,PayOnEffect=source.PayOnEffect
            };
            return Require((skill,material,shape.Copy()));
        }

        /// <summary>收脚那一刻才取对手的当前位置。途中被截断、躲远或隔墙都不触发落地伤害。</summary>
        internal Art Pounce(string key,InkPattern ink,float seconds,float height,float reach,int damage,EffectRule effect)
        {
            var art=Travel(key,ink,seconds,height,
                new(K.Arrived,e=>
                {
                    var cast=(WorldSpellCast)e.World;
                    if(!cast.Supported(e.Part.Recipe))return;
                    Vector2 at=e.Result.Point;
                    foreach(var opponent in cast.Opponents(at,reach,e.Part.Step.TargetId))
                    {
                        Vector2 gap=(Vector2)opponent.Foot-at;
                        if(gap.sqrMagnitude>reach*reach||!cast.Allows(opponent.Foot,e.Part.Step.FollowPermission)||
                           !GroundCoverageV4.Clear(cast,at,opponent.Foot,direct:true))continue;
                        e.Emit(new(K.Actor,opponent.Foot,opponent.Id,direction:gap.normalized,
                            subject:SpellSubject.Actor,recipientFoot:opponent.Foot));
                    }
                },R.OncePerCast,emits:K.Actor),WorldSpellEffects.Damage(damage,element,true),effect);
            return art;
        }
    }

    private static IEnumerable<Art> Bestiary()
    {
        School Limb(YaoAspect aspect,string varnish,string icon,ElementComposition element,bool shed=false) =>
            new(new ArtRoot(PracticeLine.None,(p,pay)=>aspect.Draw(p,pay,shed),aspect.Known,
                source:ArtSource.Yao,scroll:true){Attached=shed?null:aspect.Present},varnish,icon,element);
        var claws=Limb(YaoAspect.Claws,M.Metal,"iron",E.Iron);
        var teeth=Limb(YaoAspect.Fangs,M.Yin,"neg",E.Neg);
        var wings=Limb(YaoAspect.Wings,M.Wind,"wood",E.Wood);
        var scales=Limb(YaoAspect.Scales,M.Metal,"iron",E.IronEarth);
        var tail=Limb(YaoAspect.Tail,M.Wood,"wood",E.Wood);
        var horn=Limb(YaoAspect.Horns,M.Lightning,"fire",E.Lightning);
        var rain=Limb(YaoAspect.Flood,M.Water,"water",E.Water);
        var frost=Limb(YaoAspect.Fox,M.Yin,"neg",E.Neg);
        var sun=Limb(YaoAspect.Crow,M.Fire,"fire",E.Fire);
        var flame=ArtFlight.Bind(()=>StatusEffects.Burn);

        yield return claws.Edge("claw_gale",A.Slash,G.Blade,I.Talon,.56f,.33f,.63f,-.71f,.14f,4,12,Stagger);
        yield return claws.Edge("tear_hide",A.FoldedElbow,G.Strike,I.ClawTrace,.58f,.3f,.51f,.67f,.13f,4,14,Weak);
        yield return claws.Pounce("wild_pounce",I.Talon,.51f,1.43f,1.93f,16,ArtFlight.Move(1.74f));
        yield return claws.Edge("grasp_claw",A.Pull,G.Lash,I.Talon,.63f,.4f,.77f,-.92f,.17f,6,8,ArtFlight.Move(-2.12f));
        yield return claws.Edge("back_rake",A.LowSweep,G.ArcSplash,I.ClawTrace,.72f,.46f,.57f,1.71f,.1f,6,12,SplitBank);
        yield return claws.Guard("hone_claw",T.Paw,Rally,ThunderMightCast.CanStart);
        yield return claws.Edge("blood_track",A.Cast,G.Drift,I.Scent,.39f,.38f,1.15f,-1.33f,.16f,4,7,Expose);
        yield return claws.Ground("rend_heavens",I.SkyTalons,3.18f,4,.67f,.73f,9,7,Bind);

        yield return teeth.Edge("bite_deep",A.Thrust,G.Strike,I.Bite,.58f,.39f,.62f,.52f,.21f,5,13,LifeReturn);
        yield return teeth.Edge("throat_lock",A.FoldedElbow,G.Strike,I.Bite,.51f,.52f,.55f,-.58f,.31f,6,11,Mute);
        yield return With(teeth.Edge("engulf",A.Pull,G.Vortex,I.Swallow,.78f,.61f,.97f,.31f,.15f,8,22,LifeReturn),
            new(K.Damage,ClaimMeal,R.OncePerTarget));
        yield return teeth.Edge("jaw_crush",A.Heavy,G.Press,I.Bite,.67f,.67f,.64f,-.32f,.72f,7,17,Stagger);
        yield return teeth.Edge("show_teeth",A.Recoil,G.ArcSplash,I.Tusks,.79f,.33f,.78f,-.47f,.38f,5,9,
            ArtFlight.Move(1.62f),true,1.36f);
        yield return teeth.Edge("scent_blood",A.Channel,G.Drift,I.Scent,.48f,.33f,.93f,.89f,.29f,4,9,Expose);
        yield return teeth.Wall("tusk_guard",I.ToothWall,.29f,2.93f,20);
        yield return teeth.Ground("mountain_maw",I.BigJaw,3.28f,5,.61f,.51f,10,6,Centre);

        yield return wings.Edge("plume_edge",A.Throw,G.Blade,I.Quill,.48f,.27f,.82f,1.14f,.39f,4,10,Delay);
        yield return wings.Edge("wing_beat",A.PalmPush,G.ArcSplash,I.WingBeat,.8f,.41f,.73f,.46f,.49f,5,8,
            ArtFlight.Move(2.53f),true,1.86f);
        yield return wings.Pounce("stoop",I.WingBeat,.89f,2.53f,2.24f,14,ArtFlight.Move(1.99f));
        yield return wings.Guard("wing_shield",T.Pinion,Fortify,Unarmoured);
        yield return wings.Edge("cyclone_cut",A.Slash,G.Blade,I.Quill,.56f,.43f,.74f,-1.27f,.42f,6,13,SplitBank);
        yield return wings.Edge("wing_talon",A.Leap,G.Falling,I.Talon,.64f,.51f,.87f,.18f,2.18f,6,16,Stagger);
        yield return wings.Screen("return_feather",I.Quill,5,173,1.5f,7,Delay);
        yield return wings.Ground("wing_storm",I.GreatWings,3.61f,5,.71f,1.08f,10,5,ArtFlight.Move(2.3f));

        yield return scales.Edge("flying_scale",A.Throw,G.Blade,I.ScaleRay,.54f,.37f,.77f,1.07f,.29f,5,11,Stagger);
        yield return scales.Guard("harden",T.Plate,Brace,Unarmoured);
        yield return scales.Adapt("rebound_scale",ReturnMirrorCast.Registration,ReturnMirrorV4.Recipe.Copy(),6,BasicSpellRole.Guard);
        yield return Deliberate(Limb(YaoAspect.Scales,M.Metal,"iron",E.Iron,true)
            .Guard("shed_scale",T.Plate,Purge,Afflicted,result:K.StatusCleared));
        yield return scales.Wall("scale_screen",I.ScaleCurtain,.38f,3.37f,29);
        yield return scales.Edge("quill",A.Thrust,G.Needle,I.ScaleRay,.43f,.29f,.66f,-.39f,.13f,4,10,Weak);
        yield return scales.Edge("reverse_scale",A.Recoil,G.Lash,I.ScaleRidge,.68f,.52f,.71f,.67f,.16f,7,15,ArtFlight.Move(1.99f));
        yield return scales.Network("dragon_wall",I.ScaleKeep,3.2f,.91f,.86f,5,Weak,35);

        yield return tail.Edge("tail_sweep",A.LowSweep,G.Lash,I.WhipTail,.64f,.33f,.76f,1.13f,.13f,4,11,SplitBank);
        yield return tail.Edge("constrict",A.Pull,G.Vortex,I.WhipTail,.63f,.47f,.87f,-1.43f,.21f,6,11,Bind);
        yield return Deliberate(Limb(YaoAspect.Tail,M.Wood,"wood",E.Wood,true).Guard("cast_tail",T.TailFin,
            e=>{Purge(e);Hide(e);},a=>!CombatStatusEffects.HasStatus(a,StatusEffects.Concealed),
            result:K.StatusApplied|K.StatusCleared));
        yield return tail.Edge("twine_tail",A.Cast,G.Drift,I.WhipTail,.57f,.4f,.97f,1.66f,.21f,6,8,Bind,true,1.17f);
        yield return tail.Edge("drag_tail",A.Pull,G.Lash,I.TailHook,.57f,.39f,.74f,-1.21f,.43f,5,11,ArtFlight.Move(-2.17f));
        yield return tail.Guard("tail_brush",T.TailFin,Shroud,Unarmoured,true);
        yield return tail.Edge("tail_sting",A.Thrust,G.Needle,I.TailHook,.44f,.38f,.62f,.58f,.19f,4,9,
            ArtFlight.Bind(()=>StatusEffects.Poison));
        yield return tail.Ground("coiling_hill",I.GreatCoil,3.53f,6,.52f,.47f,10,6,Centre);

        yield return horn.Edge("horn_bolt",A.Thrust,G.Thunder,I.HornArc,.51f,.37f,.71f,-.57f,.39f,5,13,Stagger);
        yield return horn.Pounce("butt",I.HornArc,.46f,.36f,1.86f,15,ArtFlight.Move(2.6f));
        yield return With(horn.Edge("gore_screen",A.SpearBreach,G.Strike,I.Skewer,.68f,.71f,.5f,-.26f,.07f,8,24,Weak),
            new(K.Damage,Dispute,R.OncePerCast,emits:K.ObjectContact));
        yield return horn.Edge("lift_horn",A.RisingKnee,G.Lift,I.HornArc,.57f,.45f,.62f,.84f,.43f,5,12,
            new(K.Actor,e=>SpellOperations.Lift(e,1.42f,.63f),R.OncePerTarget,emits:K.Arrived));
        yield return horn.Travel("rush_horn",I.Skewer,.57f,.28f,Landing);
        yield return horn.Edge("horn_hook",A.LowSweep,G.Lash,I.Skewer,.58f,.4f,.84f,1.23f,.37f,5,10,SplitBank);
        yield return horn.Guard("hold_ground",T.Antler,Fortify,Unarmoured);
        yield return horn.Ground("sky_horn",I.HornRange,3.33f,4,.79f,.87f,9,8,ArtFlight.Move(2.34f));

        yield return rain.Edge("dragon_water",A.Cast,G.Bolt,I.WavePearl,.63f,.4f,.87f,.57f,.31f,5,12,ArtFlight.Move(1.66f));
        yield return rain.Edge("call_wind",A.PalmPush,G.Lash,I.CloudFin,.62f,.37f,.91f,-1.18f,.52f,5,10,SplitBank);
        yield return rain.Adapt("call_rain",HealingRainCast.Registration,HealingRainV4.Recipe,6);
        yield return rain.Cross("cloud_step",I.CloudFin,8,.89f,1.19f,Landing);
        yield return rain.Edge("tide_pearl",A.Channel,G.Orb,I.WavePearl,.54f,.44f,1.06f,1.42f,.84f,6,13,Delay);
        yield return rain.Edge("seize_stream",A.Pull,G.Vortex,I.CloudFin,.61f,.48f,.92f,.23f,.14f,6,10,ArtFlight.Move(-2.28f));
        yield return rain.Ground("drake_descent",I.FloodDragon,3.19f,6,.56f,.86f,10,6,SplitBank);

        yield return frost.Edge("foxfire",A.Channel,G.Orb,I.FoxEmber,.51f,.38f,.96f,-1.09f,.64f,5,10,flame);
        yield return frost.Adapt("fox_charm",StoneAndCharmV4.CharmDefinition,StoneAndCharmV4.CharmRecipe,8);
        yield return frost.Double("fox_image",I.FoxEmber);
        yield return frost.Travel("moon_escape",I.MoonTail,.61f,.67f,new EffectRule(K.Arrived,Hide,emits:K.StatusApplied));
        yield return frost.Edge("moon_shard",A.Throw,G.Blade,I.MoonTail,.54f,.33f,.77f,.87f,.61f,5,13,Delay);
        yield return frost.Edge("dream_dust",A.Cast,G.Drift,I.FoxEmber,.65f,.46f,1.13f,1.5f,.47f,6,9,Daze);
        yield return frost.Guard("veil_fox",T.MoonEar,Hide,a=>!CombatStatusEffects.HasStatus(a,StatusEffects.Concealed));
        yield return frost.Ground("nine_tails",I.MoonCourt,3.18f,5,.68f,.87f,10,6,Daze);

        yield return sun.Edge("sun_fire",A.Cast,G.Orb,I.SunFeather,.59f,.36f,.77f,.67f,.75f,5,12,flame);
        yield return sun.Cross("rainbow_pass",I.Rainbow,8,.63f,1.01f,Landing);
        yield return sun.Guard("scorch_plume",T.SunPinion,Enrage,ThunderMightCast.CanStart,result:K.StatusApplied|K.ResourceDrained);
        yield return sun.Guard("eat_sun",T.SunVane,DevourLight,Thirst,result:K.ResourceRestored,cost:0);
        yield return sun.Edge("dawn_call",A.Channel,G.Thunder,I.Rainbow,.68f,.37f,.72f,.97f,.83f,5,9,Expose,true,1.24f);
        yield return sun.Edge("solar_dart",A.Throw,G.Needle,I.SunFeather,.46f,.34f,.58f,-.41f,.29f,5,12,Stagger);
        yield return sun.Edge("gold_claw",A.Leap,G.Falling,I.GoldTalon,.63f,.49f,.83f,.43f,1.89f,6,15,ArtFlight.Move(-1.62f));
        yield return sun.Ground("solar_crow",I.DawnBird,3.31f,5,.64f,1.08f,10,6,flame);
    }

    private static void ClaimMeal(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        if(cast.Local==null&&cast.PresentAuthor is { } eater&&World.world.units.get(e.Result.Target) is { } prey)
            YaoDigestionService.TryClaimKillDirectly(eater.GetExtend(),prey);
    }

    private static bool Thirst(Actor actor) => actor.TryGetExtend(out var owner) && owner.HasCultisys<Yao>() &&
        OpportunityWorld.Station(actor,out var land,out _) && !IsNight(land.Time) &&
        owner.GetCultisys<Yao>().yao_power+1<YaoResourceService.ResolveMaximum(owner);

    private static void DevourLight(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if(cast.PresentAuthor is not { } actor||!Thirst(actor))return;
        var owner=actor.GetExtend();
        float get=YaoResourceService.Gain(owner,ref owner.GetCultisys<Yao>(),12);
        if(get>0)effect.Emit(new(K.ResourceRestored,cast.Foot,cast.LocalCaster?.Id??actor.id,get));
    }
}
