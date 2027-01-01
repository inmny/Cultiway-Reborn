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
    /// <summary>本坊自有的空闲材料才可直接加工。借料、托管、他人的委托与实名作品均交给原经营入口。</summary>
    private static bool StockFree(ActorExtend hand,Entity item)
    {
        if(!Loose(item) || !MaterialWorkshop.Available(item) || !item.TryGetComponent(out MaterialLot lot) ||
           string.IsNullOrEmpty(lot.Batch) || lot.MakerSeal!=0 || lot.ConsignedCity!=0)return false;
        var claim=TradePractice.Claim(hand);
        return claim==null || claim.Ticket==null || PracticeShares.Today(hand)>=claim.Until;
    }

    /// <summary>原料与成品均用工坊已有的实际转化。行术只选择工序，不再抄一份配方或预估收率。</summary>
    private static Func<ActorExtend,bool,bool> CutStock(string form) => (owner,pay)=>
    {
        if(owner.Base.isFighting())return false;
        foreach(var item in owner.GetItems())
        {
            if(!StockFree(owner,item) || !MaterialWorkshop.Options(item).Any(v=>v.Form==form))continue;
            return !pay || MaterialWorkshop.TryProcess(owner.Base,item,form,out _);
        }
        return false;
    };

    private static ArtOffering Raw(string form,int limit=1) => (owner,pay)=>
        SingleUse(owner,pay,i=>StockFree(owner,i)&&i.GetComponent<MaterialLot>().Form==form,limit);

    private static IEnumerable<Art> Workshops()
    {
        var forge=Course(()=>CultivateMethods.OreWay,M.Fire,"fire",E.IronFire);
        var steel=Course(()=>CultivateMethods.OreWay,M.Metal,"iron",E.Iron,Raw("Tempered"));
        yield return forge.Perform("melt_ore",T.HotSteel,K.Grown,CutStock("Ingot"));
        yield return forge.Perform("temper_ore",T.ForgeHead,K.Grown,CutStock("Tempered"));
        yield return forge.Edge("iron_sand",A.Throw,G.Drift,I.Grit,.56f,.28f,.81f,-.64f,.13f,5,12,Stagger);
        yield return steel.Guard("forge_ward",T.ScaleMail,Shroud,Unarmoured,true);
        yield return forge.Work("gather_ore",T.HotSteel,K.Arrived,(c,a,p,k)=>HeavenArts.Deliver(c,a,p,k,true));
        yield return forge.Edge("shake_anvil",A.Heavy,G.Strike,I.Quench,.71f,.46f,.59f,.22f,.92f,6,17,ArtFlight.Move(2.4f));
        yield return forge.Ground("hundred_heat",I.BlastForge,3.21f,5,.69f,.84f,9,6,ArtFlight.Bind(()=>StatusEffects.Burn));
        yield return steel.Edge("cast_weapon",A.Slash,G.Blade,I.HotBlade,.55f,.59f,.71f,1.36f,.41f,5,24,Weak);

        School Pulp(ArtOffering take=null)=>Course(()=>CultivateMethods.PaperWay,M.Wood,"wood",E.Wood,take);
        var sheet=Pulp();
        yield return sheet.Perform("make_sheet",T.Paper,K.Grown,CutStock("Paper"));
        yield return sheet.Perform("fold_paper",T.FoldedBird,K.Grown,CutStock("Folded"));
        yield return sheet.Edge("paper_cut",A.Slash,G.Blade,I.Origami,.47f,.32f,.77f,1.48f,.53f,4,11,Delay);
        yield return Pulp(Raw("Folded")).Double("paper_substitute",I.PaperShadow);
        yield return sheet.Edge("paper_crane",A.Throw,G.Drift,I.Crane,.53f,.46f,1.17f,-1.83f,.62f,6,12,Expose);
        yield return Manuscripts(Pulp(Raw("Folded",12)).Edge("paper_man",A.Summon,G.Barrage,I.PaperShadow,
            .51f,.58f,.96f,-.63f,.83f,7,15,Stagger));
        yield return sheet.Edge("close_scroll",A.Pull,G.Lash,I.Furl,.56f,.41f,.96f,.71f,.13f,5,10,Bind);
        yield return sheet.Network("paper_sky",I.Papercity,3.12f,.76f,.82f,5,Delay,18);

        var still=Course(()=>CultivateMethods.StillWay,M.Water,"water",E.Water);
        var oil=Course(()=>CultivateMethods.StillWay,M.Wood,"wood",E.Wood,Raw("Refined"));
        yield return still.Edge("gather_dew",A.Pull,G.Orb,I.Condenser,.53f,.42f,.94f,.63f,.74f,5,10,ArtFlight.Move(-1.48f));
        yield return still.Perform("distil",T.DewGlass,K.Grown,CutStock("Refined"));
        yield return still.Edge("separate_venom",A.Throw,G.Needle,I.VenomThread,.43f,.34f,.78f,1.41f,.14f,6,11,
            ArtFlight.Bind(()=>StatusEffects.Poison));
        yield return still.Perform("condense_juice",T.Drop,K.Grown,CutStock("Extract"));
        yield return still.Perform("separate",T.ShardViolet,K.Grown,CutStock("Separate"));
        yield return still.Edge("corrode",A.Cast,G.Drift,I.AcidDrops,.71f,.67f,1.14f,-.95f,.24f,7,13,Weak);
        yield return oil.Guard("restore_form",T.DewGlass,CleanVenom,a=>CombatStatusEffects.HasStatus(a,StatusEffects.Poison),
            true,K.StatusCleared);
        yield return still.Ground("marrow",I.Alembic,2.78f,5,.66f,.56f,9,5,Drain);
    }
}
