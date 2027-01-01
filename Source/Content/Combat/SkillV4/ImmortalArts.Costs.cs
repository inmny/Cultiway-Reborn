using System;
using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using strings;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class ImmortalArts
{
    /// <summary>每次只收实际伤损的一小份，直接回生与待炼异血分账。火格上不能采回。</summary>
    private static void Leech(SpellEffectContext effect) => RecoverBlood(effect,true,false);

    /// <summary>借取血气的法体只按实收长大，回春、空击与无法容纳的余量都不算。</summary>
    private static bool RecoverBlood(SpellEffectContext effect,bool commit,bool nourish)
    {
        var cast=(WorldSpellCast)effect.World;
        var actor=cast.PresentAuthor;
        float lost=effect.Result.Amount;
        if (actor==null || !actor.isAlive() || lost<=0 || !cast.Allows(cast.Foot) ||
            cast.Local==null && GroundCoverageV4.At(effect.Result.Point)?.isOnFire()==true) return false;
        var victim=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (victim.Person==null || !Remains.HasBody(victim.Person.GetExtend())) return false;
        var owner=actor.GetExtend();
        if (!PracticeShares.CanReform(owner) || PracticeShares.Read(owner) is not { } stock) return false;
        float amount=Mathf.Min(1.25f,lost*.08f,(float)(PracticeReserve.Capacity-stock.Essence-stock.Raw),
            (float)(100-stock.Burden)*.5f);
        if (nourish && amount<=0) return false;
        if (!commit) return true;
        if (amount>0)
        {
            if(nourish) effect.Part.Accumulate(amount*.8f);
            stock.Raw+=amount;
            stock.Burden+=2*amount;
            owner.GetComponent<PracticeReserve>()=stock;
            effect.Emit(new(K.ResourceRestored,cast.Foot,cast.LocalCaster?.Id??actor.id,amount));
        }
        float healed=SpellOperations.Heal(actor,Mathf.Min(4,lost*.16f),cast.LocalCaster,cast.Now);
        if (healed>0) effect.Emit(new(K.Healed,cast.Foot,cast.LocalCaster?.Id??actor.id,healed));
        return true;
    }

    /// <summary>已有护持时不让自主人物连续消耗实物。</summary>
    private static bool Unarmoured(Actor actor) => !CombatStatusEffects.HasStatus(actor,StatusEffects.GuardBlessing);

    /// <summary>血衣同时换取甲与步速。</summary>
    private static void Shroud(SpellEffectContext effect) =>
        SpellOperations.Affect(effect,"guard",3.6f,a=>CombatStatusEffects.ApplyStrongestStats(
            a,StatusEffects.GuardBlessing,3.6f,12,a,new BaseStats{[S.armor]=12,[S.multiplier_speed]=.28f}));

    /// <summary>只有落脚才隐去身形。</summary>
    private static void Hide(SpellEffectContext effect) =>
        SpellOperations.Affect(effect,"concealed",1.7f,a=>CombatStatusEffects.ApplyStatusResult(a,StatusEffects.Concealed,1.7f,a));

    /// <summary>燃血先确认增益，再扣活人的生命。场内替身不记到主图。</summary>
    private static void Enrage(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        var r=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (!r.Alive || r.Person is not { } a || a.getHealth()<3 ||
            !SpellOperations.Affect(effect,"might",ThunderMightCast.Duration,v=>ThunderMightCast.GiveMight(v,v,.73f))) return;
        int cost=Math.Max(1,a.getHealth()/10);
        a.changeHealth(-cost);
        if (r.Body!=null) r.Body.Health=a.getHealth();
        effect.Emit(new(K.ResourceDrained,r.Foot,r.Id,cost));
    }

    /// <summary>掌握哪一版整具工序决定能否入门，术册不能改变遗体的申请人。</summary>
    private static bool HasTeaching(ActorExtend owner,bool brood) =>
        PracticeShares.Claimant(owner)?.Clause is {Use:PracticeUse.Incubate} article && (article.SharedHarm>0)==brood;

    /// <summary>只允许催成已经付过的一批。当前没有活契且原版未换手。</summary>
    private static int Batch(ActorExtend owner,bool brood) =>
        HasTeaching(owner,brood) && !SpiritBond.Bound(owner.Base) && !ModClass.I.SubWorldManager.IsAway(owner.Base) &&
        PracticeShares.Read(owner) is {Lot:{Use:PracticeUse.Incubate,Count:>0} lot} &&
        PracticeShares.Claimant(owner)?.id==lot.Edition ? 1:0;

    /// <summary>现成批次的供养仍由成形工序付，术费只在取得真实身份后交割。</summary>
    private static void Raise(SpellEffectContext effect,bool brood)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.Local!=null || cast.PresentAuthor is not { } keeper) return;
        var owner=keeper.GetExtend();
        Actor pet=null;
        if (!cast.ConfirmEffect(effect.Part,()=>
        {
            if (Batch(owner,brood)==0) return false;
            return (pet=PracticeShares.FinishLot(owner,true))!=null;
        })) return;
        effect.Emit(new(K.Arrived,pet.current_position,pet.id,1,subject:SpellSubject.Actor));
    }

    /// <summary>一整阵只向活契收一次供养。生命不足时保住本命物，不自动杀死。</summary>
    private static int Sustain(ActorExtend owner,bool brood,bool spend)
    {
        var pet=PracticeShares.Offspring(owner,brood);
        if (pet==null || pet.getHealth()<=2) return 0;
        if (spend)
        {
            pet.changeHealth(-2);
            Sync(pet);
        }
        return 1;
    }

    /// <summary>在洞天只同步该人物所属战场的生命。</summary>
    private static void Sync(Actor a)
    {
        if (ModClass.I.SubWorldManager.Locate(a,out var room,out _) &&
            room.Combat?.Scene?.FindPerson(a.id) is { } fighter) fighter.Health=a.getHealth();
    }

    /// <summary>缝尸仅能修复负伤的那一具。</summary>
    private static int Mendable(ActorExtend owner,bool spend) =>
        PracticeShares.Offspring(owner,false) is { } shell && !shell.hasMaxHealth()?1:0;

    /// <summary>同命蛊反哺所需的余量。</summary>
    private static int Transferable(ActorExtend owner,bool spend) =>
        owner.Base.getHealth()>12 && PracticeShares.Offspring(owner,true) is { } pet && !pet.hasMaxHealth()?1:0;

    /// <summary>按灵物实收回报。反哺把实收从主人身上扣掉，不能由主人凭空回满。</summary>
    private static void Nurse(SpellEffectContext effect,bool brood)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.PresentAuthor is not { } a || PracticeShares.Offspring(a.GetExtend(),brood) is not { } pet) return;
        var local=cast.Local?.FindPerson(pet.id);
        if (cast.Local!=null && local==null) return;
        Vector3 foot=local?.Foot??(Vector3)pet.current_position;
        if (!cast.Allows(foot)) return;
        float gain=SpellOperations.Heal(pet,brood?Mathf.Min(12,a.getHealth()-1):22);
        if (gain<=0) return;
        if (brood)
        {
            a.changeHealth(-Mathf.RoundToInt(gain));
            Sync(a);
            effect.Emit(new(K.ResourceDrained,cast.Foot,cast.LocalCaster?.Id??a.id,gain));
        }
        effect.Emit(new(K.Healed,foot,local?.Id??pet.id,gain));
    }

    /// <summary>尸爆不借用移动前的旧脚点。</summary>
    private static bool AtShell(ActorExtend owner,Vector2 site) =>
        PracticeShares.Offspring(owner,false) is { } shell && (shell.current_position-site).sqrMagnitude<=.64f;

    /// <summary>摧毁的就是解契的原尸仆。主动引爆不登记为主人击杀。</summary>
    private static int Detonate(ActorExtend owner,bool spend)
    {
        if (ModClass.I.SubWorldManager.IsAway(owner.Base) || PracticeShares.Offspring(owner,false) is not { } pet) return 0;
        if (spend)
        {
            SpiritBond.Release(owner.Base);
            pet.attackedBy=null;
            pet.dieAndDestroy(AttackType.None);
        }
        return 1;
    }

    /// <summary>命令已经存在的灵仆护主，主图依原有关系追击。洞天只给当地参战身体加持。</summary>
    private static void Command(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        var enemy=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (!enemy.Alive || cast.PresentAuthor is not { } a ||
            PracticeShares.Offspring(a.GetExtend(),false) is not { } pet) return;
        var fighter=cast.Local?.FindPerson(pet.id);
        if (cast.Local!=null && fighter==null) return;
        if (cast.Local==null && enemy.Person!=null && SpiritBond.Defend(a,pet,enemy.Person)) pet.setAttackTarget(enemy.Person);
        var receipt=ThunderMightCast.GiveMight(a,pet,.4f);
        if (receipt.Changed) effect.EmitStatus(receipt,fighter?.Foot??(Vector3)pet.current_position);
    }

    /// <summary>归巢按真实踏入位置朝阵心聚拢。</summary>
    private static void DrawToCentre(SpellEffectContext effect)
    {
        Vector2 delta=effect.Part.Step.Origin-effect.Result.Point;
        SpellOperations.Slide(effect,new((WorldSpellCast)effect.World,effect.Result.Target),delta.normalized,
            Mathf.Min(delta.magnitude,1.75f),.37f,.09f,.5f,pull:true);
    }
}
