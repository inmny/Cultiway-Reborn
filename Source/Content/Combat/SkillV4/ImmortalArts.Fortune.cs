using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class ImmortalArts
{
    /// <summary>消耗个人可用余额，不代抽转机，不挪用组织和地脉。</summary>
    private static int SpendLuck(ActorExtend owner,bool pay)
    {
        var q=Qiyun.Read(owner,out _);
        if (q.Value<2) return 0;
        if (pay)
        {
            q.Value-=2;
            q.Spent+=2;
            owner.GetOrAddComponent<Qiyun>()=q;
        }
        return 1;
    }

    /// <summary>厄运不凭空消失，同一笔只移交两端都能容纳的数量。</summary>
    private static float TransferDebt(ActorExtend source,ActorExtend receiver,float limit)
    {
        if (source==null || receiver==null || source.Base==receiver.Base) return 0;
        var from=Qiyun.Read(source,out _);
        var to=Qiyun.Read(receiver,out _);
        float shift=Mathf.Min(limit,from.Burden,100-to.Burden);
        if (shift<=0) return 0;
        from.Burden-=shift;
        to.Burden+=shift;
        source.GetOrAddComponent<Qiyun>()=from;
        receiver.GetOrAddComponent<Qiyun>()=to;
        return shift;
    }

    private static void ReadDebt(SpellEffectContext effect)
    {
        HeavenArts.Reveal(effect);
        var cast=(WorldSpellCast)effect.World;
        var target=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (!target.Alive || target.Person is not { } actor || Qiyun.Read(actor.GetExtend(),out _).Burden<=0) return;
        SpellOperations.Affect(effect,"slow",2,a=>CombatStatusEffects.ApplyStatusResult(a,StatusEffects.Slow,2,cast.PresentAuthor));
    }

    private static void MarkDebt(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        var target=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (!target.Alive || target.Person is not { } actor || actor==cast.PresentAuthor) return;
        var owner=actor.GetExtend();
        var q=Qiyun.Read(owner,out _);
        float added=Mathf.Min(2,100-q.Burden);
        if (added<=0) return;
        q.Burden+=added;
        owner.GetOrAddComponent<Qiyun>()=q;
        effect.Emit(new(K.ResourceDrained,target.Foot,target.Id,added));
    }

    private static void TakeLuck(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        var target=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (!target.Alive || target.Person is not { } b || cast.PresentAuthor is not { } a || a==b || !cast.Allows(cast.Foot)) return;
        var self=a.GetExtend();
        var foe=b.GetExtend();
        var q=Qiyun.Read(self,out float cap);
        var other=Qiyun.Read(foe,out _);
        float take=Mathf.Min(4,cap-q.Value,other.Value,100-q.Burden);
        if (take<=0) return;
        other.Value-=take;
        q.Value+=take;
        q.Burden+=take;
        foe.GetOrAddComponent<Qiyun>()=other;
        self.GetOrAddComponent<Qiyun>()=q;
        effect.Emit(new(K.ResourceDrained,target.Foot,target.Id,take));
        effect.Emit(new(K.ResourceRestored,cast.Foot,cast.LocalCaster?.Id??a.id,take,from:target.Foot));
    }

    private static void PassDebt(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        var target=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (!target.Alive || target.Person is not { } b || cast.PresentAuthor is not { } a || !cast.Allows(cast.Foot)) return;
        float shifted=TransferDebt(a.GetExtend(),b.GetExtend(),5);
        if (shifted>0) effect.Emit(new(K.ResourceDrained,target.Foot,target.Id,shifted,from:cast.Foot));
    }

    private static bool CanShoulder(Actor a)
    {
        var owner=a.GetExtend();
        return OpportunityWorld.Current.WardOf(owner) is { } pupil && Qiyun.Read(pupil,out _).Burden>0 &&
            Qiyun.Read(owner,out _).Burden<100;
    }

    private static void Shoulder(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.PresentAuthor is not { } a) return;
        var owner=a.GetExtend();
        var pupil=OpportunityWorld.Current.WardOf(owner);
        if(pupil==null || !FormationSpace.Together(a,pupil.Base,out _,out _,out var debtor))return;
        float shifted=TransferDebt(pupil,owner,6);
        if (shifted>0) effect.Emit(new(K.ResourceDrained,cast.Foot,cast.LocalCaster?.Id??a.id,shifted,from:debtor));
    }

    private static bool CanBorrow(Actor actor)
    {
        var q=Qiyun.Read(actor.GetExtend(),out float cap);
        return q.Value<=cap-6 && q.Burden<=88;
    }

    private static void BorrowLuck(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.PresentAuthor is not { } a || !CanBorrow(a)) return;
        var owner=a.GetExtend();
        var q=Qiyun.Read(owner,out _);
        q.Value+=6;
        q.Burden+=12;
        owner.GetOrAddComponent<Qiyun>()=q;
        effect.Emit(new(K.ResourceRestored,cast.Foot,cast.LocalCaster?.Id??a.id,6));
    }

    private static bool CanReverse(Actor actor) =>
        actor.getHealth()>14 && Qiyun.Read(actor.GetExtend(),out _) is {Burden:>=8,Value:>=2};

    private static void Reverse(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.PresentAuthor is not { } a || a.getHealth()<=14) return;
        var owner=a.GetExtend();
        var q=Qiyun.Read(owner,out _);
        if (q.Burden<8) return;
        q.Burden-=8;
        owner.GetOrAddComponent<Qiyun>()=q;
        a.changeHealth(-14);
        Sync(a);
        effect.Emit(new(K.ResourceRestored,cast.Foot,cast.LocalCaster?.Id??a.id,8));
    }
}
