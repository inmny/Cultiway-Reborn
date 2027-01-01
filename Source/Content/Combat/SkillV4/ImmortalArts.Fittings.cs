using Cultiway.Content.Persistence;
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
    /// <summary>当前工艺原件只在本人背包中查找。传给下一任后不再响应旧主。</summary>
    private static bool NeedsMending(ActorExtend owner,CultivateMethodAsset course)
    {
        foreach(var item in owner.GetItems())
        {
            if(!item.TryGetComponent(out Heirloom work)||work.Method!=course.id)continue;
            return work.Wear>=Heirloom.Life || item.TryGetComponent(out InscribedDevice gear) &&
                (gear.DamageIndex>=0||gear.Mobile&&gear.Health<1);
        }
        return false;
    }

    /// <summary>试用、正式支付和画面引用相同的原件选择顺序。</summary>
    private static Entity WorkingRelic(ActorExtend owner,bool pay)
    {
        if(owner.HasComponent<ArtifactLoadoutState>())
            foreach(var item in owner.GetOperatingArtifacts())
                if(item.HasComponent<Artifact>())return item;
        foreach(var item in owner.GetItems())
            if(item.IsAvailable() && item.HasComponent<Artifact>() && item.TryGetComponent(out Heirloom original) &&
                original.Method==CultivateMethods.ForgeWay.id && original.Wear<Heirloom.Life)
            {
                if(pay)
                {
                    ref var book=ref item.GetComponent<Heirloom>();
                    book.Uses++;
                    book.Wear++;
                    CraftTradition.Temper(owner,item,1+book.Depth,true);
                }
                return item;
            }
        return default;
    }

    private static int Harness(ActorExtend owner,bool pay)=>WorkingRelic(owner,pay).IsNull?0:1;

    /// <summary>阵眼和移动傀儡按原物、控制人和同场距离查找。已放生、远行、离界、折损的器物不出力。</summary>
    private static Entity Installed(ActorExtend owner,bool mobile,string source=null)
    {
        if(owner.Base==null||ModClass.I.SubWorldManager.IsAway(owner.Base))return default;
        foreach(var item in owner.GetItems())
        {
            if(!item.TryGetComponent(out InscribedDevice gear)||gear.Mobile!=mobile||gear.Owner!=owner.Base.id||
                gear.Autonomous||gear.Broken(0)||source!=null && (!item.TryGetComponent(out WorldSaveIdentity saved) || saved.Id!=source))continue;
            Vector2 foot;
            if(mobile)
            {
                var body=InscribedDevices.Carrier(item,gear.Carrier);
                if(body==null||!body.isAlive()||ModClass.I.SubWorldManager.IsAway(body))continue;
                foot=body.current_position;
            }
            else foot=InscribedDevices.Center(gear.Nodes[0]);
            if((foot-owner.Base.current_position).sqrMagnitude<=144)return item;
        }
        return default;
    }

    private static int Anchored(ActorExtend owner,bool spend)=>Installed(owner,false).IsNull?0:1;
    private static int Driving(ActorExtend owner,bool spend)=>Installed(owner,true).IsNull?0:1;

    private static bool RecallBody(ActorExtend owner,bool pay,Action<Vector2,Vector2?> report)
    {
        var item=Installed(owner,true);
        if(item.IsNull)return false;
        if(pay)
        {
            var carrier=InscribedDevices.Carrier(item,item.GetComponent<InscribedDevice>().Carrier);
            if(carrier==null)return false;
            Vector2 site=carrier.current_position;
            InscribedDevices.Recall(item);
            report(site,owner.Base.current_position);
        }
        return true;
    }

    private static bool ShiftArray(ActorExtend owner,bool pay,Action<Vector2,Vector2?> report)
    {
        var item=Installed(owner,false);
        if(item.IsNull)return false;
        Vector2 site=InscribedDevices.Center(item.GetComponent<InscribedDevice>().Nodes[0]);
        if(!InscribedDevices.Transpose(owner,item,pay))return false;
        if(pay)report(site,InscribedDevices.Center(item.GetComponent<InscribedDevice>().Nodes[0]));
        return true;
    }

    private static void TurnField(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if(cast.Local!=null || cast.PresentAuthor is not { } actor)return;
        var item=Installed(actor.GetExtend(),false);
        if(item.IsNull)return;
        ref var gear=ref item.GetComponent<InscribedDevice>();
        gear.Backward=!gear.Backward;
        gear.PoolBackward=gear.Backward;
        effect.Emit(new(K.Repaired,InscribedDevices.Center(gear.Nodes[0]),item.Pid,1,subject:SpellSubject.Object));
    }

    private static SpellEvent SwapServant(WorldSpellCast cast,Actor master,Vector2 point,string permission)
    {
        var gear=Installed(master.GetExtend(),true);
        if(gear.IsNull)return default;
        var servant=InscribedDevices.Carrier(gear,gear.GetComponent<InscribedDevice>().Carrier);
        return servant!=null && (point-servant.current_position).sqrMagnitude<2.25f
            ? HeavenArts.Exchange(cast,master,servant,permission,false,true) : default;
    }

    /// <summary>合身时绑定原件和装配代次。先放下的左右两角对应左右臂，后两角只承受阵势压力。</summary>
    private static void Seat(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if(cast.Local!=null || cast.PresentAuthor is not { } master)return;
        var item=Installed(master.GetExtend(),true);
        if(item.IsNull)return;
        var pulse=cast.PulseFor(effect.Part);
        WorldSaveIdentity.Key(item);
        pulse.Original=item.GetComponent<WorldSaveIdentity>().Id;
        ref var d=ref item.GetComponent<InscribedDevice>();
        pulse.Revision=d.Revision;
        pulse.Mounts=1;
        pulse.Tools=0;
        for(int i=0;i<=1;i++)
        {
            var tool=InscribedDevices.Tool(d,(DeviceSlot)i);
            if(tool==DeviceTool.Empty)continue;
            pulse.Mounts|=2<<i;
            pulse.Tools|=((int)tool&15)<<(i*4);
        }
        float charge=Math.Min(4,d.Charge);
        if(charge<=0)return;
        d.Charge-=charge;
        d.Spent+=charge;
        effect.Part.Barrier+=charge*2;
        effect.Emit(new(K.ResourceDrained,master.current_position,item.Pid,charge,subject:SpellSubject.Object));
    }

    private static void Unseat(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if(cast.Local!=null||cast.PresentAuthor is not { } master)return;
        var pulse=cast.PulseFor(effect.Part);
        if (string.IsNullOrEmpty(pulse.Original)||pulse.Recent is <0 or >1 || (pulse.Mounts & 2<<pulse.Recent)==0)return;
        var owner=master.GetExtend();
        var item=Installed(owner,true,pulse.Original);
        if (item.IsNull || !item.TryGetComponent(out InscribedDevice d) || d.Revision!=pulse.Revision ||
            d.Fittings==null || d.Fittings[pulse.Recent].IsNull) return;
        var part=d.Fittings[pulse.Recent];
        if(!part.TryGetComponent(out DeviceAttachment mount) || mount.Host!=item || mount.Slot!=pulse.Recent)return;
        // 受击脱件走既有损坏入口。手动换装仍须等在途工单结束。
        InscribedDevices.Unlink(part);
        pulse.Revision=item.GetComponent<InscribedDevice>().Revision;
        pulse.Mounts &= ~(2<<pulse.Recent);
        pulse.Tools &= ~(15<<(pulse.Recent*4));
        effect.Emit(new(K.ResourceDrained,effect.Result.Point,item.Pid,1,subject:SpellSubject.Object));
    }

    private static void Shatter(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if(cast.PresentAuthor is not { } actor||cast.Local!=null)return;
        var item=Installed(actor.GetExtend(),true);
        if(item.IsNull)return;
        InscribedDevices.Recall(item);
        ref var gear=ref item.GetComponent<InscribedDevice>();
        gear.Wear[0]=InscribedDevices.Endurance;
        gear.Health=0;
        gear.Charge=0;
        effect.Emit(new(K.ResourceDrained,effect.Result.Point,item.Pid,1,subject:SpellSubject.Object));
    }

    /// <summary>失去原物或傀儡已经走开就不能引爆。一场只炸一具，也不在同一落点接着炸后主的傀儡。</summary>
    private static Art Detonate(School body)
    {
        var ink=Deliberate(With(body.Ground("burst_doll",I.Fragments,2.51f,1,.61f,.76f,10,42,ArtFlight.Move(3.5f)),
            new(K.Released,Shatter,R.OncePerCast,emits:K.ResourceDrained)));
        ink.Item1.AimRule=(a,t)=>CloseBody(a.GetExtend(),t.Position);
        ink.Item1.AlsoCheckDefaultAim=true;
        return ink;
    }

    private static bool CloseBody(ActorExtend owner,Vector2 point)
    {
        var item=Installed(owner,true);
        if(item.IsNull)return false;
        var carrier=InscribedDevices.Carrier(item,item.GetComponent<InscribedDevice>().Carrier);
        return carrier!=null && (point-carrier.current_position).sqrMagnitude<=2.25f;
    }
}
