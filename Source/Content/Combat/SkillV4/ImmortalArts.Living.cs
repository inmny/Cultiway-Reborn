using Cultiway.Content.YaoBeasts;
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
    /// <summary>山泽三门共有一条规矩。认原物和实地，不为施展法术临时伪造契约。</summary>
    private static IEnumerable<Art> Living()
    {
        var garden=Course(()=>CultivateMethods.SpringWay,M.Wood,"wood",E.Wood);
        var plot=Course(()=>CultivateMethods.SpringWay,M.Wood,"wood",E.Wood,BoundLife(()=>CultivateMethods.SpringWay));
        yield return garden.Edge("draw_roots",A.Pull,G.Lash,I.RootTip,.49f,.31f,.76f,.84f,.13f,5,9,ArtFlight.Move(-1.73f));
        yield return garden.Edge("bind_vine",A.Cast,G.Lash,I.Vine,.54f,.44f,1.02f,-1.12f,.23f,5,6,Bind);
        yield return garden.AtWork("sow_lot",T.SeedPod,K.Grown,OrchardPractice.StartBed,price:0);
        yield return plot.Work("graft",T.Fruit,K.Grown,Graft);
        yield return garden.Edge("pollen_mist",A.Throw,G.Drift,I.FallBlossom,.73f,.36f,1.01f,.57f,.89f,6,7,
            ArtFlight.Bind(()=>StatusEffects.Poison));
        yield return With(plot.Ground("wake_tree",I.GreenPillar,3.22f,4,.84f,.76f,9,6,Bind),
            new(K.Released,NourishRoot,R.OncePerCast,emits:K.Grown));

        var keeper=Course(()=>CultivateMethods.WildWay,M.Water,"water",E.Water);
        var pet=Course(()=>CultivateMethods.WildWay,M.Water,"water",E.Water,BoundLife(()=>CultivateMethods.WildWay));
        yield return keeper.AtWork("call_beast",T.Paw,K.Arrived,CallFamiliar,price:0);
        yield return pet.Edge("twin_gaze",A.Pull,G.Drift,I.ScoutEye,.53f,.4f,.9f,-1.31f,.32f,5,9,Expose);
        yield return With(keeper.Edge("beast_word",A.Channel,G.Thunder,I.BeastRoar,.63f,.43f,.73f,.23f,.56f,6,9,Stagger),
            new(K.Damage,OrderFamiliar,R.OncePerCast,emits:K.StatusApplied));
        yield return pet.Guard("same_breath",T.Paw,HealCompanion,a=>InjuredCompanion(a),result:K.Healed);
        yield return pet.Guard("beast_mail",T.ScaleMail,Shroud,Unarmoured);
        yield return pet.Edge("borrow_strength",A.Heavy,G.Strike,I.PawStrike,.83f,.53f,.48f,.23f,.32f,6,21,ArtFlight.Move(2.68f));
        yield return With(pet.Ground("drive_pack",I.Pack,3.08f,5,.55f,.53f,10,6,ArtFlight.Move(1.32f)),
            new(K.Damage,OrderFamiliar,R.OncePerCast,emits:K.StatusApplied));
        yield return pet.Guard("join_spirit",T.Antler,FortifyPair,Unarmoured,result:K.StatusApplied|K.ResourceRestored,cost:8);

        var naturalist=Course(()=>CultivateMethods.SwarmWay,M.Wood,"wood",E.Wood);
        var brood=Course(()=>CultivateMethods.SwarmWay,M.Wood,"wood",E.Wood,BoundLife(()=>CultivateMethods.SwarmWay));
        yield return naturalist.Edge("attract_insect",A.Cast,G.Drift,I.Nectar,.54f,.36f,.78f,1.04f,.18f,4,9,Weak);
        yield return brood.Ground("gather_hive",I.CloudOfBees,2.91f,5,.57f,.63f,9,4,Delay);
        yield return brood.AtWork("pollinate",T.Flower,K.Grown,Visit,price:0);
        yield return brood.Edge("scout",A.Pull,G.Needle,I.MessengerBee,.43f,.18f,.61f,.54f,.59f,4,6,Expose);
        yield return brood.Wall("insect_screen",I.HiveScreen,.3f,3.4f,20);
        yield return brood.AtWork("split_hive",T.Bee,K.Arrived,Breed,price:0);
        yield return With(brood.Edge("moult",A.FoldedElbow,G.Orb,I.Chrysalis,.61f,.52f,.93f,-.65f,.73f,6,13,Stagger),
            new(K.Damage,RenewInsect,R.OncePerCast,emits:K.Healed|K.StatusCleared));
        yield return brood.Work("migrate",T.Bee,K.Arrived,Migrate);
    }

    private static ArtOffering BoundLife(Func<CultivateMethodAsset> chapter) =>
        (owner,_)=>LivingArt.Nearby(owner,chapter(),12) is { } life?
            LivingArt.Potency(LivingArt.Lessons(life),owner.GetCultisys<Xian>().CurrLevel):0;

    /// <summary>穗和砧须为本人同一册的两株。取自原株的性状高于砧木才可留下新性状。</summary>
    private static SpellEvent Graft(WorldSpellCast cast,Actor actor,Vector2 point,string permission)
    {
        var page=ArtCourse.Read(actor.GetExtend(),CultivateMethods.SpringWay.id);
        if(page?.Care is not {Root:>0,Child:>0} book || book.Root==book.Child)return default;
        var tree=World.world.units.get(book.Root);var bud=World.world.units.get(book.Child);
        if(tree==null||bud==null||!tree.isAlive()||!bud.isAlive()||tree.asset!=Actors.Plant||bud.asset!=Actors.Plant||
            ModClass.I.SubWorldManager.IsAway(tree)||ModClass.I.SubWorldManager.IsAway(bud))return default;
        if((tree.current_position-point).sqrMagnitude<(bud.current_position-point).sqrMagnitude)(tree,bud)=(bud,tree);
        if((bud.current_position-point).sqrMagnitude>2.25f || (tree.current_position-bud.current_position).sqrMagnitude>49 ||
            PlantHarvest.Kind(bud)?.Shape!=PlantHarvest.Kind(tree)?.Shape||!cast.Allows(tree.current_position,permission)||
            !cast.Allows(bud.current_position,permission))return default;
        tree.data.get("cw.strain",out int source,0);
        bud.data.get("cw.strain",out int before,0);
        if(source<=before)return default;
        bud.data.set("cw.strain",source);
        page.Effective++;
        return new(K.Grown,bud.current_position,bud.id,source-before,from:tree.current_position);
    }

    private static void NourishRoot(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        if(cast.Local!=null||cast.PresentAuthor is not { } actor ||
           LivingArt.Nearby(actor.GetExtend(),CultivateMethods.SpringWay,12) is not { } tree ||
           PlantHarvest.Kind(tree) is not { } species||!cast.Allows(tree.current_position))return;
        float fed=PlantHarvest.Feed(tree,species,.17f);
        if(fed>0)e.Emit(new(K.Grown,tree.current_position,tree.id,fed));
    }

    private static bool CallFamiliar(ActorExtend owner,bool spend,Action<Vector2,Vector2?> arrived)
    {
        if(!SpiritBond.IsKeeper(owner.Base))
        {
            if(!ArtCourse.Act(owner,spend))return false;
            if(spend)
            {
                var animal=SpiritBond.Other(owner.Base);
                arrived(animal!=null&&!ModClass.I.SubWorldManager.IsAway(animal)?animal.current_position:owner.Base.current_position,null);
            }
            return true;
        }
        if(SpiritBond.Other(owner.Base) is not { } pet || !pet.isAlive() || pet.has_attack_target ||
            ModClass.I.SubWorldManager.IsAway(pet))return false;
        if(spend)
        {
            arrived(pet.current_position,null);
            SpiritBond.Rally(owner.Base);
        }
        return true;
    }

    private static void OrderFamiliar(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        if(cast.Local!=null || cast.PresentAuthor is not { } master ||
            LivingArt.Nearby(master.GetExtend(),CultivateMethods.WildWay,12) is not { } pet ||
            new SpellOperations.Recipient(cast,e.Result.Target).Person is not { } foe)return;
        if(SpiritBond.Defend(master,pet,foe))e.Emit(new(K.StatusApplied,foe.current_position,foe.id,1));
    }

    private static bool InjuredCompanion(Actor actor) =>
        LivingArt.Nearby(actor.GetExtend(),CultivateMethods.WildWay,12) is { } companion && (Hurt(companion)||Hurt(actor));

    private static void HealCompanion(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        if(cast.Local!=null||cast.PresentAuthor is not { } a||
            LivingArt.Nearby(a.GetExtend(),CultivateMethods.WildWay,12) is not { } pet)return;
        float gain=SpellOperations.Heal(pet,13);
        if(gain>0)e.Emit(new(K.Healed,pet.current_position,pet.id,gain));
        Soothe(e,9);
    }

    private static void FortifyPair(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        Fortify(e);
        if(cast.Local==null && cast.PresentAuthor is { } a &&
            LivingArt.Nearby(a.GetExtend(),CultivateMethods.WildWay,12) is { } pet &&
            BarkShelterCast.ApplyGuard(a,pet,22).Changed)
            e.Emit(new(K.StatusApplied,pet.current_position,pet.id,1));
    }

    private static bool Visit(ActorExtend owner,bool pay,Action<Vector2,Vector2?> report)
    {
        var life=LivingArt.Nearby(owner,CultivateMethods.SwarmWay,6);
        return life!=null&&SwarmPractice.VisitFlowers(owner,ArtCourse.Read(owner,CultivateMethods.SwarmWay.id),
            life,owner.GetCultisys<Xian>().CurrLevel,pay,report);
    }

    private static bool Breed(ActorExtend owner,bool pay,Action<Vector2,Vector2?> report)
    {
        var page=ArtCourse.Read(owner,CultivateMethods.SwarmWay.id);
        var bug=LivingArt.Nearby(owner,CultivateMethods.SwarmWay,6);
        return bug!=null&&page.Days>=page.Next&&owner.GetCultisys<Xian>().CurrLevel>=2 &&
            LivingArt.Lessons(bug)>=3&&Farmstead.PairAt(owner,page,bug,pay,report);
    }

    private static void RenewInsect(SpellEffectContext e)
    {
        var cast=(WorldSpellCast)e.World;
        if(cast.Local!=null||cast.PresentAuthor is not { } owner ||
            LivingArt.Nearby(owner.GetExtend(),CultivateMethods.SwarmWay,12) is not { } bug)return;
        if(CombatStatusEffects.CleanseResult(bug,1).Changed)e.Emit(new(K.StatusCleared,bug.current_position,bug.id,1));
        float gain=SpellOperations.Heal(bug,8);
        if(gain>0)e.Emit(new(K.Healed,bug.current_position,bug.id,gain));
    }

    private static SpellEvent Migrate(WorldSpellCast cast,Actor a,Vector2 p,string permission)
    {
        var owner=a.GetExtend();
        var life=LivingArt.Nearby(owner,CultivateMethods.SwarmWay,10);
        if(life==null||life.isFighting()||!GroundCoverageV4.OpenGround(GroundCoverageV4.At(p)) ||
            !cast.Allows(life.current_position,permission)||!GroundCoverageV4.Clear(cast,life.current_position,p,true))return default;
        Vector2 from=life.current_position;
        if((from-p).sqrMagnitude<1)return default;
        HeavenArts.Move(life,p);
        return new(K.Arrived,p,life.id,Vector2.Distance(from,p),from:from);
    }
}
