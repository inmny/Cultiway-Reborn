using System;
using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using A = Cultiway.Core.Visuals.ActorActions.ActorActionId;
using E = Cultiway.Core.ElementComposition.Static;
using G = Cultiway.Core.Skills.Spells.SpellGesture;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using M = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using I = Cultiway.Content.Visuals.PixelFx.RiteInk;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class ImmortalArts
{
    /// <summary>四门旁支共用主卷的飞行、落阵、身法与护持。只有同一路交付接出的阵才共用收据。</summary>
    internal static IEnumerable<(BasicSpellDefinition Spell,string Material,SpellRecipe Recipe)> Forbidden()
    {
        School Blood(string share=null) => new(new ArtRoot(PracticeLine.Blood,ArtRoot.Blood,
            PracticeShares.CanReform,scroll:true,share:share),M.Yin,"neg",E.Neg);
        School Shade(string share=null, bool hold=false) => new(new ArtRoot(PracticeLine.Echo,
            hold ? AwaitVessel : PayVessel,a=>Pledges.Occupied(a)>0,scroll:true,share:share),M.Yin,"neg",E.Neg);
        School Raised(bool brood,string share=null,ArtOffering offer=null,bool land=false,Func<ActorExtend,Vector2,bool> at=null) =>
            new(new ArtRoot(brood?PracticeLine.Nest:PracticeLine.Ossuary,
                offer ?? ((owner,spend)=>Sustain(owner,brood,spend)),
                owner=>HasTeaching(owner,brood),scroll:true,land:land,share:share,at:at),
                brood?M.Poison:M.Earth,brood?"wood":"earth",brood?E.Poison:E.Earth);
        var stagger=ArtFlight.Bind(()=>StatusEffects.Stagger);
        var fetter=ArtFlight.Bind(()=>StatusEffects.Bound);
        var poison=new EffectRule(K.Damage,HeavenArts.Poison,SpellRepeat.OncePerTarget,emits:K.StatusApplied);
        var sicken=ArtFlight.Bind(()=>StatusEffects.Weaken);
        var blood=Blood();
        yield return Blood("v4.blood_river").Edge("blood_arrow",A.Shoot,G.Needle,Brushwork.Barb,.48f,.31f,.83f,.87f,.17f,5,13,
            new(K.Damage,ArtFlight.Feed,emits:K.Healed));
        yield return Blood("v4.blood_river").Ground("lotus_host",Brushwork.RootedBloom,2.43f,4,.54f,.64f,8,5,
            new(K.Damage,Leech,SpellRepeat.OncePerFormationTarget,emits:K.Healed|K.ResourceRestored));
        yield return blood.Edge("blood_edge",A.Slash,G.Blade,I.Sickle,.67f,.41f,.62f,-.81f,.17f,6,14,
            ArtFlight.Bind(()=>StatusEffects.ArmorBreak),true,1.34f);
        yield return blood.Guard("blood_vest",ArtTiles.BloodPetal,Shroud,Unarmoured);
        yield return blood.Require(HeavenArts.Step("blood_escape","blood_escape",M.Yin,"neg",.11f,.21f,2.2f,
            I.Artery,new EffectRule(K.Arrived,Hide,emits:K.StatusApplied)));
        yield return blood.Edge("draw_blood",A.Pull,G.Lash,I.Thread,.4f,.42f,.71f,-.54f,.21f,6,17,
            new(K.Damage,Leech,SpellRepeat.OncePerFormationTarget,emits:K.Healed|K.ResourceRestored));
        yield return blood.Guard("kindle_blood",ArtTiles.RedPearl,Enrage,
            a=>ThunderMightCast.CanStart(a) && a.getHealthRatio()>.3f,result:K.ResourceDrained|K.StatusApplied);

        var soul=Shade();
        yield return soul.Edge("shade_arrow",A.Cast,G.Needle,I.Wisp,.53f,.47f,.83f,-1.19f,.64f,6,13,
            ArtFlight.Bind(()=>StatusEffects.Silence));
        yield return With(Shade("v4.shade_arrow").Ground("nether_gate",I.Gate,2.25f,3,.61f,1,9,5,sicken),
            new(K.Released,OpenGate,SpellRepeat.OncePerCast,emits:K.Arrived));
        yield return soul.Edge("soul_claw",A.Pull,G.Lash,I.Claw,.73f,.55f,.66f,.49f,.29f,7,9,ArtFlight.Move(-2.8f));
        yield return soul.Edge("soul_rope",A.Cast,G.Lash,I.Chain,.45f,.34f,.84f,.94f,.15f,6,9,fetter,true);
        yield return Shade("v4.soul_rope").Ground("soul_lamp",I.Lamps,3.1f,3,.69f,.67f,6,4,
            new(K.Actor,HeavenArts.Reveal,SpellRepeat.OncePerTarget,emits:K.StatusCleared));
        yield return Shade(hold:true).Edge("borrow_soul",A.Cast,G.Orb,I.Lantern,.43f,.54f,.88f,.36f,.43f,5,4,
            new(K.Actor,Borrow,SpellRepeat.OncePerCast));
        yield return With(Shade(hold:true).Ground("hungry_host",I.Procession,2.07f,3,.62f,.84f,10,3,
            ArtFlight.Bind(()=>StatusEffects.Daze)),new(K.Released,Host,SpellRepeat.OncePerCast,emits:K.Arrived));

        var bone=Raised(false);
        yield return bone.Edge("bone_lance",A.Thrust,G.Needle,I.Spear,.48f,.46f,.72f,.18f,.38f,6,18,
            ArtFlight.Bind(()=>StatusEffects.ArmorBreak));
        yield return Raised(false,"v4.bone_lance").Ground("grave_fog",I.Fortress,2.16f,4,.56f,.72f,9,5,poison,4);
        yield return bone.Edge("grave_hand",A.PalmPush,G.Strike,I.Claw,.78f,.45f,.59f,-.32f,.24f,6,13,stagger);
        yield return bone.Guard("bone_vest",ArtTiles.Ivory,Fortify,Unarmoured);
        yield return bone.Edge("corpse_order",A.Shoot,G.Seal,I.Verdict,.44f,.29f,.69f,-.51f,.21f,5,5,
            new(K.Actor,Command,SpellRepeat.OncePerCast,emits:K.StatusApplied));
        yield return Raised(false,offer:Mendable).Guard("stitch_dead",ArtTiles.Barb,
            e=>Nurse(e,false),a=>true,result:K.Healed);
        yield return Burst(Raised(false,offer:Detonate,land:true,at:AtShell));
        yield return Incubation(Raised(false,offer:(a,_)=>Batch(a,false),land:true),"raise_dead",false);

        var brood=Raised(true);
        yield return brood.Edge("gu_flight",A.Throw,G.Drift,I.Wasp,.5f,.34f,1.13f,1.54f,.48f,5,8,poison);
        yield return Raised(true,"v4.gu_flight").Ground("gu_cloud",I.Swarm,3.04f,4,.47f,.79f,8,4,Drain);
        yield return brood.Edge("spirit_gu",A.Cast,G.Orb,I.Borer,.41f,.39f,.78f,-1.33f,.39f,6,7,Drain);
        yield return brood.Edge("charm_gu",A.Throw,G.Veil,I.Moth,.54f,.52f,.99f,.83f,.28f,7,6,
            ArtFlight.Bind(()=>StatusEffects.Daze));
        yield return Raised(true,offer:Transferable).Guard("life_gu",ArtTiles.RedPearl,
            e=>Nurse(e,true),a=>true,result:K.Healed|K.ResourceDrained);
        yield return brood.Guard("gu_vest",ArtTiles.Cyst,Brace,Unarmoured);
        yield return Incubation(Raised(true,offer:(a,_)=>Batch(a,true),land:true),"feed_gu",true);
        yield return brood.Ground("hive_call",I.Hive,2.21f,3,.48f,.52f,7,5,
            new(K.Actor,DrawToCentre,SpellRepeat.OncePerTarget,emits:K.Pulled));
    }

    /// <summary>将附加作用挂到确切的一拍，词条和接续可以继续读到原有结果。</summary>
    private static (BasicSpellDefinition,string,SpellRecipe) With((BasicSpellDefinition,string,SpellRecipe) entry,EffectRule extra)
    {
        var rules=new List<EffectRule>(entry.Item3.Effects){extra};
        entry.Item3.Effects=rules;
        return entry;
    }

    /// <summary>尸爆只能由玩家指向当前尸仆脚下，旁人和同批原料不代付。</summary>
    private static (BasicSpellDefinition,string,SpellRecipe) Burst(School school)
    {
        var entry=school.Ground("corpse_burst",I.Rupture,2.6f,2,.31f,.73f,7,32,ArtFlight.Move(2.42f));
        entry.Item1.Channel=ActiveAbilityChannel.World;
        entry.Item1.AiWeight=static (_,_)=>0;
        entry.Item1.Relation=Core.Skills.Usage.SkillUseTargetRelation.WorldTile;
        entry.Item1.AimRule=(a,t)=>AtShell(a.GetExtend(),t.Position);
        entry.Item3.SingleActivation=true;
        return entry;
    }

    /// <summary>催成一份原料。未绑到新生者时原批次仍在。</summary>
    private static (BasicSpellDefinition,string,SpellRecipe) Incubation(School school,string key,bool brood)
    {
        var entry=school.Guard(key,brood?ArtTiles.Cyst:ArtTiles.Ivory,
            e=>Raise(e,brood),a=>true,result:K.Arrived,cost:5+PracticeShares.BirthSupply);
        entry.Item1.Channel=ActiveAbilityChannel.World;
        entry.Item1.AiWeight=static (_,_)=>0;
        entry.Item1.PayOnEffect=true;
        return entry;
    }
}
