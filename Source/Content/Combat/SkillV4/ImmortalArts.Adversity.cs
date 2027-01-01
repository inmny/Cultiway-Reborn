using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using A = Cultiway.Core.Visuals.ActorActions.ActorActionId;
using E = Cultiway.Core.ElementComposition.Static;
using G = Cultiway.Core.Skills.Spells.SpellGesture;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using M = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using I = Cultiway.Content.Visuals.PixelFx.RiteInk;
using R = Cultiway.Core.Skills.Spells.SpellRepeat;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class ImmortalArts
{
    /// <summary>锋、口、音、印共用离手与接续。承载资格取实际运转的篇章，余量由本人承担。</summary>
    internal static IEnumerable<(BasicSpellDefinition Spell,string Material,SpellRecipe Recipe)> Adversity()
    {
        bool Guard(ActorExtend a)=>ManualTraining.TryFlow(a,out _,out var f)&&f.CanGuard;
        bool Digest(ActorExtend a)=>PracticeShares.Claimant(a)?.Clause is {Use:PracticeUse.Digest};
        bool Dream(ActorExtend a)=>ManualTraining.TryFlow(a,out _,out var f)&&f.Allows(PledgeRight.Tithe);
        bool Fate(ActorExtend a)=>ManualTraining.TryFlow(a,out _,out var f)&&f.Allows(PledgeRight.Assure);
        School Branch(PracticeLine line,Func<ActorExtend,bool> has,ArtOffering cost,string material,string icon,
            ElementComposition element,string share=null) =>
            new(new ArtRoot(line,(a,pay)=>Cultiway.Const.GeneralSettings.EnableCultibookSystems && has(a)?cost(a,pay):0,has,scroll:true,share:share),material,icon,element);
        School War(string share=null,ArtOffering cost=null)=>Branch(PracticeLine.Battle,Guard,cost??DrawGuard,M.Metal,"iron",E.IronFire,share);
        School Maw(string share=null)=>Branch(PracticeLine.Hunger,Digest,(_,_)=>1,M.Chaos,"entropy",new ElementComposition(entropy:1),share);
        School Mask(string share=null)=>Branch(PracticeLine.Dream,Dream,SpendFocus,M.Yin,"neg",E.Neg,share);
        School Wheel(string share=null,ArtOffering cost=null)=>Branch(PracticeLine.Fate,Fate,cost??SpendLuck,M.Yang,"pos",new ElementComposition(pos:1),share);
        var stagger=ArtFlight.Bind(()=>StatusEffects.Stagger);
        var weaken=ArtFlight.Bind(()=>StatusEffects.Weaken);
        var daze=ArtFlight.Bind(()=>StatusEffects.Daze);
        var armour=ArtFlight.Bind(()=>StatusEffects.ArmorBreak);
        var war=War();
        yield return war.Edge("war_edge",A.Slash,G.Blade,I.Scar,.56f,.34f,.69f,-.44f,.16f,5,16,armour);
        yield return War("v4.war_edge").Ground("seven_cuts",I.WarCourt,2.37f,7,.29f,.74f,9,4,SplitBank,7);
        yield return war.Ground("war_roar",I.WarDrum,2.7f,2,.45f,.4f,6,5,stagger);
        yield return war.Guard("war_mail",ArtTiles.WarSilk,Fortify,Unarmoured);
        yield return War(cost:(_,_)=>1).Edge("gather_malice",A.Pull,G.Lash,I.Pennon,.46f,.52f,.85f,.94f,.17f,6,11,
            new(K.Damage,Reap,R.OncePerCast,emits:K.ResourceRestored));
        yield return war.Edge("war_charge",A.Heavy,G.Press,I.Pennon,.88f,.56f,.66f,0,.2f,9,12,ArtFlight.Move(2.3f),true,1.3f,2);
        yield return war.Edge("forge_edge",A.Thrust,G.Needle,I.Scar,.44f,.62f,.49f,.18f,.4f,7,18,stagger,true,1.6f);
        yield return war.Guard("asura",ArtTiles.AsuraMask,Brace,Unarmoured);

        var maw=Maw();
        yield return maw.Edge("siphon",A.Pull,G.Orb,I.VoidPearl,.48f,.43f,.92f,1.18f,.28f,6,10,FeedOn(Wisp));
        yield return With(With(Maw("v4.siphon").Ground("abyss_mouth",Brushwork.Rift,2.89f,4,.52f,.86f,9,5,
            new(K.Actor,DrawToCentre,R.OncePerTarget,emits:K.Pulled)),FeedOn(Wisp)),new(K.Released,ShowContents,R.OncePerPart));
        var shield=maw.Edge("eat_spell",A.Channel,G.Orb,I.Fang,.52f,.8f,.76f,.36f,.2f,8,6,
            new(K.Intercepted,ConsumeImpact,R.OncePerPart,emits:K.ResourceRestored|K.ResourceDrained));
        yield return CircleGuard(shield,3,320,1.28f);
        yield return maw.Edge("swallow_star",A.Pull,G.Lash,I.VoidPearl,.65f,.54f,.72f,-1.34f,.33f,6,10,ArtFlight.Move(-3.1f),true);
        yield return maw.Guard("refine_meal",ArtTiles.Jaw,RefineMeal,
            a=>PracticeShares.Read(a.GetExtend()) is {Stomach:>=1},result:K.ResourceRestored,cost:2);
        yield return maw.Edge("eat_flame",A.Pull,G.Drift,I.Cinder,.59f,.37f,.81f,.7f,.34f,5,7,FeedOn(Ember));
        yield return maw.Edge("eat_relic",A.Cast,G.Strike,I.Fang,.68f,.5f,.87f,-.85f,.38f,7,8,FeedOn(Ore));
        yield return maw.Require(HeavenArts.IngestHill());

        var mask=Mask();
        yield return mask.Edge("demon_song",A.Cast,G.Drift,I.Sigh,.52f,.39f,1.07f,1.74f,.29f,5,10,daze);
        yield return With(Mask("v4.demon_song").Ground("false_heaven",I.Masquerade,2.64f,3,.73f,.81f,9,5,
            ArtFlight.Bind(()=>StatusEffects.Silence)),new(K.Released,Decoy,R.OncePerCast,emits:K.Arrived));
        yield return mask.Edge("bewitch",A.Cast,G.Veil,I.Gaze,.54f,.55f,.87f,-.57f,.63f,6,8,ArtFlight.Bind(()=>StatusEffects.Bound));
        yield return mask.Double("demon_shadow",I.Masquerade);
        yield return mask.Edge("move_thought",A.Throw,G.Lash,I.Sigh,.56f,.28f,.66f,-1.22f,.4f,6,8,
            new(K.Actor,PassThought,R.OncePerCast,emits:K.StatusApplied|K.StatusCleared));
        yield return With(mask.Edge("heart_lure",A.Pull,G.Lash,I.Gaze,.54f,.48f,.77f,.7f,.14f,7,9,
            ArtFlight.Move(-1.8f)),new(K.Actor,Awaken,R.OncePerTarget,emits:K.StatusApplied|K.StatusCleared));
        yield return mask.Edge("demon_seed",A.Throw,G.Needle,I.Seed,.37f,.33f,.68f,-.94f,.53f,6,6,
            new(K.Actor,Seed,R.OncePerTarget,emits:K.StatusApplied));
        yield return mask.Guard("possess_form",ArtTiles.Masque,Hide,a=>!CombatStatusEffects.HasStatus(a,StatusEffects.Concealed));

        var wheel=Wheel();
        yield return With(wheel.Edge("ill_seal",A.Cast,G.Seal,I.Obol,.47f,.42f,.87f,-.96f,.71f,6,9,weaken),
            new(K.StatusApplied,MarkDebt,R.OncePerFormationTarget,emits:K.ResourceDrained));
        yield return Wheel("v4.ill_seal").Ground("call_calamity",I.Orrery,2.61f,4,.57f,.79f,9,6,stagger);
        yield return Wheel(cost:(_,_)=>1).Edge("read_weal",A.Cast,G.Seal,I.Pointer,.61f,.29f,.72f,.78f,.34f,4,5,
            new(K.Actor,ReadDebt,R.OncePerTarget,emits:K.StatusApplied|K.StatusCleared));
        yield return wheel.Edge("take_luck",A.Pull,G.Lash,I.Obol,.5f,.47f,.79f,-.75f,.21f,7,9,
            new(K.Damage,TakeLuck,R.OncePerCast,emits:K.ResourceDrained|K.ResourceRestored));
        yield return Wheel(cost:(_,_)=>1).Guard("pledge_luck",ArtTiles.Cash,BorrowLuck,CanBorrow,result:K.ResourceRestored);
        yield return Wheel(cost:(_,_)=>1).Guard("carry_doom",ArtTiles.Sundial,Shoulder,CanShoulder,result:K.ResourceDrained);
        yield return wheel.Edge("pass_doom",A.Cast,G.Seal,I.Pointer,.52f,.53f,.76f,1.27f,.33f,7,8,
            new(K.Damage,PassDebt,R.OncePerCast,emits:K.ResourceDrained));
        yield return wheel.Guard("reverse_lot",ArtTiles.Sundial,Reverse,CanReverse,result:K.ResourceRestored);
    }
}
