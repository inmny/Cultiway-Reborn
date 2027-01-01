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
    /// <summary>同一张琴有拨、拂、踏拍和舍弦。初学用指力，养成余韵后优先动用已听来的拍子。</summary>
    private static IEnumerable<Art> Humanities()
    {
        School Music(ArtOffering pay=null,string share=null) =>
            Course(()=>CultivateMethods.PineChord,M.Water,"water",E.Water,pay??Play,share);
        var lute=Music();
        yield return lute.Edge("chord_blade",A.Slash,G.Blade,I.SoundBlade,.58f,.28f,.67f,.68f,.12f,4,11,Stagger);
        yield return lute.Edge("overtone",A.Channel,G.Barrage,ArtInk.Strings,.66f,.36f,.96f,-1.2f,.21f,6,7,Delay,true,1.5f,2);
        yield return lute.Guard("quiet_song",T.Breeze,Purge,Afflicted,true,K.StatusCleared);
        yield return lute.Edge("soul_chime",A.PalmPush,G.Thunder,I.Chime,.75f,.62f,.59f,.19f,.37f,6,9,Daze);
        yield return lute.Travel("chord_step",I.Tuning,.39f,1.07f,HeavenArts.Wake(1.79f,HeavenArts.Reveal,K.StatusCleared));
        yield return Music(ArtRoot.Chord).Guard("resonate",T.Cord,Answer,a=>a.TryGetExtend(out var singer) &&
            PracticeResponse.Current(singer,out var voice) && voice.Choice>=0,true,K.StatusApplied|K.ResourceRestored);
        yield return Music(share:"v4.chord_blade").Ground("battle_song",Brushwork.Discord,2.78f,5,.51f,1.16f,9,3,Mute);
        yield return Deliberate(Music(Snap).Edge("broken_string",A.Heavy,G.Lash,I.SplitChord,.85f,.89f,.43f,-.48f,.81f,10,28,
            ArtFlight.Move(3.3f),true,1.89f));

        var board=Course(()=>CultivateMethods.Endgame,M.Earth,"earth",E.Earth);
        yield return board.Edge("enclose",A.Throw,G.Seal,I.Stone,.49f,.34f,.81f,.74f,1.59f,5,11,ArtFlight.Move(-1.14f));
        yield return board.Work("give_stone",T.Obsidian,K.Healed,WithdrawLink);
        yield return board.Work("stone_swap",T.Ivory,K.Arrived,(cast,a,p,id)=>HeavenArts.Relocate(cast,a,p,id,false));
        yield return With(board.Edge("ko_fight",A.Cast,G.Strike,I.Fight,.58f,.49f,.57f,-.86f,.76f,6,10,Weak),
            new(K.Damage,Dispute,R.OncePerCast,emits:K.ObjectContact));
        yield return board.Wall("close_road",Brushwork.Palisade,.49f,3.7f,22);
        yield return board.Edge("end_game",A.Heavy,G.Falling,I.Closing,.69f,.75f,.72f,.18f,2.43f,7,16,Bind);
        yield return board.Network("settle_board",Brushwork.Trellis,3.12f,.81f,.69f,6,Bind,26);

        School Pen(bool supply=false,string share=null) => Course(()=>CultivateMethods.LastStroke,M.Metal,"iron",E.Iron,
            supply?null:(a,pay)=>ArtRoot.Brush(a,pay,CultivateMethods.LastStroke.id),share,land:supply);
        var pen=Pen();
        yield return pen.Edge("ink_point",A.Thrust,G.Needle,I.InkDrop,.43f,.21f,.54f,.13f,.34f,4,14,Stagger);
        yield return pen.Edge("ink_cut",A.Slash,G.ArcSplash,I.Ruling,.69f,.42f,.77f,-.81f,.2f,6,11,SplitBank,true,1.96f);
        yield return pen.Ground("press_word",I.RedWord,1.87f,2,.68f,.71f,6,7,Bind);
        yield return pen.Guard("swift_word",T.Writ,HeavenArts.Accelerate,a=>!CombatStatusEffects.HasStatus(a,StatusEffects.HasteBlessing),true);
        yield return pen.Edge("lock_word",A.Ward,G.Seal,I.Seal,.55f,.58f,.71f,1.15f,.4f,7,7,Mute);
        yield return Pen(true).AtWork("finish_word",T.Brush,K.Repaired,(a,pay,place)=>OpportunityWorld.Current.WriteWork(a,pay,funded:pay,placed:place),4+OpportunityWorld.StrokePrice);
        yield return Pen(true).AtWork("erase_word",T.Paper,K.ResourceDrained,(a,pay,place)=>OpportunityWorld.Current.EraseStroke(a,pay,place));
        yield return Pen(share:"v4.ink_point").Ground("edict",I.Forest,2.67f,4,.67f,.56f,9,5,Daze);

        School Paint(bool supply=false,string share=null)=>Course(()=>CultivateMethods.PaintedHills,M.Wood,"wood",E.Wood,
            supply?null:ArtRoot.Ink,share,land:supply);
        var painting=Paint();
        yield return painting.Edge("splash_ink",A.Throw,G.Drift,I.MountainInk,.64f,.44f,1.04f,-.97f,.74f,5,9,Weak);
        yield return painting.Wall("paint_wall",I.FoldedHills,.54f,3.15f,20);
        yield return painting.Edge("fill_eyes",A.Thrust,G.Needle,I.EyeDot,.41f,.22f,.61f,.36f,.62f,5,13,Expose);
        yield return Paint(true).AtWork("paint_bridge",T.EndCap,K.Repaired,
            (a,pay,place)=>OpportunityWorld.Current.WriteWork(a,pay,bridge:true,funded:pay,placed:place),4+OpportunityWorld.StrokePrice);
        yield return Paint(true).AtWork("in_picture",T.Skiff,K.Arrived,(a,pay,place)=>OpportunityWorld.Current.EnterAt(a,pay,place));
        yield return painting.Work("shift_view",T.Crag,K.TileChanged,(c,a,p,key)=>HeavenArts.ExchangeSoil(c,a,p,key,TileLibrary.hills));
        yield return With(Paint(share:"v4.splash_ink").Ground("unroll",I.Panorama,3.11f,4,.8f,.84f,9,5,Centre),
            new(K.Released,OpenWork,R.OncePerCast,emits:K.Repaired));

        // 行游以最近同界一程为本，初学可以在亲历第一程后动用。
        var walker=Course(()=>CultivateMethods.Pilgrimage,M.Wind,"wood",E.Wood,Travelled);
        yield return walker.Travel("shorten_land",I.FootCloud,.26f,.38f,Landing);
        yield return walker.Edge("seek_vein",A.Pull,G.Drift,I.Compass,.55f,.41f,.75f,.91f,.2f,5,10,Centre);
        yield return walker.Ground("leave_mark",I.Milepost,2.74f,4,.83f,1.31f,8,3,Delay);
        yield return walker.Cross("water_step",I.SpiritFord,6.8f,.58f,.62f,HeavenArts.Wake(2.24f,HeavenArts.Reveal,K.StatusCleared));
        yield return walker.Edge("borrow_ridge",A.Heavy,G.Press,StoneInk.Summit,.93f,.75f,.87f,.21f,1.76f,8,15,ArtFlight.Move(2.07f));
        yield return walker.Edge("track",A.Pull,G.Lash,I.Track,.53f,.39f,1.28f,-1.47f,.38f,6,9,Expose,true,1.2f,3);
        yield return walker.Cross("cross_sea",I.Sail,10.5f,1.33f,1.15f,Landing);
        yield return walker.Work("return_way",T.Skiff,K.Arrived,BackToCamp);

        var choice=Course(()=>CultivateMethods.Weighing,M.Yang,"pos",new ElementComposition(pos:1),
            (a,_)=>WayInsight.Read(a) is {Sources:>0,Cost:>0,Kept:>0}?1:0);
        yield return choice.Edge("let_go",A.Throw,G.Orb,I.SeedWind,.48f,.36f,.85f,.97f,.76f,5,10,LifeReturn);
        yield return Deliberate(choice.Guard("take_hurt",T.RedPearl,e=>ShareLife(e,.15f),Hurt,true,K.Healed|K.ResourceDrained));
        yield return choice.Edge("prune",A.Slash,G.Blade,I.Pruning,.57f,.28f,.66f,-.81f,.29f,5,10,SplitBank,true);
        yield return choice.Guard("fill_gap",T.JadeKnot,RestoreVitality(12),Hurt,true,K.Healed);
        yield return Deliberate(With(choice.Edge("renounce",A.Heavy,G.Strike,I.BrokenBranch,.75f,.73f,.88f,-1.3f,.83f,7,25,Weak),
            new(K.Released,CostLife,R.OncePerCast,emits:K.ResourceDrained)));
        yield return Deliberate(choice.Guard("give_self",T.Flower,e=>ShareLife(e,.46f),Hurt,true,K.Healed|K.ResourceDrained,8));
        yield return choice.Guard("save_one",T.Fruit,Fortify,Unarmoured,true);
        yield return With(choice.Ground("survival",I.LiveBranch,2.86f,3,.77f,.74f,9,5,ArtFlight.Move(1.64f)),
            new(K.Damage,ArtFlight.Feed,R.OncePerFormationTarget,emits:K.Healed));
    }
}
