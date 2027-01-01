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
    /// <summary>没有养成余韵前只能用指力，失拍期间不能再奏。</summary>
    private static int Play(ActorExtend owner,bool spend)
    {
        if (!PracticeResponse.Current(owner,out var tune) || tune.Recovery>0) return 0;
        return tune.Reserve>0 ? ArtRoot.Chord(owner,spend) : Exert(owner,spend,4);
    }

    private static int Snap(ActorExtend owner,bool spend)
    {
        if (!PracticeResponse.Current(owner,out var tune) || tune.Recovery>0 || tune.Reserve<=0) return 0;
        if (spend)
        {
            tune.Reserve=0;
            tune.Recovery=Math.Max(1,tune.Period*.5);
            tune.Retuning=0;
            tune.Shocks++;
        }
        return 1;
    }

    /// <summary>移出一拍给同声者。受惊者可提前复拍，已经独修的对象不接。</summary>
    private static void Answer(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        var target=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (!target.Alive || target.Person is not { } ally || ally==cast.PresentAuthor ||
            !ally.TryGetExtend(out var other) || !PracticeResponse.Current(other,out var tune) || tune.Choice<0) return;
        if (tune.Recovery>0)
        {
            tune.Recovery=Math.Max(0,tune.Recovery-1);
            if (tune.Recovery==0) tune.Resumed++;
            effect.Emit(new(K.ResourceRestored,target.Foot,target.Id,1));
        }
        else if (tune.Reserve<CultivateMethods.PineChord.Rhythm.Response.Capacity(other.GetCultisys<Xian>().CurrLevel))
        {
            tune.Reserve++;
            effect.Emit(new(K.ResourceRestored,target.Foot,target.Id,1));
        }
        Fortify(effect);
    }

    /// <summary>割让自己的一个阵位才有回报。对手也能在这个位置得利。</summary>
    private static SpellEvent WithdrawLink(WorldSpellCast cast,Actor unit,Vector2 point,string permission)
    {
        if (!Hurt(unit)||!cast.Contest(point,true,2,2,out var edge)) return default;
        float amount=SpellOperations.Heal(unit,13);
        return new(K.Healed,unit.current_position,unit.id,amount,from:edge);
    }

    private static void Dispute(SpellEffectContext effect)
    {
        if (((WorldSpellCast)effect.World).Contest(effect.Result.Point,false,2.65f,5,out var edge))
            effect.Emit(new(K.ObjectContact,edge,amount:5,subject:SpellSubject.Object));
    }

    /// <summary>铺卷本身是战场。留下原卷另需现场材料、余墨、书版和一个可用的原址。</summary>
    private static void OpenWork(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.PresentAuthor is not { } actor || cast.Local!=null || ModClass.I.SubWorldManager.IsAway(actor) ||
            !OpportunityWorld.Current.Inscribe(actor.GetExtend(),true,true)) return;
        effect.Emit(new(K.Repaired,actor.current_position,actor.id,1));
    }

    private static int Travelled(ActorExtend owner,bool spend)
    {
        var note=WayInsight.Read(owner);
        return note is {Legs:>0} && OpportunityWorld.Station(owner.Base,out var land,out _) && land.Id==note.Space ? 1 : 0;
    }

    private static SpellEvent BackToCamp(WorldSpellCast cast,Actor actor,Vector2 point,string permission)
    {
        if (WayInsight.Read(actor.GetExtend()) is not {Legs:>0,Space:0} note || !VoidStepCast.CanStand(actor)) return default;
        var home=World.world.GetTile(note.X,note.Y);
        if (!GroundCoverageV4.OpenGround(home) || !cast.Allows(home,permission) || !HeavenArts.Vacant(home)) return default;
        Vector2 from=actor.current_position, to=GroundCoverageV4.Centre(home);
        if ((from-to).sqrMagnitude<1) return default;
        HeavenArts.Move(actor,to);
        return new(K.Arrived,to,actor.id,Vector2.Distance(from,to),from:from);
    }

    /// <summary>只把实际收到的气血从原人扣去。不能用同一张身体给自己移伤。</summary>
    private static void ShareLife(SpellEffectContext effect,float fraction)
    {
        var cast=(WorldSpellCast)effect.World;
        var target=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (cast.PresentAuthor is not { } donor || !target.Alive || target.Person==donor || !cast.Allows(target.Foot)) return;
        int limit=Math.Min(donor.getHealth()-1,(int)(donor.getHealth()*fraction));
        if(limit<1)return;
        float actual=SpellOperations.Heal(target.Person,limit,target.Body,cast.Now);
        if(actual<=0)return;
        int paid=Math.Min(donor.getHealth()-1,Mathf.CeilToInt(actual));
        donor.changeHealth(-paid);
        Sync(donor);
        effect.Emit(new(K.ResourceDrained,cast.Foot,cast.LocalCaster?.Id??donor.id,paid));
        effect.Emit(new(K.Healed,target.Foot,target.Id,actual));
    }
}
