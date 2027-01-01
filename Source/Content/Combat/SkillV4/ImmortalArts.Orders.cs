using Cultiway.Content.KnightCombat;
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
    /// <summary>只在授课和真正起手时查装备；队伍不用常驻队形表。</summary>
    private static School Drill(string material,string icon,ElementComposition element,string group=null,int rank=0,bool party=false,bool signal=false)
    {
        bool Knows(ActorExtend p) => p.TryGetComponent(out Knight k)&&k.level>=rank&&KnightLessons.Wield(p,group);
        int Wield(ActorExtend p,bool spend)
        {
            if(!Knows(p))return 0;
            return party?KnightLessons.Companions(p):1;
        }
        // 打出手的锋芒不追回。仍须借手、借队列的下一拍，重新核对手里的兵器与同场战友。
        return new School(new ArtRoot(PracticeLine.None,Wield,Knows,ArtSource.Vigor,scroll:true)
            {
                Attached=person=>Wield(person,false)>0,
                Assistance=signal ? KnightLessons.Support : null
            },material,icon,element);
    }

    /// <summary>兵器卷里的每一种锋势既能单独练习，也能由真实接触或挡实引出。</summary>
    private static IEnumerable<Art> Orders()
    {
        School Blade(int rank)=>Drill(M.Metal,"iron",E.Iron,"sword",rank);
        School Pike(int rank)=>Drill(M.Water,"water",E.Water,"spear",rank);
        School Shield(int rank)=>Drill(M.Yang,"pos",E.IronEarth,"shield",rank);
        School Axe(int rank)=>Drill(M.Fire,"fire",E.IronFire,"axe",rank);
        School Maul(int rank)=>Drill(M.Earth,"earth",E.Earth,"hammer",rank);
        School Archer(int rank)=>Drill(M.Wind,"wood",E.Wood,"bow",rank);
        School Self(int rank)=>Drill(M.Fire,"fire",E.IronFire,rank:rank);
        School Men(int rank,bool call=false)=>Drill(M.Metal,"iron",E.IronEarth,rank:rank,party:true,signal:call);
        var expose=ArtFlight.Bind(()=>StatusEffects.ArmorBreak);
        yield return Blade(1).Edge("edge_light",A.Slash,G.Blade,I.LongLight,.61f,.23f,.61f,-.36f,.29f,8,13,SplitBank,true);
        yield return Blade(3).Edge("turn_blade",A.Thrust,G.Strike,I.Riposte,.45f,.14f,.45f,.17f,.51f,10,14,Stagger);
        yield return Blade(7).Ground("falling_oath",I.SwordDescent,2.38f,3,.47f,.65f,36,11,Mute);
        yield return Pike(1).Edge("lance_point",A.Thrust,G.Needle,I.CometPike,.41f,.26f,.46f,0,.38f,8,14,expose,true,1.14f);
        yield return Pike(3).Edge("pike_ranks",A.Heavy,G.Lash,I.RankedPikes,.86f,.55f,.71f,.25f,.32f,15,13,SplitBank,true,2.14f);
        yield return Pike(7).Ground("sky_lance",I.PikesDown,2.14f,4,.38f,.62f,34,9,
            new(K.Actor,e=>SpellOperations.Lift(e,1.3f,.68f),R.OncePerTarget,emits:K.Arrived));
        yield return Shield(1).Ground("rebound",I.BucklerWave,2.22f,2,.32f,1.14f,9,6,ArtFlight.Move(2.24f));
        yield return Shield(3).Ground("ward_line",I.RallyShields,2.31f,3,.52f,.91f,14,5,Stagger);
        yield return Shield(7).Lattice("hold_wall",I.IronRing,2.97f,6,.48f,.81f,6,Delay,96,4);
        yield return Axe(1).Edge("chop",A.Heavy,G.Falling,I.TwoEdges,.79f,.57f,.58f,.64f,1.27f,9,15,expose);
        yield return Axe(3).Edge("axe_halo",A.Throw,G.ArcSplash,I.WarWheel,.63f,.39f,1.16f,-1.61f,.54f,15,17,ArtFlight.Move(-1.34f),true);
        yield return Axe(7).Ground("cleft_peak",I.AxeDescent,3.09f,3,.57f,.73f,42,14,SplitBank);
        yield return Maul(1).Ground("bell_shock",I.HammerWave,2.24f,2,.37f,1.24f,8,6,ArtFlight.Move(2.51f));
        yield return Maul(3).Edge("sunder_iron",A.Heavy,G.Strike,I.BlackMaul,.71f,.46f,.64f,.33f,.79f,18,19,expose,true);
        yield return Maul(7).Ground("landslip",I.Fault,3.57f,4,.48f,1.17f,46,11,Stagger);
        yield return Archer(1).Edge("wing_arrow",A.Shoot,G.Needle,I.Goshawk,.48f,.41f,.56f,-.08f,1.15f,7,11,Delay,true);
        yield return Archer(3).Edge("arrowhead",A.Shoot,G.Barrage,I.VelvetBolt,.54f,.25f,.71f,.22f,.37f,12,14,expose,true,1.07f);
        yield return Archer(7).Ground("star_shower",I.StarShafts,3.26f,7,.32f,.82f,39,6,Delay);

        yield return Self(0).Edge("vigor_burst",A.PalmPush,G.Strike,I.BreathLion,.64f,.29f,.52f,.21f,.21f,6,11,ArtFlight.Move(.83f),true);
        yield return Self(1).Guard("vigor_coat",T.OathPlate,Brace,Unarmoured,cost:9);
        yield return Self(2).Edge("awe",A.Channel,G.Thunder,I.GoldenShout,.79f,.45f,.83f,-.89f,.57f,12,8,Daze,true,1.69f);
        var wings=Self(7).Cross("vigor_wing",I.FlareWing,9,.86f,1.17f,Landing);
        var ready=wings.Item1.Ready;
        wings.Item1.Ready=a=>ready(a)&&CombatFlight.Winged(a);
        yield return With(wings,new(K.Released,e=>
        {
            if(((WorldSpellCast)e.World).PresentAuthor is { } knight)VigorArt.Show(knight,Vigor.Use.Wings,.88f);
        },R.OncePerCast));
        yield return Self(1).Edge("spark_punch",A.Unarmed,G.Press,I.FlameFist,.64f,.25f,.41f,-.33f,.24f,7,15,Stagger);
        yield return Self(3).Screen("vigor_shout",I.GoldenShout,3,215,1.45f,7,Weak);
        yield return Self(4).Guard("steady_breath",T.OathHelm,Purge,Afflicted,result:K.StatusCleared,cost:10);
        yield return Self(2).Pounce("blood_dash",I.BreathLion,.45f,.32f,1.54f,10,ArtFlight.Move(1.35f));
        yield return Self(5).Ground("war_ancestor",I.AncientHost,2.67f,4,.61f,1.08f,32,8,Stagger);

        yield return Men(0).Edge("flag_thrust",A.Thrust,G.Seal,I.WarPennant,.54f,.33f,.67f,-.57f,.42f,6,10,Weak);
        yield return Men(1).Pounce("mass_charge",I.HorseFlag,.53f,.41f,1.67f,11,SplitBank);
        yield return Men(1).Guard("cover_line",T.WarShield,Fortify,Unarmoured,true,cost:9);
        yield return Men(2).Guard("battle_order",T.WarFlag,Rally,ThunderMightCast.CanStart,true,cost:8);
        yield return With(Men(3,call:true).Edge("full_attack",A.Channel,G.Thunder,I.Commands,.68f,.51f,.69f,-.73f,.21f,14,8,Delay),
            new(K.Damage,SoundCharge,R.OncePerCast));
        yield return Men(2).Wall("bow_screen",I.Staked,.34f,3.17f,43);
        yield return Men(4).Guard("wind_banner",T.WarFlag,HeavenArts.Accelerate,
            a=>!CombatStatusEffects.HasStatus(a,StatusEffects.HasteBlessing),true,cost:10);
        yield return Men(1).Edge("beat_drum",A.Heavy,G.Press,I.DrumPulse,.72f,.54f,.57f,.53f,.25f,11,12,Stagger,true);
        yield return With(Men(5,call:true).Ground("legion",I.WallOfMen,3.39f,6,.43f,.78f,37,6,SplitBank),
            new(K.Damage,SoundCharge,R.OncePerCast));
    }

    /// <summary>伤害落实以后才能给同伴指敌。前一招归还身体再发出邀请，避免号令同一人二次行动。</summary>
    private static void SoundCharge(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if(cast.PresentAuthor is not { } actor ||
           new SpellOperations.Recipient(cast,effect.Result.Target).Person is not { } foe)return;
        long author=actor.id,enemy=foe.id;
        cast.OnEnded+=()=>
        {
            if(actor.data?.id==author&&foe.data?.id==enemy&&cast.PresentAuthor==actor)
                Concord.Signal(actor,foe);
        };
    }
}
