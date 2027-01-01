using System;
using System.Collections.Generic;
using System.IO;
using Cultiway.Core.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using strings;
using K=Cultiway.Core.Skills.Spells.SpellEventKind;
using B=Cultiway.Content.Visuals.PixelFx.Brushwork;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class ImmortalArts
{
    /// <summary>辅术可借给别人的一手本领。试用不落账，实付仍取学到的那份原术。</summary>
    private delegate bool Contribution(SpellEffectContext e,ActorExtend owner,bool commit);

    private sealed class Aspect(K on,K emits,Contribution act,InkPattern mark,Pigment color,
        Predicate<SpellRecipe> accepts=null,Action<SpellEffectContext> bind=null)
    {
        /// <summary>只认当前世界、当前这件实物与真实回执。无依托时保留主术。</summary>
        internal EffectRule Join(SpellStage stage,SpellRecipe main,SpellRecipe source,float price)
        {
            if (stage.On!=on || accepts?.Invoke(main)==false)
                throw new InvalidDataException("本次作用无法借到这门本领");
            if (bind!=null)
                main.ContactEvents=[new(K.Released,bind,SpellRepeat.OncePerPart),..main.ContactEvents];
            return new EffectRule(on,_=>{},SpellRepeat.OncePerCast,emits:emits,matches:stage.Matches)
                { TryApplyOnce=Give };

            bool Give(SpellEffectContext e)
            {
                var cast=(WorldSpellCast)e.World;
                if (!cast.Partner(e,stage.Spell,source,out var resource)) return false;
                var owner=cast.PresentAuthor.GetExtend();
                if (!act(e,owner,false)) return false;
                using var pay=price>0?ConstructionResources.TryBegin(owner,resource,price):null;
                if (price>0 && pay==null || !cast.Offer(e.Part,source,true) || !act(e,owner,true)) return false;
                pay?.Commit();
                if (cast.Visuals is not {} world) return true;
                Vector3 point=on==K.Released ? e.Part.Frame.Position : e.Result.Point;
                // 只在第二笔交割成功后提交这一份余势。原身与阵脚取同一场地的脚点，不把对象编号当作人找。
                Vector2 at=InkPose.Project(point);
                var returnTo=InkPose.Project(cast.Foot)-at;
                var frame=e.Part.Frame;
                var pose=new InkPose(at,frame.Forward,frame.Side,0,0,
                    Mathf.Clamp(Mathf.Sqrt(frame.DetailScale),.88f,1.57f),world.Seed+e.Part.Step.Index,
                    new(e.Result.Amount,price),ground:point.y,working:1,section:returnTo,
                    contents:cast.ReadPulse(e.Part.Step.Index)?.Count??0,
                    stroke:new(cast.Foot.y-point.y,cast.BodyHeight));
                world.After(mark,pose,color,.86f,3.1f+returnTo.magnitude);
                return true;
            }
        }
    }

    // 只给辅术声明一次能力，不按两术的名字配对。相同的回执和法体可以接给未来的谱。
    private static readonly Dictionary<string,Aspect> aspects=new(StringComparer.Ordinal)
    {
        ["v4.draw_blood"]=new(K.Damage,K.ResourceRestored|K.Healed,(e,_,pay)=>RecoverBlood(e,pay,true),
            B.ReturningBlood,new Pigment("#371633","#73123c","#ae173e","#ef4748","#ffdf98","#ff7144")),
        ["v4.draw_paper"]=new(K.Repaired,K.ResourceRestored,Inscribe,B.TornWrit,Pigment.Bronze),
        ["v4.twin_gaze"]=new(K.Released,K.None,TakeLikeness,B.PrintPelt,Pigment.Jade,
            r=>r.Shape is PlacedArt {Independent:false}),
        ["v4.venom_dart"]=new(K.Actor,K.StatusApplied,(e,_,pay)=>!pay||HeavenArts.TryPoison(e),
            B.PoisonKernel,Pigment.Jade),
        ["v4.order_doll"]=new(K.Released,K.Arrived,CarryPost,B.MarionetteJoint,Pigment.Steel,
            r=>r.Shape is PlacedArt {Linked:true}),
        ["v4.drive_relic"]=new(K.Damage,K.ResourceRestored,StoreForce,B.BottleThunder,Pigment.Arc,
            r=>r.Material==SpellV4Decorations.Lightning, BindRelic),
        ["v4.raise_dead"]=new(K.Grown,K.ResourceDrained,Fertilise,B.BoneOrchid,Pigment.Spirit),
        ["v4.gold_bones"]=new(K.Arrived,K.StatusApplied,FortifyStep,B.WineCoat,Pigment.Bronze,
            r=>r.Shape is IWorldSpellBody),
        ["v4.foresee"]=new(K.Released,K.None,PreparePost,B.ForecastPins,Pigment.Arc,
            r=>r.Shape is PlacedArt {Linked:true})
    };

    /// <summary>登记时选定可用的一手，运行时不按招式名查表。</summary>
    internal static EffectRule Borrow(SpellStage stage,SpellRecipe main,SpellRecipe source,float price) =>
        aspects.TryGetValue(stage.Spell,out var aspect) ? aspect.Join(stage,main,source,price)
            : throw new InvalidDataException("此术未登记能借出的本领");

    /// <summary>实笔落成才按工坊制符规矩封一张。已有余符时不覆盖，也不重复支出。</summary>
    private static bool Inscribe(SpellEffectContext e,ActorExtend owner,bool pay)
    {
        if (e.Result.Subject!=SpellSubject.Position || e.Result.Amount<=0 ||
            CraftTradition.Print(owner,default,1+owner.GetCultisys<Xian>().CurrLevel,pay)<=0) return false;
        if(pay)e.Emit(new(K.ResourceRestored,e.Result.Point,owner.Base.id,1));
        return true;
    }

    /// <summary>只借契兽的种属。名字、血脉、主人、装备和寿命仍归原兽。</summary>
    private static bool TakeLikeness(SpellEffectContext e,ActorExtend owner,bool pay)
    {
        var cast=(WorldSpellCast)e.World;
        var beast=LivingArt.Nearby(owner,CultivateMethods.WildWay,12);
        if (beast==null || !SpiritBond.IsKeeper(owner.Base) || SpiritBond.Other(owner.Base)!=beast ||
            cast.Local!=null && cast.Local.FindPerson(beast.id)==null) return false;
        if(pay)cast.PulseFor(e.Part).Likeness=beast.asset;
        return true;
    }

    /// <summary>必须是这个人刚种在该格的那株。遗留用掉一具，品系、成长与收获均沿用活株资料。</summary>
    private static bool Fertilise(SpellEffectContext e,ActorExtend owner,bool pay)
    {
        if (e.Result.Subject!=SpellSubject.Position || ((WorldSpellCast)e.World).Local!=null ||
            ArtCourse.Read(owner,CultivateMethods.SpringWay.id)?.Care is not { } bed ||
            PracticeShares.Read(owner) is not { Lot: {Count:>0} lot } balance) return false;
        var tree=World.world.units.get(bed.Child>0?bed.Child:bed.Root);
        if (tree==null || !tree.isAlive() || tree.asset!=Actors.Plant ||
            tree.current_tile!=GroundCoverageV4.At(e.Result.Point) || PlantHarvest.Kind(tree) is not { } species) return false;
        if (!pay) return true;
        PracticeShares.SpendLot(owner,balance);
        tree.data.get("cw.strain",out int old,0);
        tree.data.set("cw.strain",Mathf.Max(old,Mathf.Clamp(Mathf.CeilToInt(lot.Strength),2,5)));
        PlantHarvest.Feed(tree,species,.21f);
        e.Emit(new(K.ResourceDrained,tree.current_position,lot.Source,1,subject:SpellSubject.Object));
        return true;
    }

    /// <summary>借酒力以步养身，酒意越长护得越久。已有更强护持不续扣。</summary>
    private static bool FortifyStep(SpellEffectContext e,ActorExtend owner,bool pay)
    {
        float wine=Mathf.Min(5,(float)TableArt.Wine(owner));
        if (wine<=0 || !Unarmoured(owner.Base) ||
            new SpellOperations.Recipient((WorldSpellCast)e.World,e.Result.Target).Person!=owner.Base) return false;
        float duration=2+wine*.7f;
        return !pay || SpellOperations.Affect(e,"guard",duration,a=>CombatStatusEffects.ApplyStrongestStats(
            a,StatusEffects.GuardBlessing,duration,12+wine*2,a,new BaseStats
                { [S.armor]=12+wine*2,[S.multiplier_speed]=.12f+wine*.035f,[S.size]=.18f+wine*.03f }));
    }

    /// <summary>吉先封一路，凶先护两处。预置仍受原阵上限、破阵和失子约束。</summary>
    private static bool PreparePost(SpellEffectContext e,ActorExtend owner,bool pay)
    {
        var cast=(WorldSpellCast)e.World;
        if (OracleArt.Pending(owner,CultivateMethods.LotsWay.id) is not { } sign ||
            e.Part.Recipe.Shape is not PlacedArt field) return false;
        if (pay)field.Anticipate(cast.PulseFor(e.Part),sign.Favorable?1:2);
        return true;
    }
}
