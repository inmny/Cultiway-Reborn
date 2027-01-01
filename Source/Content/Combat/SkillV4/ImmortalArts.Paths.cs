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
    /// <summary>供奉、度化、入梦、还债和轮转，借原有的香火坛、信仰、睡眠、亲授和战死记录。</summary>
    private static IEnumerable<Art> Paths()
    {
        var light = new ElementComposition(pos:1);
        var vow = new School(Root((a,pay)=>Exert(a,pay,3)),M.Yang,"pos",light);
        var dream = new School(Root(Mind),M.Yin,"neg",E.Neg);
        var cause = new School(Root((a,_)=>a.Base.hasHealth()?1:0),M.Space,"entropy",light);
        var birth = new School(Root(Mind),M.Time,"entropy",E.Water);
        School Shrine(string share=null) => new(new ArtRoot(PracticeLine.None,Incense,
            a=>YuanshenAnchorNetworkService.NearAltar(a,out _,out _),scroll:true,land:true,share:share),M.Yang,"pos",light);
        var altar = Shrine();
        var mute=ArtFlight.Bind(()=>StatusEffects.Silence);
        var bind=ArtFlight.Bind(()=>StatusEffects.Bound);
        var shake=ArtFlight.Bind(()=>StatusEffects.Stagger);
        var weak=ArtFlight.Bind(()=>StatusEffects.Weaken);
        var daze=ArtFlight.Bind(()=>StatusEffects.Daze);
        var slow=ArtFlight.Bind(()=>StatusEffects.Slow);
        var reveal=new EffectRule(K.Actor,HeavenArts.Reveal,R.OncePerTarget,emits:K.StatusCleared);

        yield return vow.Edge("grace_ray",A.PalmPush,G.Drift,I.Bead,.59f,.39f,.85f,.88f,.24f,5,9,weak);
        yield return vow.Ground("vajra_palm",I.Buddha,2.44f,3,.64f,.74f,9,6,ArtFlight.Move(2.61f));
        yield return vow.Guard("precept",T.GoldCore,Purge,a=>true,false,K.StatusCleared);
        yield return vow.Edge("sutra",A.Channel,G.Barrage,I.Chime,.73f,.66f,.74f,-.15f,.11f,6,8,mute,true,1.69f);
        yield return vow.Edge("exorcise_demon",A.Heavy,G.Press,I.Scepter,.69f,.49f,.72f,.37f,1.2f,7,13,bind);
        var mission=new School(Root((a,pay)=>a.Base.hasReligion()?Exert(a,pay,3):0,land:true),M.Yang,"pos",light);
        yield return Deliberate(mission.Edge("redeem",A.PalmPush,G.Seal,I.Bead,.49f,.52f,.73f,.38f,.65f,8,0,
            new(K.Actor,ConvertBelief,R.OncePerCast,emits:K.StatusApplied)));
        yield return vow.Screen("monk_beads",I.Bead,6,217,1.54f,4,shake);
        yield return vow.Travel("mercy_step",I.GoldSteps,.49f,1.4f,Landing);

        yield return altar.Edge("votive",A.Cast,G.Orb,I.Votive,.54f,.4f,.89f,1.03f,.65f,5,12,reveal);
        yield return Shrine("v4.votive").Ground("holy_precinct",I.CityLamps,2.74f,4,.63f,.84f,8,6,bind);
        var supply = new School(Root((a,_)=>AltarRoom(a)?1:0,land:true),M.Yang,"pos",light);
        var offer=supply.Guard("give_incense",T.Lamp,Offer,a=>true,result:K.ResourceRestored,cost:8);
        offer.Item1.PayOnEffect=true;
        yield return Deliberate(offer);
        yield return altar.Guard("bless",T.SunVane,e=>Soothe(e,23),a=>!a.hasMaxHealth(),true,K.Healed);
        yield return altar.Double("invoke_guardian",I.LampHouse);
        yield return altar.Guard("divine_form",T.CloudCuff,Brace,Unarmoured);
        yield return altar.Edge("ward_house",A.Shoot,G.Seal,I.WardTablet,.54f,.38f,.63f,-.89f,.31f,5,11,shake,true);
        yield return altar.Edge("temple_gate",A.Heavy,G.Press,I.Scepter,.8f,.73f,.91f,.21f,1.52f,8,16,ArtFlight.Move(2.24f));

        yield return dream.Edge("dream_entry",A.Throw,G.Veil,I.MoonMoth,.48f,.37f,1.03f,1.51f,.54f,5,7,daze);
        yield return dream.Ground("nightmare",I.NightFerry,2.57f,3,.73f,.63f,8,5,mute);
        yield return dream.Guard("dream_message",T.DreamPetal,Rally,ThunderMightCast.CanStart,true);
        yield return dream.Double("dream_double",I.NightFerry);
        yield return dream.Travel("dream_step",I.Veils,.47f,1.48f,new EffectRule(K.Arrived,Hide,emits:K.StatusApplied));
        yield return dream.Edge("sleep_sand",A.Cast,G.Drift,I.SleepDust,.62f,.43f,.74f,-.82f,.2f,6,4,
            new(K.Actor,FallAsleep,R.OncePerTarget,emits:K.StatusApplied),true);
        yield return dream.Guard("wake_dream",T.HawkEye,AwakenFriend,a=>a.hasStatus(DuskLullCast.SleepId) ||
            CombatStatusEffects.HasStatus(a,StatusEffects.Daze),true,K.StatusCleared);
        yield return dream.Edge("night_parade",A.Cast,G.Drift,I.MoonMoth,.58f,.57f,1.14f,-1.7f,.38f,7,11,
            HeavenArts.Recall());

        yield return cause.Edge("seek_origin",A.Pull,G.Lash,I.RedKnot,.43f,.38f,.73f,.91f,.2f,5,9,bind);
        yield return cause.Ground("debt_net",I.FateLoom,2.63f,4,.52f,.62f,9,5,
            new(K.Actor,DrawToCentre,R.OncePerTarget,emits:K.Pulled),6);
        yield return cause.Edge("retribution",A.Heavy,G.Seal,I.DebtSpike,.61f,.54f,.77f,-.62f,.34f,7,13,
            new(K.Damage,ReturnBlow,R.OncePerCast,emits:K.StatusApplied));
        yield return cause.Edge("shift_debt",A.Pull,G.Lash,I.FlyingCord,.55f,.61f,.9f,-.75f,.28f,7,7,
            new(K.Damage,PassDebt,R.OncePerCast,emits:K.ResourceDrained));
        var sever=cause.Guard("cut_tie",T.Serration,CutTie,Linked,result:K.StatusCleared,cost:12);
        sever.Item1.PayOnEffect=true;
        yield return Deliberate(sever);
        yield return cause.Edge("cause_nail",A.Thrust,G.Needle,I.DebtSpike,.41f,.3f,.64f,.13f,.08f,5,9,slow,true);
        yield return cause.Screen("mirror_law",I.RedKnot,3,420,1.38f,5,ArtFlight.Move(-1.13f));
        yield return cause.Travel("cause_bridge",I.Twist,.34f,.84f,Landing);

        yield return birth.Edge("last_breath",A.Cast,G.Orb,I.SoulFlame,.5f,.36f,.89f,1.21f,.4f,6,10,
            new(K.Damage,ArtFlight.Feed,R.OncePerFormationTarget,emits:K.Healed));
        yield return birth.Ground("six_paths",I.Afterlife,2.72f,6,.4f,.91f,9,4,slow);
        yield return birth.Guard("past_life",T.TimeSand,Remember,a=>!a.hasMaxHealth(),false,K.Healed);
        yield return birth.Edge("turn_wheel",A.Throw,G.Blade,I.HaloBlade,.58f,.45f,.73f,1.14f,.58f,6,11,ArtFlight.Move(-1.73f));
        yield return new School(Root(Mind,land:true),M.Time,"entropy",E.Water).Require(ReviveAllyV4.Rebirth("new_life",M.Time));
        yield return birth.Travel("white_ford",I.SpiritFord,.58f,1.61f,new EffectRule(K.Arrived,Purge,emits:K.StatusCleared));
        yield return birth.Edge("forget_river",A.Cast,G.Drift,I.ForgetWave,.66f,.4f,.95f,-.7f,.16f,7,12,weak,true,1.4f);
        yield return birth.Guard("spirit_lantern",T.Lamp,Purge,a=>true,true,K.StatusCleared);
    }

    /// <summary>本地实坛共同支出，不把神域投到洞天，也不从异城借用愿力。</summary>
    private static int Incense(ActorExtend person,bool spend)
    {
        if (!YuanshenAnchorNetworkService.NearAltar(person,out var handle,out var altar) ||
            altar.GetComponent<YuanshenAnchorState>().incense<2) return 0;
        return !spend || YuanshenAnchorNetworkService.TryConsumeIncense(handle,2,out var paid) && paid==2 ? 1 : 0;
    }

    /// <summary>受祭的坛需要有余量。</summary>
    private static bool AltarRoom(ActorExtend owner) =>
        YuanshenAnchorNetworkService.NearAltar(owner,out _,out var altar) &&
        altar.GetComponent<YuanshenAnchorState>() is var s && s.incense<s.incense_capacity;

    /// <summary>把本次实付供在原坛，满坛不收。</summary>
    private static void Offer(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.PresentAuthor is not { } a || !YuanshenAnchorNetworkService.NearAltar(a.GetExtend(),out var anchor,out var altar) ||
            !YuanshenAnchorNetworkService.TryGetUsableAuthorized(a.GetExtend(),anchor,out _,out var foot)) return;
        float given=0;
        if (cast.ConfirmEffect(effect.Part,()=> (given=YuanshenAnchorNetworkService.Deposit(altar,4))>0))
            effect.Emit(new(K.ResourceRestored,cast.Foot,a.id,given,recipientFoot:foot));
    }

    /// <summary>度化转交原版信仰判定，不篡改国家、师徒或所学。</summary>
    private static void ConvertBelief(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.Local!=null || cast.PresentAuthor is not { } from || !from.hasReligion()) return;
        var target=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (!target.Alive || target.Person is not { } person || !person.isSapient() || person.religion==from.religion) return;
        if (person.tryToConvertToReligion(from.religion))
            effect.Emit(new(K.StatusApplied,target.Foot,target.Id,1));
    }

    /// <summary>睡眠沿用原生睡眠和抗性。场内假人只在局部身体上沉睡。</summary>
    private static void FallAsleep(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.Local!=null) {SpellOperations.ApplyStatus(effect,"sleeping",DuskLullCast.SleepTime);return;}
        SpellOperations.Affect(effect,DuskLullCast.SleepId,DuskLullCast.SleepTime,a=>
            !a.isLying() && !a.hasStatus(DuskLullCast.SleepId) && !a.hasTag("strong_mind") &&
            DuskLullCast.TrySleep(a) ? CombatStatusEffects.NativeApplication(a,DuskLullCast.SleepId) : default);
    }

    /// <summary>醒来不清除无关的长效状态。</summary>
    private static void AwakenFriend(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        var target=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (!target.Alive) return;
        if (cast.Local!=null) SpellOperations.Clear(effect,DuskLullCast.SleepId,K.StatusCleared);
        else if (target.Person is { } actor && actor.hasStatus(DuskLullCast.SleepId))
        {
            actor.finishStatusEffect(DuskLullCast.SleepId);
            if (!actor.hasStatus(DuskLullCast.SleepId)) effect.Emit(new(K.StatusCleared,target.Foot,target.Id,1));
        }
        SpellOperations.Affect(effect,"daze",0,a=>CombatStatusEffects.RemoveStatusResult(a,StatusEffects.Daze));
    }

    /// <summary>还果只向确实伤过自己、此刻仍在同场的对手追加压制。</summary>
    private static void ReturnBlow(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        var target=new SpellOperations.Recipient(cast,effect.Result.Target);
        if (!target.Alive || target.Person == null || cast.PresentAuthor is not { } actor || actor.attackedBy!=target.Person) return;
        SpellOperations.Affect(effect,"bound",1.8f,a=>CombatStatusEffects.ApplyStatusResult(a,StatusEffects.Bound,1.8f,actor));
    }

    /// <summary>只允许本人撤掉自己的亲授约定。</summary>
    private static bool Linked(Actor actor) => OpportunityWorld.Current.Ties.ContainsKey(actor.id) ||
        OpportunityWorld.Current.Sponsors.ContainsKey(actor.id);

    /// <summary>只撤约一次。已经支付的气运与感悟不退回。</summary>
    private static void CutTie(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.PresentAuthor is not { } a || !Linked(a)) return;
        if (cast.ConfirmEffect(effect.Part,()=> { OpportunityWorld.Current.EndLink(a.id); return !Linked(a); }))
            effect.Emit(new(K.StatusCleared,cast.Foot,cast.LocalCaster?.Id??a.id,1));
    }

    /// <summary>看前世换来的余年，不能把往世次数冒充回生资格。</summary>
    private static void Remember(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        if (cast.PresentAuthor is not { } actor) return;
        actor.data.get("cw.return.debt",out int years,0);
        Soothe(effect,8+Math.Min(12,years));
    }
}
