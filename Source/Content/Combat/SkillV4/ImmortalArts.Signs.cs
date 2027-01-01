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
    /// <summary>预兆、复勘、验星和点灯都回到原来的行艺手册。推演只读已发生的事。</summary>
    private static IEnumerable<Art> Signs()
    {
        var lots=Course(()=>CultivateMethods.LotsWay,M.Yin,"neg",E.Neg);
        var survey=Course(()=>CultivateMethods.SurveyWay,M.Earth,"earth",E.Earth);
        var sky=Course(()=>CultivateMethods.StarWay,M.Yang,"pos",new ElementComposition(pos:1));
        yield return FromDesk(lots,()=>CultivateMethods.LotsWay,"ask_sign",T.Coin,K.StatusApplied,
            (p,_)=>!OracleArt.Awaiting(p,CultivateMethods.LotsWay));
        yield return lots.Edge("foresee",A.Throw,G.Orb,I.CoinToss,.51f,.34f,.89f,.67f,.54f,5,10,Delay);
        yield return lots.Travel("avoid_peril",I.HexStep,.68f,.67f,Landing);
        yield return lots.Work("trace_item",T.Tortoise,K.Arrived,TraceSupply);
        yield return With(lots.Network("proclaim",I.RiverPlan,3.19f,.72f,.91f,4,Weak),Triage(11));
        yield return lots.Work("bear_omen",T.RedLot,K.StatusApplied,TakeOmen);
        var redraft=lots.Work("change_lot",T.RedLot,K.StatusApplied,null,4,actor=>
        {
            var hand=actor.GetExtend();
            if(!OracleArt.Revise(hand,true))return default;
            bool positive=hand.GetComponent<CultivationPracticeState>().Omen.Favorable;
            return (new SpellEvent(K.StatusApplied,actor.current_position,actor.id,1,from:actor.current_position),
                positive?PracticeStep.Favorable:PracticeStep.Started,null);
        });
        var ready=redraft.Item1.Ready;
        redraft.Item1.Ready=actor=>ready(actor)&&OracleArt.Revise(actor.GetExtend(),false);
        yield return redraft;
        yield return lots.Operate("lamp_vow",T.OilCup,K.StatusApplied,OracleArt.Pledge);
        yield return lots.Edge("crack_shell",A.Heavy,G.Bolt,I.SplitShell,.52f,.53f,.54f,-.48f,.38f,6,15,Weak);
        yield return lots.Edge("hexagram",A.Cast,G.Seal,I.HexStep,.67f,.45f,.94f,.69f,.67f,6,10,Bind);

        yield return FromDesk(survey,()=>CultivateMethods.SurveyWay,"survey",T.NorthPlate,K.StatusApplied,
            (p,_)=>!OracleArt.Awaiting(p,CultivateMethods.SurveyWay));
        yield return survey.Edge("dragon_line",A.Pull,G.Drift,I.Lode,.54f,.45f,.83f,-.63f,.16f,5,9,ArtFlight.Move(-1.61f));
        yield return survey.Network("bind_site",I.Strata,3.23f,.82f,.86f,6,Bind,28);
        yield return FromDesk(survey,()=>CultivateMethods.SurveyWay,"move_breath",T.NorthPlate,K.Arrived,
            (p,_)=>OracleArt.Awaiting(p,CultivateMethods.SurveyWay));
        yield return With(survey.Edge("stem_vein",A.Throw,G.Needle,I.AnchorPin,.49f,.44f,.72f,.36f,.13f,7,12,Delay),Channel(-.24f));
        yield return With(survey.Edge("still_hill",A.Heavy,G.Press,I.RockPin,.78f,.6f,1.02f,-.77f,1.53f,8,16,Bind),Channel(.29f));
        yield return survey.Work("call_spring",T.Drop,K.TileChanged,
            (c,a,p,k)=>HeavenArts.ExchangeSoil(c,a,p,k,TileLibrary.shallow_waters),6);
        yield return survey.Work("turn_soil",T.Crag,K.TileChanged,
            (c,a,p,k)=>HeavenArts.ExchangeSoil(c,a,p,k,TileLibrary.soil_high),5);

        yield return sky.Edge("starbeck",A.Channel,G.Bolt,I.StellarRay,.53f,.39f,.73f,.71f,1.12f,5,13,ArtFlight.Move(1.3f));
        yield return sky.Edge("chart_star",A.Throw,G.Drift,I.StarTrace,.49f,.29f,1.02f,-1.41f,.61f,4,8,Expose);
        yield return sky.Travel("dipper_step",I.StarTrace,.72f,1.16f,Landing);
        yield return FromDesk(sky,()=>CultivateMethods.StarWay,"starlit",T.StarCore,K.Arrived,
            (p,_)=>OracleArt.Awaiting(p,CultivateMethods.StarWay));
        yield return sky.Edge("starfall",A.Heavy,G.Falling,I.FallingStar,.63f,.58f,1.18f,.17f,2.27f,7,19,Stagger);
        yield return sky.AtWork("shift_star",T.StarCore,K.StatusApplied,
            (p,pay,place)=>CultivateMethods.Active(p)==CultivateMethods.StarWay && ArtCourse.PassAt(p,pay,place),price:0);
        yield return FromDesk(sky,()=>CultivateMethods.StarWay,"borrow_hours",T.StarCore,K.StatusApplied,
            (p,_)=>!OracleArt.Awaiting(p,CultivateMethods.StarWay));
        yield return sky.Ground("wheel_sky",I.CelestialSphere,3.34f,6,.51f,.77f,10,5,Centre);
    }

    /// <summary>卜物只为出卦人指路，手里的真材不因被看见而改主。</summary>
    private static SpellEvent TraceSupply(WorldSpellCast cast,Actor actor,Vector2 aim,string key)
    {
        var guest=HeavenArts.Nearest(cast,actor,aim,key);
        if(guest==null || !guest.GetExtend().GetItems().Any(MaterialWorkshop.Available))return default;
        return new(K.Arrived,guest.current_position,guest.id,1,from:actor.current_position);
    }

    private static SpellEvent TakeOmen(WorldSpellCast cast,Actor actor,Vector2 aim,string key)
    {
        var guest=HeavenArts.Nearest(cast,actor,aim,key);
        if(guest==null||!OracleArt.Shelter(actor.GetExtend(),guest.GetExtend()))return default;
        return new(K.StatusApplied,guest.current_position,guest.id,1,from:actor.current_position);
    }

    /// <summary>只取本击落点实际压住的脉节。阵列再大，每次施法也只能影响一节。</summary>
    private static EffectRule Channel(float delta) => new(K.Damage|K.Expired,e=>
    {
        var cast=(WorldSpellCast)e.World;
        Vector2 at=e.Result.Point;
        if(cast.Local!=null || !cast.Allows(at) || GroundCoverageV4.At(at) is not { } tile ||
           WorldboxGame.I.SpiritVeins?.GetSectionAtTile(tile.tile_id) is not { } section)return;
        float change=section.Open(delta);
        if(change>0)e.Emit(new(delta>0?K.Repaired:K.ResourceDrained,at,tile.tile_id,change,subject:SpellSubject.Tile));
    },R.OncePerCast,emits:delta>0?K.Repaired:K.ResourceDrained);
}
