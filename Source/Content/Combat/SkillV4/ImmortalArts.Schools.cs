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
    /// <summary>魔网提供可学习的原型，起势与合力由准备和协作决定。每个节点都占用该法术自己的阵位。</summary>
    private static IEnumerable<Art> Colleges()
    {
        School Model(string dye,string icon,ElementComposition element,bool land=false) =>
            new(new ArtRoot(PracticeLine.None,static (_,_)=>1,static _=>true,ArtSource.Mana,
                scroll:true,land:land),dye,icon,element);
        var element=Model(M.Fire,"fire",E.Fire);
        var ice=Model(M.Ice,"water",E.Water);
        var force=Model(M.Lightning,"iron",E.Lightning);
        var ward=Model(M.Yang,"pos",E.IronEarth);
        var gate=Model(M.Space,"entropy",E.Neg);
        var bond=Model(M.Space,"entropy",E.Neg,true);
        var bone=Model(M.Yin,"neg",E.Neg);
        var transmute=Model(M.Wood,"wood",E.Wood);
        var dream=Model(M.Yin,"neg",E.Neg);
        var city=Model(M.Chaos,"entropy",E.Lightning);
        var flame=ArtFlight.Bind(()=>StatusEffects.Burn);

        yield return element.Edge("ember_arrow",A.Throw,G.Bolt,I.CoalTip,.45f,.31f,.76f,.46f,.57f,2,7,flame);
        yield return ice.Edge("glacier_pike",A.Thrust,G.Needle,I.FrostTip,.49f,.55f,.65f,-.21f,.68f,6,16,Delay,true);
        yield return force.Adapt("arc_chain",LightningLinkCast.Registration,LightningLinkV4.Recipe,7);
        yield return Model(M.Wind,"wood",E.Wood).Adapt("slicing_gust",WindCutCast.Registration,WindCutV4.Recipe,5);
        yield return Model(M.Earth,"earth",E.Earth).Edge("basalt_star",A.Heavy,G.Falling,I.Scoria,.67f,.69f,.86f,.54f,2.47f,7,21,Stagger);
        yield return ice.Wall("hail_ward",I.SnowRampart,.46f,2.75f,21);
        yield return element.Screen("fire_gems",I.CoalTip,3,226,1.34f,7,flame);
        yield return element.Lattice("crosswind",I.Tempest,3.25f,6,.53f,.79f,6,SplitBank,22,3);

        yield return force.Edge("mana_bullet",A.Cast,G.Bolt,I.Ether,.46f,.29f,.61f,-.24f,.34f,2,8,ArtFlight.Move(.87f));
        yield return force.Adapt("straight_ray",SunbeamCast.Registration,SunbeamV4.Recipe,6);
        yield return force.Edge("spark_burst",A.PalmPush,G.Strike,I.ChargeOrb,.64f,.45f,.73f,.23f,.86f,6,12,ArtFlight.Move(2.24f),true,2.33f);
        yield return force.Network("pressure_field",I.FluxFloor,2.63f,.61f,.73f,4,ArtFlight.Move(1.17f),25);
        yield return force.Edge("vacuum",A.Pull,G.Vortex,I.Gyre,.66f,.57f,.92f,1.22f,.15f,6,9,ArtFlight.Move(-2.74f));
        yield return force.Edge("levitate",A.Cast,G.Lift,I.Upflow,.68f,.41f,.78f,.74f,.35f,6,8,
            new(K.Actor,e=>SpellOperations.Lift(e,1.84f,.84f),R.OncePerTarget,emits:K.Arrived));
        yield return force.Cross("boost_jump",I.Ether,8,.67f,1.03f,Landing);
        yield return force.Lattice("mana_rapids",I.Aqueduct,3.42f,6,.48f,.82f,5,Centre,27,3);

        yield return ward.Edge("keeper_mark",A.Cast,G.Seal,I.HolyFacet,.53f,.38f,.73f,-.45f,.94f,2,7,Weak);
        yield return ward.Adapt("glass_shield",SpiritGuardCast.Registration,SpiritGuardV4.Recipe,6,BasicSpellRole.Guard);
        yield return ward.Adapt("refract",ReturnMirrorCast.Registration,ReturnMirrorV4.Recipe.Copy(),7,BasicSpellRole.Guard);
        yield return ward.Guard("cleanse",T.WhiteLock,Purge,Afflicted,true,K.StatusCleared);
        yield return ward.Wall("threshold",I.PierWall,.47f,4.81f,35);
        yield return ward.Edge("toll_bell",A.Channel,G.Thunder,I.BellPeal,.77f,.65f,1.02f,-.93f,.75f,6,11,Mute,true,1.94f);
        yield return ward.Edge("break_sigil",A.PalmPush,G.Press,I.LockBurst,.68f,.46f,.76f,.68f,.46f,6,10,Stagger,true,1.53f);
        yield return ward.Guard("protect_ally",T.MagicBrick,Fortify,Unarmoured,true);
        yield return ward.Lattice("firmament",I.Citadel,3.48f,6,.77f,.83f,4,Delay,59,3);

        yield return gate.Edge("gate_hook",A.Pull,G.Lash,I.PortalKey,.48f,.35f,.87f,.84f,.63f,2,6,ArtFlight.Move(-1.86f));
        yield return gate.Adapt("conjure",SummonAndPortalV4.SummonDefinition,SummonAndPortalV4.SummonRecipe,11);
        yield return gate.Adapt("translocate",SummonAndPortalV4.PortalDefinition,SummonAndPortalV4.PortalRecipe,13);
        yield return bond.Pact("pact",T.BondLink,SummonAndPortalV4.Command.Extend);
        yield return Deliberate(bond.Pact("banish",T.PortalBolt,SummonAndPortalV4.Command.Dismiss));
        yield return gate.Edge("ferry_light",A.Channel,G.Barrage,I.MothLure,.46f,.57f,1.16f,.92f,.68f,6,7,Delay,false,1,3);
        yield return gate.Edge("hunting_wisp",A.Throw,G.Drift,I.Firefly,.53f,.42f,1.14f,-1.72f,.73f,6,12,Expose);
        yield return gate.Cross("gate_stride",I.Doorway,8,.53f,.58f,HeavenArts.Wake(1.32f,HeavenArts.Reveal,K.StatusCleared));
        yield return With(gate.Lattice("worldgates",I.Gallery,3.46f,6,.68f,.86f,5,Bind,36,2),
            new(K.Pulse,e=>CompleteSummon(e,()=>Actors.GhostFire),R.EveryEvent,emits:K.Arrived));

        yield return bone.Edge("bone_spur",A.Throw,G.Needle,I.Splinter,.47f,.42f,.92f,-.61f,1.14f,2,7,Weak);
        yield return bone.Call("raise_bones",I.OssuaryGate,()=>AssetManager.actor_library.get("skeleton"),8);
        yield return bone.Edge("rot",A.PalmPush,G.Veil,I.Mould,.63f,.52f,1.07f,1.18f,.34f,6,9,ArtFlight.Bind(()=>StatusEffects.Poison));
        yield return With(bond.Edge("direct_dead",A.Cast,G.Seal,I.GraveToken,.54f,.34f,.62f,.74f,.62f,5,9,Delay),
            new(K.Damage,CommandPursuit,R.OncePerCast,emits:K.StatusApplied));
        yield return bone.Edge("grave_tithe",A.Pull,G.Drift,I.Marrow,.61f,.58f,1.16f,-1.36f,.56f,6,14,LifeReturn);
        yield return bone.Wall("bone_cage",I.RibWall,.33f,3.82f,25);
        yield return bond.Pact("mend_spirit",T.BoneRune,SummonAndPortalV4.Command.Mend);
        yield return With(bone.Lattice("grave_winter",I.BoneChoir,3.46f,6,.63f,.72f,5,Weak,31,3),
            new(K.Pulse,e=>CompleteSummon(e,()=>AssetManager.actor_library.get("skeleton")),R.EveryEvent,emits:K.Arrived));

        yield return transmute.Edge("mercury",A.Cast,G.Drift,I.Quicksilver,.54f,.34f,.86f,.74f,.52f,2,6,Delay);
        yield return transmute.Adapt("turn_stone",StoneAndCharmV4.StoneDefinition,StoneAndCharmV4.StoneRecipe,8);
        yield return transmute.Guard("change_shape",T.Basilisk,ChangeSkin,a=>!CombatStatusEffects.HasStatus(a,StatusEffects.QuillHide));
        yield return transmute.Guard("enlarge",T.SapGlass,Enlarge,a=>!CombatStatusEffects.HasStatus(a,StatusEffects.Towering),true);
        yield return transmute.Edge("shrink",A.PalmPush,G.Seal,I.SeedDrop,.51f,.47f,.84f,-1.17f,.74f,6,8,Diminish);
        yield return transmute.Edge("brittle",A.Throw,G.Needle,I.TinSpike,.59f,.48f,.72f,.07f,.57f,6,13,ArtFlight.Bind(()=>StatusEffects.ArmorBreak));
        yield return transmute.Travel("featherweight",I.FlySeed,.64f,.94f,Landing);
        yield return transmute.Lattice("all_forms",I.ChangingGrove,3.34f,6,.61f,.78f,5,Diminish,29,2);

        yield return dream.Edge("whisper",A.Cast,G.Drift,I.WakingEye,.49f,.37f,.84f,-.78f,.48f,2,6,Weak);
        yield return dream.Edge("hypnosis",A.Channel,G.Vortex,I.Pendulum,.61f,.62f,.94f,1.48f,.33f,6,4,Daze);
        yield return dream.Edge("terror",A.PalmPush,G.Veil,I.Horror,.76f,.45f,1.05f,-.69f,.47f,7,7,ArtFlight.Move(3.36f),true,1.82f);
        yield return dream.Adapt("dream_charm",StoneAndCharmV4.CharmDefinition,StoneAndCharmV4.CharmRecipe,8);
        yield return dream.Guard("mind_join",T.Iris,MindLink,CanShareMana,true,K.ResourceRestored|K.ResourceDrained,3);
        yield return dream.Edge("mind_lock",A.Pull,G.Lash,I.Fetter,.46f,.44f,.62f,.78f,.3f,6,10,Mute);
        yield return dream.Guard("wake",T.MoonLens,Purge,Afflicted,true,K.StatusCleared);
        yield return dream.Lattice("mindstorm",I.HallOfEyes,3.39f,6,.62f,.78f,4,Daze,23,3);

        yield return city.Edge("ether_probe",A.Throw,G.Bolt,I.Survey,.55f,.4f,.72f,-.64f,.47f,2,7,Expose);
        yield return With(city.Edge("unweave",A.Pull,G.Needle,I.StarKey,.49f,.43f,.76f,.51f,.53f,6,10,Weak),
            new(K.Damage,Dispute,R.OncePerCast,emits:K.ObjectContact));
        yield return Deliberate(Model(M.Chaos,"entropy",E.Lightning,true).Guard("transcribe",T.Grimoire,
            CopyModel,a=>Pattern(a)!=null,result:K.Grown,cost:8));
        yield return city.Edge("mana_snare",A.Cast,G.Lash,I.TuningFork,.58f,.31f,.89f,1.28f,.34f,5,9,
            new(K.Actor,InterruptMana,R.OncePerFormationTarget,emits:K.ResourceDrained));
        yield return city.Wall("counterspell",I.Absence,.19f,2.44f,62);
        yield return city.Edge("inhibit",A.Heavy,G.Thunder,I.SealBook,.59f,.63f,.57f,-.84f,1.22f,8,14,Mute);
        yield return city.Cross("fold_gate",I.Prism,8,.47f,.67f);
        yield return city.Lattice("sky_keep",I.Aerie,3.61f,6,.76f,.84f,6,Mute,47,2);
    }
}
