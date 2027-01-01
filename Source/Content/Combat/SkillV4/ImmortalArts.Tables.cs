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
    private static IEnumerable<Art> Tables()
    {
        School Cup(bool pour=false)=>Course(()=>CultivateMethods.TeaWay,M.Water,"water",E.Water,
            pour?(a,pay)=>TableArt.Portion(a,CultivateMethods.TeaWay,pay):null);
        var tea=Cup();var brew=Cup(true);
        yield return tea.Edge("draw_spring",A.Pull,G.Orb,I.SpringBud,.49f,.34f,.76f,.84f,.39f,4,8,ArtFlight.Move(-1.52f));
        yield return tea.Edge("snow_brew",A.Cast,G.Falling,I.Snow,.54f,.55f,.81f,-.41f,1.53f,6,9,Delay);
        yield return brew.Guard("clear_tea",T.TeaCup,Purge,Afflicted,true,K.StatusCleared);
        yield return brew.Guard("sweet_return",T.FleckLeaf,Replenish,a=>a.TryGetExtend(out var p)&&p.HasCultisys<Xian>(),
            true,K.ResourceRestored);
        yield return tea.Edge("disperse_haze",A.PalmPush,G.Drift,I.Jasmine,.59f,.41f,.82f,-1.02f,.52f,5,7,Expose,true,1.76f);
        yield return tea.Guard("focus_tea",T.TeaCup,Fortify,Unarmoured,true);
        yield return tea.AtWork("share_tea",T.TeaCup,K.ResourceRestored,(p,pay,serve)=>TableArt.Offer(p,CultivateMethods.TeaWay,true,pay,serve),price:0);
        yield return With(brew.Ground("wash_dust",I.TeaOcean,2.53f,4,.83f,1.24f,8,4,Weak),Triage(10));

        School Dinner(bool use=false)=>Course(()=>CultivateMethods.HearthWay,M.Fire,"fire",E.IronFire,
            use?(a,pay)=>TableArt.Portion(a,CultivateMethods.HearthWay,pay):null);
        var knife=Dinner();var dish=Dinner(true);
        yield return knife.Edge("knife_work",A.Slash,G.Blade,I.Cleaver,.53f,.25f,.68f,-.24f,.37f,4,13,Stagger);
        yield return knife.Edge("cooking_flame",A.Work,G.Orb,I.WokFire,.56f,.36f,.75f,.8f,.62f,5,10,ArtFlight.Bind(()=>StatusEffects.Burn));
        yield return knife.AtWork("split_meal",T.Steamer,K.ResourceRestored,(p,pay,serve)=>TableArt.Offer(p,CultivateMethods.HearthWay,false,pay,serve),price:0);
        yield return dish.Guard("warm_meal",T.Steamer,RestoreVitality(22),Hurt,true,K.Healed);
        yield return dish.Guard("nourish",T.Fruit,Replenish,a=>a.TryGetExtend(out var p)&&p.HasCultisys<Xian>(),
            true,K.ResourceRestored);
        yield return With(knife.Edge("taste_venom",A.Throw,G.Needle,I.Taster,.43f,.28f,.79f,-.64f,.47f,5,9,Weak),
            new(K.Damage,CleanSelf,R.OncePerCast,emits:K.StatusCleared));
        yield return knife.AtWork("feast",T.Steamer,K.ResourceRestored,(p,pay,serve)=>TableArt.Offer(p,CultivateMethods.HearthWay,true,pay,serve),price:0);
        yield return With(dish.Ground("hundred_flavours",I.Feast,2.89f,5,.58f,.86f,9,4,ArtFlight.Move(1.72f)),Triage(14));

        School Vintage(bool drink=false,string share=null)=>Course(()=>CultivateMethods.VintageWay,M.Water,"water",E.Water,
            (a,pay)=>TableArt.Portion(a,CultivateMethods.VintageWay,pay,drink),share);
        var wine=Vintage();
        var sober=Course(()=>CultivateMethods.VintageWay,M.Yang,"pos",E.Water);
        var reeling=Course(()=>CultivateMethods.VintageWay,M.Fire,"fire",E.IronFire,
            (p,_)=>TableArt.Wine(p)>.01?1:0);
        yield return wine.Edge("wine_arrow",A.Throw,G.Needle,I.SpiritJet,.53f,.34f,.81f,.82f,.32f,5,14,Delay);
        yield return Vintage(share:"v4.wine_arrow").Ground("wine_fog",I.WineSea,2.96f,5,.63f,1.09f,9,4,Daze);
        var step=reeling.Travel("drunk_step",I.WineTrail,.81f,1.14f,Landing);
        ArtRoot.For(step.Item3).Sway=a=>Mathf.Min(1.45f,.23f*(float)TableArt.Wine(a))*((a.Base.id&1)==0?1:-1);
        yield return step;
        yield return wine.Edge("light_wine",A.PalmPush,G.Lash,I.BurningSpirit,.78f,.53f,.74f,-.59f,.14f,6,16,
            ArtFlight.Bind(()=>StatusEffects.Burn),true,1.5f);
        yield return reeling.Edge("drunk_fist",A.FoldedElbow,G.Strike,I.Intoxicated,.71f,.46f,.63f,1.91f,.44f,5,17,ArtFlight.Move(2.24f));
        yield return sober.Guard("sober",T.TeaCup,Sober,a=>TableArt.Wine(a.GetExtend())>.01||Afflicted(a),false,K.StatusCleared);
        yield return Deliberate(Vintage(true).Guard("inebriate",T.Ferment,Rally,a=>true));
        yield return reeling.Guard("hold_wine",T.Ferment,Brace,Unarmoured);

        var silk=Course(()=>CultivateMethods.LoomWay,M.Metal,"iron",E.Iron);
        var robe=Course(()=>CultivateMethods.LoomWay,M.Wood,"wood",E.Wood,Silk);
        yield return silk.Edge("draw_silk",A.Pull,G.Lash,I.Spool,.48f,.36f,.73f,.73f,.26f,5,9,Delay);
        yield return silk.Edge("entwine",A.Cast,G.Drift,I.Skein,.59f,.47f,.84f,-1.18f,.38f,6,7,Bind,true,1.24f,2);
        yield return silk.Wall("weave_shield",I.Warp,.37f,3.61f,21);
        yield return FromDesk(silk,()=>CultivateMethods.LoomWay,"mend_robe",T.Robe,K.Repaired,
            (a,_)=>NeedsMending(a,CultivateMethods.LoomWay));
        yield return silk.Edge("flying_shuttle",A.Throw,G.Blade,I.Shuttle,.46f,.28f,.5f,.19f,.28f,5,14,Stagger);
        yield return With(silk.Edge("cut_thread",A.Slash,G.Blade,I.ThreadCut,.46f,.37f,.62f,-.69f,.07f,7,12,SplitBank),
            new(K.Damage,Dispute,R.OncePerCast,emits:K.ObjectContact));
        yield return silk.Network("weave_net",I.Brocade,2.98f,.96f,.69f,5,Bind,24);
        yield return robe.Guard("heaven_robe",T.Robe,Shroud,Unarmoured);
    }

    /// <summary>酒醒立即清账。接下来的醉步、醉拳会重新问价。</summary>
    private static void Sober(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        if(cast.PresentAuthor is not { } actor)return;
        var person=actor.GetExtend();
        double heat=TableArt.Wine(person);
        if(heat>0)
        {
            ArtCourse.Read(person,CultivateMethods.VintageWay.id).TipsyUntil=0;
            e.Emit(new(K.StatusCleared,cast.Foot,cast.LocalCaster?.Id??actor.id,(float)heat));
        }
        Purge(e);
    }

    private static void CleanSelf(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        if(cast.PresentAuthor is { } actor && CombatStatusEffects.RemoveStatusResult(actor,StatusEffects.Poison).Changed)
            e.Emit(new(K.StatusCleared,cast.Foot,cast.LocalCaster?.Id??actor.id,1));
    }

    private static void Replenish(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        var guest=new SpellOperations.Recipient(cast,e.Result.Target);
        if(!guest.Alive||guest.Person==null)return;
        float gain=CombatResourceEffects.RestoreWakan(guest.Person,16);
        if(gain>0)e.Emit(new(K.ResourceRestored,guest.Foot,guest.Id,gain));
    }

    private static int Silk(ActorExtend owner,bool spend)
    {
        foreach(var cloth in owner.GetItems())
            if (cloth.TryGetComponent(out Heirloom record) && record.Method==CultivateMethods.LoomWay.id &&
                record.Wear<Heirloom.Life && record.Guard>0 && owner.IsArtifactEquipped(cloth))
            {
                if(spend)cloth.GetComponent<Heirloom>().Guard=Math.Max(0,record.Guard-3);
                return 1;
            }
        return 0;
    }
}
