using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Content.Persistence;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using Store=Cultiway.Content.Artifacts.ArtifactStorageOperations;
using K=Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class ImmortalArts
{
    /// <summary>记录离手那件器物的长期编号。出手以后改佩另一件也不能代收或代付。</summary>
    private static void BindRelic(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        if (cast.PresentAuthor is not { } actor || !actor.TryGetExtend(out var owner)) return;
        var item=WorkingRelic(owner,false);
        if (item.IsNull) return;
        WorldSaveIdentity.Key(item);
        e.Part.Pledge=item.GetComponent<WorldSaveIdentity>().Id;
    }

    /// <summary>只取真器的承受量。余电留在器上，满了就不再借力。</summary>
    private static bool StoreForce(SpellEffectContext e,ActorExtend owner,bool pay)
    {
        var item=WorkingRelic(owner,false);
        if (item.IsNull || !item.TryGetComponent(out WorldSaveIdentity seal) ||
            e.Part.Pledge==null || seal.Id!=e.Part.Pledge ||
            !item.TryGetComponent(out ArtifactStorageState storage) ||
            Store.GetAmount(storage,Store.Thunder)>=18 || e.Result.Amount<=0) return false;
        if (!pay) return true;
        ref var vessel=ref item.GetComponent<ArtifactStorageState>();
        Store.Configure(ref vessel,Store.Thunder,18);
        float amount=Store.Store(ref vessel,Store.Thunder,Mathf.Min(6,e.Result.Amount*.25f));
        if (amount<=0) return false;
        CraftTradition.Temper(owner,item,1,true);
        e.Emit(new(K.ResourceRestored,((WorldSpellCast)e.World).Foot,item.Pid,amount,subject:SpellSubject.Object));
        return true;
    }

    /// <summary>同一件器物下回实触才放电。空发、失器与转交均不从旧主人身上支取。</summary>
    private static void Discharge(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        if (cast.PresentAuthor is not { } actor ||
            !new SpellOperations.Recipient(cast,e.Result.Target).Alive) return;
        var item=WorkingRelic(actor.GetExtend(),false);
        if (item.IsNull || !item.TryGetComponent(out WorldSaveIdentity seal) ||
            e.Part.Pledge==null || seal.Id!=e.Part.Pledge ||
            !item.TryGetComponent(out ArtifactStorageState storage) ||
            Store.GetAmount(storage,Store.Thunder)<=0) return;
        float amount=Store.Take(ref item.GetComponent<ArtifactStorageState>(),Store.Thunder,6);
        e.Emit(new(K.ResourceDrained,e.Result.Point,item.Pid,amount,subject:SpellSubject.Object));
        WorldSpellEffects.ApplyDamage(e,amount,ElementComposition.Static.Lightning);
        cast.Visuals?.After(Brushwork.LooseCharge,new InkPose(InkPose.Project(e.Result.Point),e.Part.Frame.Forward,
            e.Part.Frame.Side,0,0,.6f+amount*.15f,e.Part.Step.Index,ground:e.Result.Point.y,working:1),Pigment.Arc,.41f,3);
    }

    /// <summary>将阵眼交给确实在场且归本人驾驭的机关。不可越墙遥借。</summary>
    private static bool CarryPost(SpellEffectContext e,ActorExtend owner,bool pay)
    {
        var cast=(WorldSpellCast)e.World;
        var item=Installed(owner,true);
        if (cast.Local!=null || item.IsNull || !item.TryGetComponent(out InscribedDevice gear) ||
            InscribedDevices.Carrier(item,gear.Carrier) is not { } body || !cast.Allows(body.current_position) ||
            !GroundCoverageV4.Clear(cast,cast.Foot,body.current_position,true)) return false;
        if(!pay)return true;
        WorldSaveIdentity.Key(item);
        var pulse=cast.PulseFor(e.Part);
        pulse.Original=item.GetComponent<WorldSaveIdentity>().Id;
        pulse.Carrier=body.id;
        pulse.Device=item;
        pulse.Revision=gear.Revision;
        e.Part.Frame=e.Part.FrameAt(body.current_position,e.Part.Frame.Age);
        e.Emit(new(K.Arrived,body.current_position,body.id,1,from:e.Part.Step.Origin));
        return true;
    }

    /// <summary>阵脚、碰撞与受击使用同一时刻的身体坐标。断契、重装、易主或离界时散阵。</summary>
    internal static Vector3 Carried(WorldSpellCast cast,SpellInstance part,FieldPulse pulse,Vector3 planned)
    {
        if (cast.Local==null && cast.PresentAuthor is { } actor && actor.isAlive())
        {
            if (pulse.Device.IsNull && pulse.Original!=null)
                pulse.Device=Installed(actor.GetExtend(),true,pulse.Original);
            var item=pulse.Device;
            if (!item.IsNull && item.TryGetComponent(out InscribedDevice gear) && gear.Owner==actor.id &&
                gear.Mobile && !gear.Autonomous && !gear.Broken(0) && gear.Revision==pulse.Revision &&
                gear.Carrier==pulse.Carrier && InscribedDevices.Carrier(item,pulse.Carrier) is { } body &&
                body.isAlive() && !ModClass.I.SubWorldManager.IsAway(body) &&
                (body.current_position-actor.current_position).sqrMagnitude<=144 && cast.Allows(body.current_position))
                return body.current_position;
        }
        part.Ended=true;
        part.Barrier=0;
        return part.Frame.Position;
    }
}
