using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.Usage;
using UnityEngine;
using M = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using E = Cultiway.Core.ElementComposition.Static;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using G = Cultiway.Core.Skills.Spells.SpellGesture;

using strings;
using PixelFx;
namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenArts
{
    /// <summary>引自身真气或遥点友人。无真实身体的替身用本场控制与祝福。</summary>
    private static IEnumerable<(BasicSpellDefinition, string, SpellRecipe)> Invocations()
    {
        yield return Ward("gold_mail","GoldMail",M.Metal,"iron",ArtTiles.ScalePlate,6,.45f,6,
            effect => SpellOperations.Affect(effect,"guard",4,actor=>CombatStatusEffects.ApplyStrongestStats(
                actor,StatusEffects.GuardBlessing,4,18,actor,new BaseStats { [S.armor]=18,[S.multiplier_speed]=-.10f })),
            actor=>!CombatStatusEffects.HasStatus(actor,StatusEffects.GuardBlessing));
        yield return Ward("veil_mist","VeilMist",M.Water,"water",ArtTiles.Spume,5,1.2f,6,
            effect => SpellOperations.Affect(effect,"concealed",2.8f,actor=>CombatStatusEffects.ApplyStatusResult(
                actor,StatusEffects.Concealed,2.8f,((WorldSpellCast)effect.World).PresentAuthor)),
            actor=>!CombatStatusEffects.HasStatus(actor,StatusEffects.Concealed),friend:true);
        yield return Ward("borrow_hour","BorrowHour",M.Time,"entropy",ArtTiles.TimeSand,3,-2.4f,8,
            Accelerate,actor=>!CombatStatusEffects.HasStatus(actor,StatusEffects.HasteBlessing),friend:true);
        yield return Ward("heart_fire","HeartFire",M.Fire,"fire",ArtTiles.FireQuill,7,2,5,
            BurnSelf,actor=>CanRisk(actor) && !CombatStatusEffects.HasStatus(actor,StatusEffects.Burn),emits:K.StatusApplied | K.ResourceDrained);
        yield return Ward("blood_oath","BloodOath",M.Yin,"neg",ArtTiles.RedPearl,4,-1.7f,3,
            Sacrifice,CanRisk,emits:K.ResourceDrained | K.ResourceRestored,manual:true);
        yield return Ward("venom_brew","VenomBrew",M.Poison,"wood",ArtTiles.Cyst,6,-.85f,5,
            Refine,Poisoned,emits:K.StatusCleared | K.StatusApplied);
        yield return Ward("leach","Leach",M.Poison,"wood",ArtTiles.Herb,3,1.5f,5,
            Transfer,Poisoned,friend:true,emits:K.StatusCleared | K.StatusApplied,manual:true);
        yield return Ward("message","Message",M.Yang,"pos",ArtTiles.Writ,2,2.7f,3,
            Relay,actor=>!CombatStatusEffects.HasStatus(actor,StatusEffects.SignalRally),friend:true,manual:true);
    }

    internal static (BasicSpellDefinition,string,SpellRecipe) Ward(string key,string label,string material,string icon,
        PixelImage image,int count,float spin,int cost,Action<SpellEffectContext> use,Func<Actor,bool> ready,
        bool friend = false,K emits = K.StatusApplied,bool manual = false)
    {
        float range = friend ? 18 : 0;
        var shape = new Circle(ThreadInk.Court(image,count,.63f,spin),SpellSkin.For(material).Color);
        var spell = new BasicSpellDefinition("v4."+key,"Cultiway.SkillV4."+label,"element_root/"+icon,
            cost,range,1.34f,friend ? ActiveAbilityTargetMode.Point : ActiveAbilityTargetMode.Self)
        {
            Role = BasicSpellRole.Support, Channel = manual ? ActiveAbilityChannel.World :
                ActiveAbilityChannel.World | ActiveAbilityChannel.Combat,
            Mobility = ActiveAbilityCastMobility.Mobile, Relation = friend ? SkillUseTargetRelation.Friendly : null,
            Ready = friend ? null : ready,
            AiWeight = (actor,target)=> !manual && ready(friend ? target as Actor ?? actor : actor) ? 9 : 0
        };
        void Touch(SpellEffectContext effect)
        {
            if (friend) WorldSpellEffects.TouchClosestFriend(effect,range,actor=>ready(actor) &&
                (actor != ((WorldSpellCast)effect.World).PresentAuthor || !manual));
            else WorldSpellEffects.TouchCasterAndGround(effect);
        }
        return (spell,material,new SpellRecipe(shape)
        {
            Windup = .31f, Duration = .94f, Gesture = G.Ward, SingleActivation = true,
            Origin = friend ? SpellOrigins.AtSlot : SpellOrigins.AtSource,
            ContactEvents = [new(K.Released,Touch,emits:K.Actor | K.Ground)],
            Effects = [new(K.Actor,use,SpellRepeat.OncePerCast,emits:emits)]
        });
    }

    private sealed class Circle(InkPattern pattern,Pigment pigment) : SpellShape,IInkBody,IBeneficiaryArt
    {
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position,new Vector3(1.34f,1.34f,.65f)*frame.DetailScale,frame.Forward,true);

        public override void Draw(in SpellFrame frame,ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            float r = 1.34f * frame.DetailScale;
            var pose = new InkPose(InkPose.Project(frame.Position),frame.Forward,frame.Side*r,
                frame.Age,frame.Progress,r,frame.Seed,working:Mathf.Clamp01((1-frame.Progress)*4));
            world.Paint(pattern,pose,pigment,r*3+1);
        }
    }

    private static bool CanRisk(Actor actor) => actor != null && actor.getHealth() > actor.getMaxHealth() * .45f && actor.getHealth() > 12;
    private static bool Poisoned(Actor actor) => actor != null && CombatStatusEffects.HasStatus(actor,StatusEffects.Poison);

    internal static void Accelerate(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        SpellOperations.Affect(effect,"haste",3,actor=>
        {
            var result = CombatStatusEffects.ApplyStrongestStats(actor,StatusEffects.HasteBlessing,3,.6f,
                cast.PresentAuthor,new BaseStats { [S.multiplier_attack_speed]=.6f,[S.multiplier_speed]=.25f });
            if (result.Changed && cast.Local == null) actor.attack_timer *= .35f;
            return result;
        });
    }

    private static void BurnSelf(SpellEffectContext effect)
    {
        if (!SpellOperations.Affect(effect,"burn",3,actor=> CanRisk(actor)
            ? CombatStatusEffects.ApplyTickingStatusResult(actor,StatusEffects.Burn,3,3,E.Fire,actor) : default,3)) return;
        var target = new SpellOperations.Recipient((WorldSpellCast)effect.World,effect.Result.Target);
        if (target.Person is { } owner)
        {
            int life = owner.getHealth();
            owner.changeHealth(-Mathf.Max(1,life/12));
            if (target.Body != null) target.Body.Health = owner.getHealth();
            effect.Emit(new(K.ResourceDrained,target.Foot,target.Id,life-owner.getHealth()));
        }
        SpellOperations.Affect(effect,"might",1.8f,actor=>ThunderMightCast.GiveMight(actor,actor,.65f));
    }

    private static void Sacrifice(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        var target = new SpellOperations.Recipient(cast,effect.Result.Target);
        var actor = target.Person;
        if (!CanRisk(actor) || !target.Alive) return;
        int price = Mathf.Max(8,actor.getHealth()/6);
        float taken = 0;
        if (!cast.ConfirmEffect(effect.Part,()=>(taken=CombatResourceEffects.RestoreWakan(actor,18))>0)) return;
        actor.changeHealth(-price);
        if (target.Body != null) target.Body.Health = actor.getHealth();
        effect.Emit(new(K.ResourceDrained,target.Foot,target.Id,price));
        effect.Emit(new(K.ResourceRestored,target.Foot,target.Id,taken));
    }

    private static void Refine(SpellEffectContext effect)
    {
        if (!SpellOperations.Affect(effect,"poison",0,actor=>CombatStatusEffects.RemoveStatusResult(actor,StatusEffects.Poison))) return;
        SpellOperations.Affect(effect,"might",1.8f,actor=>ThunderMightCast.GiveMight(actor,actor,.41f));
    }

    private static void Transfer(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        var source = cast.PresentAuthor;
        var victim = new SpellOperations.Recipient(cast,effect.Result.Target).Person;
        if (source == null || victim == source || Poisoned(source) || !Poisoned(victim)) return;
        float time = CombatStatusEffects.GetStatusRemaining(victim,StatusEffects.Poison);
        if (time <= 0) return;
        var toxin = VenomDartCast.ApplyPoison(source,victim,cast.CasterPower,time,3);
        if (!toxin.Changed) return;
        if (!SpellOperations.Affect(effect,"poison",0,actor=>CombatStatusEffects.RemoveStatusResult(actor,StatusEffects.Poison)))
        {
            CombatStatusEffects.RemoveStatusResult(source,StatusEffects.Poison);
            return;
        }
        effect.EmitStatus(toxin,cast.Foot);
    }

    private static void Relay(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        if (!SpellOperations.Affect(effect,"rally",3,actor=>CombatStatusEffects.ApplyStatusResult(
            actor,StatusEffects.SignalRally,3,cast.PresentAuthor))) return;
        if (cast.PresentAuthor is not { } sender) return;
        CombatStatusEffects.ApplyStatusResult(sender,StatusEffects.SignalWarning,3,sender);
        var recipient = new SpellOperations.Recipient(cast,effect.Result.Target);
        if (cast.Local != null || recipient.Person == null || recipient.Person == sender) return;
        // 只转达来讯者附近、仍可指认的一名敌人，绝不跨界转仇恨。
        foreach (var threat in cast.Opponents(cast.Foot,8))
        {
            if (threat.Person == null || threat.Person == recipient.Person || !cast.Allows(threat.Foot) ||
                !GroundCoverageV4.Clear(cast,cast.Foot,threat.Foot,true)) continue;
            recipient.Person.addAggro(threat.Person);
            break;
        }
    }
}

/// <summary>受益者由正式效果确认，画面不重新选人。</summary>
internal interface IBeneficiaryArt { }
