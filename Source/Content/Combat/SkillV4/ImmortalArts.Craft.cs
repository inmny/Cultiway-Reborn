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
    /// <summary>功课本身已经管理材料、等候和结清。法术只向原工序发出一次操作，省去第二次付款。</summary>
    private static Art FromDesk(School school,Func<CultivateMethodAsset> method,string key,PixelImage icon,K result,
        Func<ActorExtend,ArtStudy,bool> stage=null,bool participant=false)
    {
        bool Can(ActorExtend owner) => CultivateMethods.Active(owner)==method() &&
            ArtCourse.Read(owner,method().id) is { } note && (stage==null || stage(owner,note));
        (SpellEvent,PracticeStep,Vector2[]) Run(Actor actor)
        {
            var owner=actor.GetExtend();
            if(!Can(owner))return default;
            var book=ArtCourse.Read(owner,method().id);
            var prior=book.Target;
            int begun=book.Begun,finished=book.Completed,checkedCount=book.Reviewed,effective=book.Effective;
            if(!ArtCourse.Act(owner,true))return default;
            var step=PracticeStep.None;
            if(book.Begun>begun)step|=PracticeStep.Started;
            if(book.Completed>finished)step|=PracticeStep.Delivered;
            if(book.Reviewed>checkedCount)step|=PracticeStep.Reviewed;
            if(book.Effective>effective)step|=PracticeStep.Effective;
            if(owner.TryGetComponent(out CultivationPracticeState history) &&
                history.Omen is {Space:0} sign && sign.Method==method().id &&
                sign.Site>=0 && sign.Site<World.world.tiles_list.Length)
            {
                if(sign.Favorable)step|=PracticeStep.Favorable;
                if(sign.Answered)step|=PracticeStep.Answered;
                var point=GroundCoverageV4.Centre(World.world.tiles_list[sign.Site]);
                return (new SpellEvent(result,point,sign.Site,1,from:actor.current_position,subject:SpellSubject.Tile),step,null);
            }
            var person=actor;
            if(participant && World.world.units.get(book.Target>0?book.Target:prior) is { } other &&
                other.isAlive() && !ModClass.I.SubWorldManager.IsAway(other))person=other;
            return (new SpellEvent(result,person.current_position,person.id,1,from:actor.current_position),step,null);
        }
        var art=school.Work(key,icon,result,null,0,Run);
        var ready=art.Item1.Ready;
        art.Item1.Ready=a=>ready(a)&&Can(a.GetExtend())&&ArtCourse.Act(a.GetExtend(),false);
        return art;
    }

    /// <summary>术者当面开工，或把在手原件用于斗法。成品与原版技能共用，门派并不复制背包。</summary>
    private static IEnumerable<Art> Craft()
    {
        School Stove(ArtOffering pay=null) => Course(()=>CultivateMethods.Furnace,M.Fire,"fire",E.Fire,pay);
        var furnace=Stove();
        var fire=ArtFlight.Bind(()=>StatusEffects.Burn);
        yield return furnace.Edge("tame_flame",A.Pull,G.Orb,I.Censer,.53f,.35f,.88f,-.91f,.61f,5,11,fire);
        yield return FromDesk(furnace,()=>CultivateMethods.Furnace,"warm_kiln",T.Lid,K.ResourceRestored);
        yield return With(Stove(Remedy).Ground("herbal_fog",I.DrugCloud,2.65f,4,.68f,1.27f,7,1,Weak),
            Triage(9));
        yield return Deliberate(furnace.Work("melt_pill",T.Pill,K.ResourceRestored,UseDose));
        yield return furnace.Edge("lead_herb",A.Cast,G.Lash,I.Sprig,.42f,.25f,.9f,1.62f,.31f,4,8,ArtFlight.Move(-1.59f));
        yield return Deliberate(Stove(Remedy).Edge("burst_pill",A.Throw,G.Falling,I.Bitter,.72f,.55f,.94f,.8f,2.16f,5,28,
            ArtFlight.Move(2.33f),true,1.65f));
        yield return furnace.Ground("seal_kiln",I.Furnace,2.67f,5,.56f,.41f,9,6,Bind);

        var healer=Course(()=>CultivateMethods.Healing,M.Wood,"wood",E.Wood);
        yield return FromDesk(healer,()=>CultivateMethods.Healing,"diagnose",T.Herb,K.ResourceRestored,participant:true);
        // 同一金针实际刺中敌人则截脉，直至落地都未击中则替附近伤者行针。
        yield return With(healer.Edge("silver_needle",A.Thrust,G.Needle,I.Acu,.38f,.26f,.69f,.23f,.33f,4,9,Mute),
            Triage(17,K.Expired,1.68f));
        yield return healer.Guard("stop_blood",T.RedPearl,RestoreVitality(17),Hurt,true,K.Healed);
        yield return healer.Guard("set_bone",T.Marrow,SetBone,Injured,true,K.StatusCleared|K.Healed);
        yield return healer.Guard("expel_poison",T.Herb,CleanVenom,a=>CombatStatusEffects.HasStatus(a,StatusEffects.Poison),true,K.StatusCleared);
        yield return healer.Guard("lend_qi",T.Drop,Lend,a=>a.TryGetExtend(out var patient)&&patient.HasCultisys<Xian>(),
            true,K.ResourceRestored|K.ResourceDrained,3);
        yield return healer.Edge("close_pulse",A.PalmPush,G.Needle,I.PulseNeedle,.47f,.47f,.71f,-.34f,.21f,6,13,Drain);
        yield return With(healer.Ground("rekindle",I.Gourd,2.91f,4,.68f,.95f,9,2,Weak),Triage(21));

        var smith=Course(()=>CultivateMethods.ForgeWay,M.Metal,"iron",E.Iron,Harness);
        var bench=Course(()=>CultivateMethods.ForgeWay,M.Fire,"fire",E.IronFire);
        var driven=smith.Edge("drive_relic",A.Cast,G.Blade,I.SpinRing,.55f,.39f,.98f,1.5f,.49f,5,15,Stagger);
        ArtRoot.For(driven.Item3).Prop=owner=>ArtifactAppearanceRenderer.TokenOf(WorkingRelic(owner,false));
        With(driven,new(K.Released,BindRelic,R.OncePerPart));
        yield return With(driven,new(K.Actor,Discharge,R.OncePerCast,emits:K.ResourceDrained|K.Damage));
        yield return FromDesk(bench,()=>CultivateMethods.ForgeWay,"quench_steel",T.Fire,K.ResourceRestored,
            (a,_)=>!NeedsMending(a,CultivateMethods.ForgeWay));
        yield return bench.Edge("draw_iron",A.Pull,G.Orb,I.Magnet,.54f,.37f,.62f,-.74f,.23f,5,8,ArtFlight.Move(-2.9f));
        yield return FromDesk(bench,()=>CultivateMethods.ForgeWay,"mend_relic",T.Gauntlet,K.Repaired,
            (a,_)=>NeedsMending(a,CultivateMethods.ForgeWay));
        yield return smith.Edge("chime_relic",A.Channel,G.Thunder,I.Mallet,.61f,.51f,.66f,.32f,.51f,6,12,Daze);
        yield return bench.Edge("split_weapon",A.Heavy,G.Press,I.Cutting,.58f,.52f,.81f,-1.08f,.31f,6,11,
            ArtFlight.Bind(()=>StatusEffects.ArmorBreak),true,1.35f);
        yield return smith.Guard("mail_relic",T.ScaleMail,Brace,Unarmoured);
        yield return smith.Ground("treasure_song",I.TreasureRiver,2.79f,5,.57f,.61f,11,5,Centre);

        var pen=Course(()=>CultivateMethods.SealWay,M.Lightning,"fire",E.Lightning);
        var store=Course(()=>CultivateMethods.SealWay,M.Lightning,"fire",E.Lightning,WrittenPaper);
        yield return pen.Edge("paper_dart",A.Throw,G.Bolt,I.FlyingSeal,.43f,.37f,.74f,-1.06f,.42f,5,10,Mute);
        yield return FromDesk(pen,()=>CultivateMethods.SealWay,"draw_paper",T.Writ,K.ResourceRestored);
        yield return store.Edge("call_paper",A.Pull,G.Seal,I.LoopSeal,.51f,.39f,.82f,.87f,.52f,4,19,ArtFlight.Move(-1.8f));
        yield return pen.Ground("chain_seal",I.SealCanopy,2.81f,5,.52f,.73f,9,5,Stagger);
        yield return pen.Wall("close_seal",I.PaperGate,.39f,2.68f,16);
        yield return store.Double("paper_decoy",I.PaperFigures);
        yield return Manuscripts(store.Edge("paper_army",A.Summon,G.Barrage,I.PaperGuard,.46f,.52f,.88f,.31f,.82f,7,14,Bind));
        yield return Deliberate(store.Edge("burn_seal",A.Heavy,G.Bolt,I.CinderLetter,.72f,.63f,.67f,.27f,1.42f,5,27,fire));

        School Fixed(ArtOffering pay=null)=>Course(()=>CultivateMethods.FieldWay,M.Earth,"earth",E.IronEarth,pay,land:true);
        var flag=Fixed();
        var network=Fixed(Anchored);
        yield return FromDesk(flag,()=>CultivateMethods.FieldWay,"set_flag",T.WarSilk,K.Repaired);
        yield return flag.Edge("link_vein",A.Cast,G.Lash,I.FormLine,.51f,.38f,.77f,.79f,.33f,5,9,Delay);
        yield return flag.AtWork("move_array",T.JadeSeal,K.Arrived,ShiftArray);
        yield return flag.Network("trap_array",I.FlagField,2.52f,.77f,.56f,3,Bind);
        yield return network.Network("death_array",I.FlagField,3.22f,.94f,.69f,8,Weak,31);
        yield return network.Wall("guard_array",I.StandardWall,.37f,4.2f,32);
        yield return With(flag.Edge("tear_array",A.Heavy,G.Strike,I.Wedge,.65f,.48f,.69f,-.24f,.24f,7,13,Stagger),
            new(K.Damage,Dispute,R.OncePerCast,emits:K.ObjectContact));
        yield return With(network.Edge("reverse_array",A.Pull,G.Vortex,I.ReturnFlag,.64f,.57f,1.05f,-1.37f,.68f,8,11,Centre),
            new(K.Released,TurnField,R.OncePerCast,emits:K.Repaired));

        School Frame(ArtOffering pay=null) => Course(()=>CultivateMethods.ThreadWay,M.Metal,"iron",E.Iron,pay,land:true);
        var maker=Frame();
        var active=Frame(Driving);
        yield return maker.Edge("puppet_thread",A.Pull,G.Lash,I.Tether,.43f,.28f,.76f,.81f,.09f,5,10,ArtFlight.Move(-2.2f));
        yield return active.Edge("order_doll",A.Thrust,G.Seal,I.DollHead,.57f,.32f,.72f,.4f,.64f,6,15,Bind);
        yield return active.Work("puppet_swap",T.JadeKnot,K.Arrived,SwapServant);
        yield return FromDesk(maker,()=>CultivateMethods.ThreadWay,"sew_doll",T.ScalePlate,K.Repaired,
            (a,_)=>NeedsMending(a,CultivateMethods.ThreadWay));
        yield return maker.Edge("share_mind",A.Cast,G.Orb,I.Joints,.44f,.34f,1.24f,-1.56f,.72f,6,7,Daze,true,1,3);
        var giant=active.Network("combine_dolls",I.Automaton,2.92f,1.02f,.67f,8,Stagger,46);
        With(giant,new(K.Released,Seat,R.OncePerPart,emits:K.ResourceDrained));
        yield return With(giant,new(K.Intercepted,Unseat,emits:K.ResourceDrained));
        yield return active.AtWork("leave_doll",T.Jowl,K.Arrived,RecallBody);
        yield return Detonate(new School(new ArtRoot(PracticeLine.StringsOfFate,Driving,
            a=>Ways.Practising(a,CultivateMethods.ThreadWay.id)!=null,scroll:true,land:true,at:CloseBody),M.Fire,"fire",E.IronFire));
    }
}
