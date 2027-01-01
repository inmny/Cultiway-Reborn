using System;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class ImmortalArts
{
    internal const byte Wisp=1, Ember=2, Ore=4, Earth=8;

    private static PracticeReserve Stock(ActorExtend owner) =>
        PracticeShares.Read(owner) ?? new PracticeReserve{Day=PracticeShares.Today(owner)};

    /// <summary>与被动护体争用同一笔余量。低于两份时仍可用引煞重新积累。</summary>
    private static int DrawGuard(ActorExtend owner,bool pay)
    {
        if (Stock(owner).Guard<2) return 0;
        if (pay) PracticeShares.Protect(owner,2);
        return 1;
    }

    /// <summary>只收实际伤损的一部分，入账后需要经过当地时间才能动用。</summary>
    private static void Reap(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.PresentAuthor is not { } a || effect.Result.Amount<=0 || !cast.Allows(cast.Foot)) return;
        var owner=a.GetExtend();
        var s=Stock(owner);
        float count=Mathf.Min(effect.Result.Amount*.25f,4,(float)(24-s.Pending-s.Guard),(float)(100-s.Burden)*.5f);
        if (count<=0) return;
        s.Pending+=count;
        s.Burden+=2*count;
        owner.GetOrAddComponent<PracticeReserve>()=s;
        effect.Emit(new(K.ResourceRestored,cast.Foot,cast.LocalCaster?.Id??a.id,count));
    }

    /// <summary>取得的灵、火、器、石按来源入腹。火遇金，灵与山石相冲。冲突或过载皆由本人承担。</summary>
    internal static float Ingest(Actor actor,byte kind,float amount)
    {
        if (actor==null || !actor.isAlive() || !(amount>0)) return 0;
        var owner=actor.GetExtend();
        var s=Stock(owner);
        bool clash=(kind==Ember && (s.Flavour&Ore)!=0)||(kind==Ore && (s.Flavour&Ember)!=0)||
                   (kind==Earth && (s.Flavour&Wisp)!=0)||(kind==Wisp && (s.Flavour&Earth)!=0);
        float kept=Mathf.Min(24-s.Stomach,amount);
        s.Stomach+=kept;
        if (kept>0) s.Flavour|=kind;
        bool burst=clash || kept<amount || s.Burden>=90;
        s.Burden=Math.Min(100,s.Burden+amount*.55+(burst?8:0));
        if (burst)
        {
            s.Stomach=0;
            s.Flavour=0;
        }
        owner.GetOrAddComponent<PracticeReserve>()=s;
        if (!burst) return kept;
        actor.changeHealth(-Mathf.Min(Mathf.Max(0,actor.getHealth()-1),8+Mathf.CeilToInt(amount)));
        Sync(actor);
        CombatStatusEffects.ApplyStatusResult(actor,StatusEffects.SoulTrauma,3.2f,actor);
        return 0;
    }

    /// <summary>同一目标只吞一回。余量以受术者真实扣款为准，护器没有储灵时不会改扣持有者。</summary>
    private static EffectRule FeedOn(byte kind)=>new(K.Actor,effect=>
    {
        var cast=(WorldSpellCast)effect.World;
        var victim=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (cast.PresentAuthor is not { } a || !victim.Alive || victim.Person is not { } other ||
            a==other || !cast.Allows(cast.Foot)) return;
        float taken=0;
        if (kind==Wisp) taken=CombatResourceEffects.DrainWakan(other,4);
        if (kind==Ember && SpellOperations.Affect(effect,"burn",0,
            unit=>CombatStatusEffects.RemoveStatusResult(unit,StatusEffects.Burn))) taken=6;
        if (kind==Ore && other.TryGetExtend(out var target) && target.HasComponent<ArtifactLoadoutState>())
        {
            foreach (var item in target.GetOperatingArtifacts())
            {
                if (!item.HasComponent<ArtifactStorageState>()) continue;
                ref var store=ref item.GetComponent<ArtifactStorageState>();
                if (store.resources==null || ArtifactStorageOperations.GetAmount(store,ArtifactStorageOperations.Wakan)<=0) continue;
                taken=ArtifactStorageOperations.Take(ref store,ArtifactStorageOperations.Wakan,6);
                break;
            }
        }
        if (taken<=0) return;
        effect.Emit(new(K.ResourceDrained,victim.Foot,victim.Id,taken));
        Absorb(effect,kind,taken);
    },SpellRepeat.OncePerCast,emits:K.ResourceDrained|K.ResourceRestored|K.StatusCleared);

    /// <summary>只在落阵和吞入时抄取一次成分，不让画稿回查人物。</summary>
    private static void ShowContents(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if (effect.Part.Step.Shape is not PlacedArt || cast.PresentAuthor is not { } a) return;
        cast.PulseFor(effect.Part).Mask=Stock(a.GetExtend()).Flavour;
    }

    private static void Absorb(SpellEffectContext effect,byte kind,float amount)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.PresentAuthor is not { } actor || !cast.Allows(cast.Foot)) return;
        int before=actor.getHealth();
        float got=Ingest(actor,kind,amount);
        ShowContents(effect);
        long id=cast.LocalCaster?.Id??actor.id;
        if (got>0) effect.Emit(new(K.ResourceRestored,cast.Foot,id,got));
        if (before>actor.getHealth()) effect.Emit(new(K.ResourceDrained,cast.Foot,id,before-actor.getHealth()));
    }

    private static void ConsumeImpact(SpellEffectContext effect)=>Absorb(effect,Wisp,Mathf.Min(5,effect.Result.Amount));

    private static void RefineMeal(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.PresentAuthor is not { } a) return;
        var owner=a.GetExtend();
        var s=Stock(owner);
        float restored=CombatResourceEffects.RestoreWakan(a,Mathf.Min(s.Stomach,12));
        if (restored<=0) return;
        s.Stomach=Mathf.Max(0,s.Stomach-restored);
        if (s.Stomach==0) s.Flavour=0;
        owner.GetOrAddComponent<PracticeReserve>()=s;
        effect.Emit(new(K.ResourceRestored,cast.Foot,cast.LocalCaster?.Id??a.id,restored));
    }

    /// <summary>天魔以分神换术，积障过深时须等地方日历推进。</summary>
    private static int SpendFocus(ActorExtend owner,bool pay)
    {
        var s=Stock(owner);
        if (s.Burden>96 || Mind(owner,false)==0) return 0;
        if (pay)
        {
            s.Burden+=4;
            owner.GetOrAddComponent<PracticeReserve>()=s;
        }
        return 1;
    }

    private static void Decoy(SpellEffectContext effect)=>
        SummonAndPortalV4.Call(effect,AssetManager.actor_library.get("human"),effect.Part.Step.Origin,4.8f);

    private static void Seed(SpellEffectContext effect)=>SpellOperations.Affect(effect,"weaken",5,
        actor=>CombatStatusEffects.ApplyStatusResult(actor,StatusEffects.Weaken,5,((WorldSpellCast)effect.World).PresentAuthor));

    /// <summary>引动已有弱念。目标已稳住心神便不能凭空补种。</summary>
    private static void Awaken(SpellEffectContext effect)
    {
        if (!SpellOperations.Affect(effect,"weaken",0,a=>CombatStatusEffects.RemoveStatusResult(a,StatusEffects.Weaken))) return;
        SpellOperations.Affect(effect,"daze",2.6f,a=>CombatStatusEffects.ApplyStatusResult(a,StatusEffects.Daze,2.6f,
            ((WorldSpellCast)effect.World).PresentAuthor));
    }

    /// <summary>将本人尚在承受的虚弱移给敌手，转交被拒时保留原状。</summary>
    private static void PassThought(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.PresentAuthor is not { } a) return;
        float left=CombatStatusEffects.GetStatusRemaining(a,StatusEffects.Weaken);
        if (left<=0 || !SpellOperations.Affect(effect,"weaken",left,
            b=>CombatStatusEffects.ApplyStatusResult(b,StatusEffects.Weaken,left,a))) return;
        effect.EmitStatus(CombatStatusEffects.RemoveStatusResult(a,StatusEffects.Weaken),cast.Foot);
    }
}
