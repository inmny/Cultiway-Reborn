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

using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Content.WeaponControl;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Utils.Extension;
using PixelFx;
using strings;
using A = Cultiway.Core.Visuals.ActorActions.ActorActionId;
using I = Cultiway.Content.Visuals.PixelFx.SectInk;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>一卷只给出依托、出招节奏和实际作用。飞行、阵地、施身、召唤和受击使用同一套施放。</summary>
internal static partial class ImmortalArts
{
    private sealed partial class School(ArtRoot root,string material,string icon,ElementComposition element)
    {
        private Pigment Dye => SpellSkin.For(material).Color;

        /// <summary>从真实兵器或本人离手。横扫可以穿行，每个受体只吃一次本锋。</summary>
        internal (BasicSpellDefinition,string,SpellRecipe) Edge(string key, A action, G gesture, InkPattern ink,
            float radius,float load,float travel,float bend,float height,int cost,int damage,EffectRule extra,
            bool cross = false,float grow = 1,int count = 1)
        {
            var recipe = ArtFlight.Launch(gesture,new SpellSkin(Dye,ink,null),radius,load,travel,count,count>1?.21f:0,
                ArtFlight.Bend(travel,bend,height,count>1),grow,!cross,false,default,2.7f,
                WorldSpellEffects.Damage(damage,element,true),extra);
            recipe.ActorAction=action;
            return Arts.Entry(key,key,material,icon,cost,radius,root,recipe,crowds:cross,distance:travel<.5f?-1:1);
        }

        /// <summary>主阵、接续阵共用同一个范围和脉冲，画面按实际半径展开。</summary>
        internal (BasicSpellDefinition,string,SpellRecipe) Ground(string key, InkPattern ink,float radius,
            int pulses,float beat,float end,int cost,int damage,EffectRule extra,int sides=0)
        {
            var recipe=PlacedArt.Course(G.Field,ink,Dye,radius,.42f,beat,pulses,end,sides,
                WorldSpellEffects.Damage(damage,element,repeat:SpellRepeat.EveryEvent),extra);
            return Arts.Entry(key,key,material,icon,cost,radius,root,recipe,control:true,crowds:true);
        }

        /// <summary>护持也要核对本卷依托，保留原来的受术对象、可用性和状态回执。</summary>
        internal (BasicSpellDefinition,string,SpellRecipe) Guard(string key,PixelImage image,
            Action<SpellEffectContext> apply,Func<Actor,bool> eligible,bool aid=false,K result=K.StatusApplied,int cost=5)
        {
            return Require(HeavenArts.Ward(key,key,material,icon,image,4,1.87f,cost,apply,eligible,aid,result));
        }

        /// <summary>身法、护持和调御都保留其原有的受理条件，再问价一次本门依托。</summary>
        internal (BasicSpellDefinition,string,SpellRecipe) Require((BasicSpellDefinition,string,SpellRecipe) art)
        {
            var (spell,_,recipe)=art;
            recipe.Requirement=spell.Id;
            SpellV4Catalog.Traditions.Add(spell.Id,root);
            var ready=spell.Ready;
            spell.Ready=actor=>root.Ready(actor) && (ready?.Invoke(actor) ?? true);
            return (spell,material,recipe);
        }

        /// <summary>假身借本物种的外观与行动。每人同时只能维持一名短命友军。</summary>
        internal (BasicSpellDefinition,string,SpellRecipe) Double(string key,InkPattern image=null)
        {
            var recipe=PlacedArt.Summon(image??I.Mirrors,Dye,()=>AssetManager.actor_library.get("human"));
            return Arts.Entry(key,key,material,icon,9,1.22f,root,recipe);
        }
    }

    private static ArtRoot Root(ArtOffering pay,Func<ActorExtend,bool> learn=null,
        PracticeLine line=PracticeLine.None,bool land=false) =>
        new(line,pay,learn ?? (holder=>pay(holder,false)>0),scroll:true,land:land);

    private static int Cutter(ActorExtend owner,bool spend) =>
        WeaponControlRules.TryResolveWeapon(owner,out _,out _,out var type) && type==WeaponControlCategory.Axe ?
            1 : ArtRoot.Blades(owner,false);

    private static int Muscle(ActorExtend owner,bool spend)
    {
        if (owner.Base is not {data.stamina: >= 4} body || !body.isAlive() || body.is_unconscious) return 0;
        if (spend) body.data.stamina-=4;
        return 1;
    }

    private static int Mind(ActorExtend owner,bool spend)
    {
        var budget=DivineSenseBudgetService.Resolve(owner);
        return budget.TotalLoadCapacity>budget.ReservedLoad &&
            !CombatStatusEffects.HasStatus(owner.Base,StatusEffects.SoulTrauma) ? 1 : 0;
    }

    private static int Homeland(ActorExtend owner,bool spend)
    {
        var actor=owner.Base;
        return actor?.kingdom != null && !ModClass.I.SubWorldManager.IsAway(actor) &&
            actor.current_tile?.zone?.city?.kingdom==actor.kingdom ? 1 : 0;
    }

    /// <summary>一门原术只登记一次。卷册另选可用的阵势、词条和接续条件。</summary>
    internal static IEnumerable<(BasicSpellDefinition Spell,string Material,SpellRecipe Recipe)> Offerings()
    {
        var sword=new School(Root(ArtRoot.Blades,line:PracticeLine.Sword),M.Metal,"iron",E.Iron);
        var sabre=new School(Root(Cutter),M.Fire,"fire",E.IronFire);
        var body=new School(Root(Muscle),M.Earth,"earth",E.Earth);
        var sense=new School(Root(Mind),M.Yang,"pos",new ElementComposition(pos:1));
        var mist=new School(Root(Mind),M.Yin,"neg",E.Neg);
        var realm=new School(Root(Homeland,land:true),M.Earth,"earth",E.IronEarth);
        var star=new School(Root((_,_)=>1),M.Chaos,"entropy",new ElementComposition(entropy:1));
        var stop=ArtFlight.Bind(()=>StatusEffects.Stagger);
        var strip=ArtFlight.Bind(()=>StatusEffects.ArmorBreak);
        var silence=ArtFlight.Bind(()=>StatusEffects.Silence);
        var slow=ArtFlight.Bind(()=>StatusEffects.Slow);
        var daze=ArtFlight.Bind(()=>StatusEffects.Daze);
        var grip=ArtFlight.Bind(()=>StatusEffects.Bound);
        var clear=new EffectRule(K.Actor,HeavenArts.Reveal,SpellRepeat.OncePerTarget,emits:K.StatusCleared);
        var burst=new EffectRule(K.Damage,HeavenArts.Ignite,SpellRepeat.OncePerTarget,emits:K.StatusApplied);

        yield return sword.Edge("river_edge",A.Thrust,G.Blade,I.JadeBlade,.49f,.34f,.71f,.77f,.36f,6,16,strip);
        yield return sword.Ground("sword_tomb",Brushwork.Barrow,2.36f,3,.41f,.61f,9,7,grip);
        yield return sword.Guard("whet_edge",ArtTiles.Sword,Temper,ThunderMightCast.CanStart);
        yield return sword.Edge("chase_sword",A.Shoot,G.Barrage,Brushwork.Swallow,.36f,.26f,.63f,1.48f,.23f,8,7,
            ArtFlight.Move(.72f),count:3);
        yield return sword.Edge("sword_vow",A.Thrust,G.Needle,I.Heart,.37f,.65f,.37f,0,.02f,7,13,silence,true);

        yield return sabre.Edge("ebb_cut",A.Slash,G.Blade,I.Crescent,.84f,.59f,.54f,-.38f,.06f,7,18,
            ArtFlight.Move(.54f),true,1.39f);
        yield return sabre.Ground("part_sea",I.Rend,2.51f,3,.38f,.8f,9,8,SplitBank);
        yield return sabre.Edge("draw_cut",A.Slash,G.Blade,I.Draw,.47f,.13f,.36f,0,.09f,4,10,stop);
        yield return sabre.Edge("break_ranks",A.Heavy,G.Press,I.Draw,.73f,.78f,.72f,0,1.69f,9,22,strip,true);
        yield return sabre.Edge("full_moon",A.Slash,G.ArcSplash,I.Crescent,.56f,.4f,.84f,1.86f,.17f,7,9,burst,true,1.48f,2);

        yield return body.Edge("ridge_fist",A.Unarmed,G.Strike,I.Knuckle,.66f,.38f,.52f,.18f,.1f,5,15,ArtFlight.Move(.81f));
        yield return body.Ground("giant_stride",Brushwork.Heel,2.25f,3,.64f,1,10,7,
            new(K.Actor,effect=>SpellOperations.Lift(effect,.87f,.56f),SpellRepeat.OncePerTarget,emits:K.Arrived));
        yield return body.Guard("gold_bones",ArtTiles.Gauntlet,Brace,a=>!CombatStatusEffects.HasStatus(a,StatusEffects.GuardBlessing));
        yield return body.Ground("ground_palm",Brushwork.Press,1.74f,2,.49f,.61f,5,9,stop);
        yield return body.Edge("iron_shoulder",A.FoldedElbow,G.Strike,I.Knuckle,.92f,.23f,.41f,0,0,6,11,
            new(K.Actor,effect=>SpellOperations.Brake(effect),emits:K.Braked),true);

        yield return sense.Edge("thought_pin",A.Cast,G.Needle,I.Eye,.48f,.37f,.74f,-1.14f,.31f,6,10,silence);
        yield return sense.Ground("open_eyes",I.Hands,2.44f,3,.49f,1,9,4,Drain);
        yield return sense.Edge("thread_pull",A.Pull,G.Lash,I.Filament,.39f,.32f,.67f,.51f,.27f,6,8,ArtFlight.Move(-2.58f));
        yield return sense.Guard("clear_mind",ArtTiles.HawkEye,Purge,a=>true,true,K.StatusCleared);
        yield return sense.Ground("soul_bell",I.Pulses,3.2f,3,.68f,.65f,7,4,clear);

        yield return mist.Edge("butterfly_dream",A.Cast,G.Drift,I.Butterfly,.57f,.48f,1.06f,1.67f,.55f,6,9,daze);
        yield return mist.Ground("mirror_lake",I.Mirrors,2.37f,4,.56f,.88f,8,3,
            HeavenArts.Recall());
        yield return mist.Double("false_body");
        yield return mist.Ground("lost_path",I.Mist,1.85f,3,.46f,1,6,4,new(K.Actor,HeavenArts.Shift,emits:K.Arrived));
        yield return mist.Edge("fog_steps",A.Cast,G.Veil,I.Butterfly,.4f,.31f,1.2f,1.87f,.24f,7,5,
            ArtFlight.Bind(()=>StatusEffects.Weaken),count:3);

        yield return realm.Edge("royal_writ",A.Heavy,G.Seal,I.Seal,.68f,.53f,.83f,.21f,1.63f,7,17,stop);
        yield return realm.Ground("land_seal",I.Rampart,2.54f,4,.45f,.71f,10,6,grip,4);
        yield return realm.Guard("drum_order",ArtTiles.Writ,Rally,ThunderMightCast.CanStart,true);
        yield return realm.Guard("citadel",ArtTiles.StonePost,Fortify,a=>!CombatStatusEffects.HasStatus(a,StatusEffects.GuardBlessing),true);
        yield return realm.Ground("border_flag",I.Flags,2.02f,4,.51f,.66f,7,4,slow,4);

        yield return star.Edge("star_hook",A.Throw,G.Falling,I.Comet,.51f,.46f,.98f,-1.55f,1.17f,6,14,AtNight);
        yield return star.Ground("meteor_shower",I.Shower,2.69f,4,.43f,.53f,10,7,burst);
        yield return star.Edge("north_star",A.Channel,G.Orb,I.Heart,.61f,.37f,.74f,.35f,.61f,6,10,ArtFlight.Move(-1.85f));
        yield return star.Edge("fire_star",A.Heavy,G.Falling,I.Comet,.48f,.61f,.79f,1.08f,1.76f,7,9,burst,false,1.7f,2);
        yield return star.Ground("orbit_well",I.Orbit,2.8f,4,.38f,.8f,8,3,ArtFlight.Move(-1.16f));
    }
}
