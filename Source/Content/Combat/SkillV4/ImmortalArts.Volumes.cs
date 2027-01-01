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
    /// <summary>按门路添入可独立授受的原术。四代目录继续负责命名、编法、许可和支付。</summary>
    internal static IEnumerable<(BasicSpellDefinition Spell,string Material,SpellRecipe Recipe)> Volumes()
    {
        foreach (var art in Schools()) yield return art;
        foreach (var art in Paths()) yield return art;
        foreach (var art in Humanities()) yield return art;
        foreach (var art in Craft()) yield return art;
        foreach (var art in Living()) yield return art;
        foreach (var art in Tables()) yield return art;
        foreach (var art in Signs()) yield return art;
        foreach (var art in Workshops()) yield return art;
        foreach (var art in Trading()) yield return art;
        foreach (var art in Bestiary()) yield return art;
        foreach (var art in Colleges()) yield return art;
        foreach (var art in Orders()) yield return art;
    }

    /// <summary>多枚待发法体围身。保留真实挡力、离手次序和独立发射，不另做碰撞检测。</summary>
    private static Art CircleGuard(Art art, int count, int interval, float radius)
    {
        var recipe = art.Item3;
        var slots = new SpellSlot[count];
        for (int j = 0; j < count; j++) slots[j] = new SpellSlot(0, 0, 0, j * interval);
        recipe.GuardsOpening = true;
        recipe.Arrangement = new SpellArrangement { Mode = SpellArrangementMode.Ring, RingRadius = radius, Slots = slots };
        recipe.Count = count;
        return art;
    }

    /// <summary>需要玩家决定牺牲、毁物或解约的法术不参与自主选招。</summary>
    private static Art Deliberate(Art art)
    {
        art.Item1.Channel = ActiveAbilityChannel.World;
        art.Item1.AiWeight = static (_,_) => 0;
        return art;
    }

    /// <summary>以一组共用的身份、费用和瞄准规则组合身法与临身作用。</summary>
    private sealed partial class School
    {
        /// <summary>身法沿用原版路径、落脚和主体控制权。</summary>
        internal Art Travel(string key, InkPattern ink, float seconds, float arc, params EffectRule[] landing) =>
            Require(HeavenArts.Step(key, key, material, icon, .19f, seconds, arc, ink, landing));

        /// <summary>待发时护身，出手时各自沿本阵位飞行。</summary>
        internal Art Screen(string key, InkPattern ink, int count, int delay, float ring, int damage, EffectRule effect) =>
            CircleGuard(Edge(key,A.Channel,G.Orb,ink,.44f,.78f,.81f,-.43f,.45f,7,damage,effect),count,delay,ring);

        /// <summary>天赋和日用术也走到场、复核、交割、付费的共同入口。</summary>
        internal Art Work(string key, PixelImage tile, K receipt, HeavenArts.Change perform,float price=4,
            HeavenArts.Process process=null) =>
            Require(HeavenArts.Work(key,key,material,icon,tile,receipt,perform,price,process));
    }

    /// <summary>消耗角色的真实体力，满额方可起手。</summary>
    private static int Exert(ActorExtend owner, bool pay, int amount)
    {
        if (owner.Base?.data == null || owner.Base.data.stamina < amount || owner.Base.is_unconscious) return 0;
        if (pay) owner.Base.data.stamina -= amount;
        return 1;
    }

    /// <summary>控场真实生效时附带的短暂代价。</summary>
    private static void CostLife(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        if (cast.PresentAuthor is not { } actor) return;
        int cost = Math.Min(actor.getHealth()-1,Math.Max(1,actor.getHealth()/5));
        if (cost <= 0) return;
        actor.changeHealth(-cost);
        Sync(actor);
        effect.Emit(new(K.ResourceDrained,cast.Foot,cast.LocalCaster?.Id??actor.id,cost));
    }

    /// <summary>落地后的步速或脱身因子，和普通祝福共享状态期限。</summary>
    private static readonly EffectRule Landing = new(K.Arrived,HeavenArts.Accelerate,emits:K.StatusApplied);

    /// <summary>给本人或受护者加持。只承认本人当前缺少的生命。</summary>
    private static void Soothe(SpellEffectContext effect, float amount)
    {
        var cast = (WorldSpellCast)effect.World;
        var target = new SpellOperations.Recipient(cast,effect.Result.Target);
        if (target.Alive) target.Restore(effect,amount,target.Foot);
    }

    /// <summary>普通修士的七条道路。不同用途各有独立的原术，不从一张攻击配方换名字。</summary>
    private static IEnumerable<Art> Schools()
    {
        var sword = new School(Root(ArtRoot.Blades,line:PracticeLine.Sword),M.Metal,"iron",E.Iron);
        var sabre = new School(Root(Cutter),M.Fire,"fire",E.IronFire);
        var body = new School(Root(Muscle),M.Earth,"earth",E.Earth);
        var sense = new School(Root(Mind),M.Yang,"pos",new ElementComposition(pos:1));
        var mist = new School(Root(Mind),M.Yin,"neg",E.Neg);
        var realm = new School(Root(Homeland,land:true),M.Earth,"earth",E.IronEarth);
        var star = new School(Root((_,_)=>1),M.Chaos,"entropy",new ElementComposition(entropy:1));
        var stop = ArtFlight.Bind(()=>StatusEffects.Stagger);
        var bind = ArtFlight.Bind(()=>StatusEffects.Bound);
        var mute = ArtFlight.Bind(()=>StatusEffects.Silence);
        var disarm = ArtFlight.Bind(()=>StatusEffects.Weaken);
        var strip = ArtFlight.Bind(()=>StatusEffects.ArmorBreak);
        var daze = ArtFlight.Bind(()=>StatusEffects.Daze);

        yield return sword.Edge("jian_qi",A.Slash,G.Blade,I.WaveBlade,.55f,.18f,.54f,-.21f,.12f,4,11,strip,true);
        yield return sword.Screen("sword_guard",I.JadeBlade,4,320,1.34f,4,ArtFlight.Move(.72f));
        var prison=sword.Ground("sword_prison",Brushwork.Stockade,2.4f,4,.43f,.51f,7,3,bind,4);
        PlacedArt.Link(prison.Item3,24,2);
        yield return prison;
        yield return sword.Edge("sword_draw",A.Pull,G.Lash,I.FlyingCord,.39f,.4f,.72f,.89f,.31f,6,9,ArtFlight.Move(-2.15f));
        yield return sword.Travel("sword_ride",I.SwordBoard,.53f,2.07f,Landing);
        var tribute=new School(new ArtRoot(PracticeLine.Sword,ArtRoot.RelinquishBlade,
            owner=>ArtRoot.Blades(owner,false)>0,scroll:true){Voluntary=true},M.Metal,"iron",E.Iron);
        var broken = tribute.Edge("sunder_heart",A.Heavy,G.Barrage,Brushwork.Splinter,.62f,.72f,.69f,1.4f,1,11,13,stop,true,1.2f,4);
        yield return Deliberate(With(broken,new(K.Released,CostLife,R.OncePerCast,emits:K.ResourceDrained)));

        yield return sabre.Edge("sabre_might",A.Slash,G.ArcSplash,I.Draw,.75f,.44f,.81f,1.25f,.18f,6,14,SplitBank,true,1.64f);
        yield return sabre.Travel("no_retreat",I.Crescent,.25f,.73f,HeavenArts.Wake(2.2f,HeavenArts.Ignite));
        yield return sabre.Ground("sever_stream",I.Cleft,2.13f,3,.39f,.62f,7,6,
            new(K.Actor,e=>SpellOperations.Brake(e),R.OncePerTarget,emits:K.Braked));
        yield return sabre.Screen("sheath_guard",I.Crescent,2,580,1.17f,8,stop);

        yield return body.Edge("stone_lift",A.Heavy,G.Press,I.ShaleFist,.79f,.54f,.77f,.32f,1.63f,8,19,
            new(K.Actor,e=>SpellOperations.Lift(e,.8f,.53f),R.OncePerTarget,emits:K.Arrived));
        yield return body.Guard("body_guard",T.Lamellar,Fortify,Unarmoured);
        yield return body.Guard("mountain_frame",T.Gauntlet,Enlarge,
            a=>!CombatStatusEffects.HasStatus(a,StatusEffects.Towering),cost:8);
        yield return body.Travel("earth_step",I.Quake,.43f,1.48f,HeavenArts.Wake(1.98f,
            e=>SpellOperations.Affect(e,"stagger",.73f,a=>CombatStatusEffects.ApplyStatusResult(a,StatusEffects.Stagger,.73f,((WorldSpellCast)e.World).PresentAuthor))));
        yield return body.Edge("reverse_elbow",A.FoldedElbow,G.Strike,I.Knuckle,.81f,.14f,.27f,-.86f,.06f,4,12,ArtFlight.Move(2.3f));

        yield return sense.Ground("watch_sense",I.Torch,3.45f,2,.91f,1,4,2,
            new(K.Actor,HeavenArts.Reveal,R.OncePerTarget,emits:K.StatusCleared));
        yield return sense.Edge("hands_free",A.Pull,G.Orb,I.OpenPalm,.51f,.37f,.7f,-.62f,.2f,5,10,ArtFlight.Move(2.1f),true);
        yield return sense.Edge("sense_duel",A.Cast,G.Needle,I.Glint,.38f,.31f,.55f,.37f,.14f,6,9,mute);
        yield return sense.Screen("inner_wall",I.Eye,3,480,1.24f,3,Drain);

        yield return mist.Ground("mute_world",I.Veils,2.93f,3,.66f,.89f,6,3,mute);
        yield return mist.Edge("snow_blind",A.Throw,G.Veil,I.Eyelid,.52f,.31f,.81f,.76f,.52f,5,8,daze);
        yield return mist.Travel("shadow_cross",I.Butterfly,.41f,1.41f,new EffectRule(K.Arrived,Hide,emits:K.StatusApplied));
        yield return mist.Ground("five_haze",I.Petals,2.57f,5,.49f,.45f,9,4,disarm,5);

        yield return realm.Guard("oath_guard",T.JadeSeal,Shroud,Unarmoured);
        yield return realm.Ground("ordered_ranks",I.Phalanx,2.75f,3,.68f,.71f,8,7,SplitBank);
        yield return realm.Edge("conscript",A.Channel,G.Seal,I.Standard,.51f,.54f,.79f,1.04f,.69f,5,11,bind);
        yield return realm.Edge("return_flag",A.Throw,G.Barrage,I.Standard,.59f,.48f,.73f,-1.34f,.27f,7,8,
            ArtFlight.Move(-1.33f),count:2);

        yield return star.Edge("starlight",A.Shoot,G.Needle,I.Streak,.37f,.23f,.55f,.18f,.62f,4,12,
            new(K.Actor,HeavenArts.Reveal,R.OncePerTarget,emits:K.StatusCleared),true);
        yield return star.Screen("pale_orbit",I.Comet,5,239,1.6f,4,AtNight);
        yield return star.Edge("shooting_star",A.Heavy,G.Falling,I.Bolide,.63f,.55f,.74f,-1.27f,1.81f,8,17,stop,false,1.54f);
        yield return star.Travel("sidereal",I.Orbit,.37f,1.03f,Landing);
    }
}
