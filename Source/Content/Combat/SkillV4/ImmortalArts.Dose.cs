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
    /// <summary>只取在手、可用、无其他工单的普通原件。实名作品、抵押品与封存用料不作耗材。</summary>
    private static bool Loose(Entity item) => item.IsAvailable() && !item.HasComponent<Heirloom>() &&
        !item.HasComponent<SectTreasureLoan>() && !item.HasComponent<DeviceAttachment>() &&
        !item.Tags.HasAny(Tags.Get<TagPendingConsumable,TagConsumed,TagRecycle>()) && !Autonomy.SupplyOrders.Reserved(item);

    /// <summary>问价不改物。只在出手时销掉实际点过的那一件，多张齐发按手中张数给出阵位。</summary>
    private static int SingleUse(ActorExtend owner,bool pay,Func<Entity,bool> qualifies,int limit=1)
    {
        int supply=0;
        Entity first=default;
        foreach(var item in owner.GetItems())
        {
            if(!qualifies(item)||!Loose(item))continue;
            if(supply==0)first=item;
            if(++supply>=limit || pay)break;
        }
        if(pay && supply>0)
        {
            Testing.SimulationLab.Active?.Used(first,"consume");
            first.AddTag<TagConsumed>();
            first.DeleteEntity();
        }
        return supply;
    }

    private static int Remedy(ActorExtend owner,bool pay) => SingleUse(owner,pay,Clinic.Remedy);
    private static int WrittenPaper(ActorExtend owner,bool pay) => SingleUse(owner,pay,
        i=>i.HasComponent<Talisman>() && !i.HasComponent<InscribedDevice>(),15);

    /// <summary>库存只提供发射上限。每张离手单独扣，不再从第一张的回执免费展开后面所有的符兵。</summary>
    private static Art Manuscripts(Art art)
    {
        var root=ArtRoot.For(art.Item3);
        root.Each=true;
        root.Array=(_,amount)=>amount<2?null:new SpellSwarm
        {
            From=SwarmLayout.Ranks,To=SwarmLayout.Wings,Bond=SwarmBond.Train,
            Beat=83,Window=(amount-1)*83,Wave=Math.Min(amount,3),Spacing=154,
            Extent=10,Shift=410,Distribute=true
        };
        return art;
    }

    /// <summary>化丹仍由原丹决定脉冲、余毒和回访。只选单纯的定时伤药。</summary>
    private static SpellEvent UseDose(WorldSpellCast cast,Actor actor,Vector2 point,string permission)
    {
        if(!Hurt(actor))return default;
        var person=actor.GetExtend();
        var item=person.GetItems().FirstOrDefault(s=>Clinic.Remedy(s)&&Loose(s));
        return !item.IsNull && person.TryConsumeElixir(item) ? new(K.ResourceRestored,actor.current_position,actor.id,1,from:point) : default;
    }

    /// <summary>金针、药雾和回阳同用真实落点。每拍优先照顾最近一名伤者，查找只在本次施放的场景内。</summary>
    private static EffectRule Triage(float amount,K trigger=K.Released|K.Pulse,float reach=0) =>
        new(trigger, e=>
        {
            var cast=(WorldSpellCast)e.World;
            if (trigger==K.Expired && (e.Part.HasHitActor || WorldSpellEffects.Returns(e.Part.Recipe) ||
                e.Result.Point.z>.1f || Vector2.Distance(e.Result.Point,e.Part.Step.Aim)>.4f))return;
            var (id,foot)=WorldSpellEffects.ClosestFriend(cast,e.Result.Point,16,reach>0?reach:e.Part.Volume.Half.x,Hurt);
            if(id==0||!GroundCoverageV4.Clear(cast,e.Result.Point,foot))return;
            new SpellOperations.Recipient(cast,id).Restore(e,amount,foot);
        },emits:K.Healed);

    private static bool Injured(Actor a)=>CombatStatusEffects.HasStatus(a,StatusEffects.Slow) ||
        CombatStatusEffects.HasStatus(a,StatusEffects.Bound) || a.hasTrait("crippled");

    private static void SetBone(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        var patient=new SpellOperations.Recipient(cast,e.Result.Target);
        if(!patient.Alive)return;
        SpellOperations.Affect(e,"slow",0,a=>CombatStatusEffects.RemoveStatusResult(a,StatusEffects.Slow));
        SpellOperations.Affect(e,"bound",0,a=>CombatStatusEffects.RemoveStatusResult(a,StatusEffects.Bound));
        if (cast.Local==null && patient.Person is { } body && body.hasTrait("crippled"))
        {
            body.removeTrait("crippled");
            if(!body.hasTrait("crippled"))e.Emit(new(K.StatusCleared,patient.Foot,patient.Id,1));
        }
        patient.Restore(e,8,patient.Foot);
    }

    private static void CleanVenom(SpellEffectContext e)=>
        SpellOperations.Affect(e,"poison",0,a=>CombatStatusEffects.RemoveStatusResult(a,StatusEffects.Poison));

    private static void Lend(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        var ally=new SpellOperations.Recipient(cast,e.Result.Target);
        if(!ally.Alive||ally.Person==null||cast.PresentAuthor is not { } actor||ally.Person==actor)return;
        float amount=CombatResourceEffects.TransferWakan(actor,ally.Person,12);
        if(amount<=0)return;
        e.Emit(new(K.ResourceDrained,cast.Foot,cast.LocalCaster?.Id??actor.id,amount));
        e.Emit(new(K.ResourceRestored,ally.Foot,ally.Id,amount));
    }
}
