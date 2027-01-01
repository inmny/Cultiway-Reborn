using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void LivingBook(Page art)
    {
        var leaf=new P("#142f35","#2c593e","#4e9134","#a2d03f","#fff4a2","#fad887");
        var fur=new P("#251728","#512b37","#ad5233","#eb9c49","#ffe5a3","#fff8d8");
        var honey=new P("#311e32","#702f2e","#c25e26","#f7b432","#fff8ae","#c3f2dc");
        var tea=new P("#23313e","#295446","#478c67","#adcc65","#fff6b9","#dfedcf");
        var soup=new P("#3d202e","#804033","#c86c37","#eeb445","#ffeeb4","#fffbe7");
        var wine=new P("#341835","#79253a","#b23645","#ea6843","#ffdb7f","#ffeebe");

        art("draw_roots",B.WalkingRoot,leaf,on:K.Pulled,response:B.UnsealEarth,tail:3.54f);
        art("sprout_pulse",B.OpenSprout,leaf,Seat.Detail,K.Grown,B.NewLeaf);
        art("bind_vine",B.BriarHook,leaf,on:K.StatusApplied,response:B.RootSnare,
            beat:new(Front.Thread,8.56f,.44f,1.11f,.78f));
        art("wood_pass",B.BambooSlip,leaf,Seat.Trace,K.Healed,B.RegainColour,tail:4.87f);
        art("sow_lot",B.PlantSeed,leaf,Seat.Exchange,K.Grown,B.NewLeaf);
        art("graft",B.JoinBranch,leaf,Seat.Exchange,K.Grown,B.GraftBud);
        art("pollen_mist",B.MistFlower,leaf,on:K.StatusApplied,response:B.PollenSpots,tail:2.63f);
        art("wake_tree",B.StirTree,leaf,Seat.Relief,on:K.Grown,response:B.NewLeaf);

        art("beast_word",B.LowGrowl,fur,on:K.StatusApplied,response:B.WildEyes,
            beat:new(Front.Ripple,8.52f,.37f,.79f,.58f,directional:true,manifest:true));
        art("call_beast",B.Whistle,fur,Seat.Exchange,K.Arrived,B.PawPad);
        art("twin_gaze",B.FoxMirror,P.Glass,on:K.StatusCleared,response:B.WakeLamp,tail:1.89f);
        art("same_breath",B.TwinHearts,leaf,Seat.Wear,K.Healed,B.PetHeart);
        art("beast_mail",B.FurMantle,fur,Seat.Wear,K.StatusApplied,B.PawPad);
        art("borrow_strength",B.LowPounce,fur,on:K.Arrived,response:B.GroundScud,
            beat:new(Front.Line,8.37f,.47f,.61f,1.09f));
        art("join_spirit",B.SpiritAntlers,P.Glass,Seat.Wear,K.StatusApplied,B.WildEyes);
        art("drive_pack",B.HuntingCircle,fur,on:K.Arrived,response:B.PawPad);

        art("attract_insect",B.Forager,honey,on:K.StatusApplied,response:B.PollenSpots,tail:2.67f);
        art("pollinate",B.VisitBud,honey,Seat.Exchange,K.Grown,B.GraftBud);
        art("scout",B.DartingBee,leaf,on:K.StatusCleared,response:B.WakeLamp,tail:4.3f);
        art("insect_screen",B.VeilingWings,honey,on:K.Intercepted,response:B.StartledWings);
        art("split_hive",B.HatchComb,honey,Seat.Exchange,K.Arrived,B.StartledWings);
        art("moult",B.CastShell,leaf,on:K.Healed|K.StatusCleared,response:B.StartledWings,tail:1.74f);
        art("migrate",B.ScentRoute,honey,Seat.Exchange);
        art("gather_hive",B.DancingCloud,honey,on:K.StatusApplied,response:B.PollenSpots);

        art("draw_spring",B.DrawPool,tea,on:K.Pulled,response:B.CrestFoam,
            beat:new(Front.Inward,8.27f,.43f,.99f,.48f,manifest:true));
        art("snow_brew",B.SnowCap,P.Glass,on:K.StatusApplied,response:B.SteamOff,tail:2.56f);
        art("clear_tea",B.LiftHaze,tea,Seat.Aid,K.StatusCleared,B.Unlace);
        art("sweet_return",B.SecondBrew,tea,Seat.Aid,K.ResourceRestored,B.NewLeaf);
        art("disperse_haze",B.FragrantAir,tea,on:K.StatusCleared,response:B.WakeLamp,
            beat:new(Front.Ripple,8.36f,.32f,.81f,.76f,directional:true));
        art("focus_tea",B.LoneBud,tea,Seat.Aid,K.StatusApplied,B.FlareKnot);
        art("share_tea",B.PouringTea,tea,Seat.Exchange);
        art("wash_dust",B.JadePond,tea,on:K.Healed,response:B.RegainColour);

        art("knife_work",B.ChefSlice,soup,on:K.StatusApplied,response:B.PinStrike,
            beat:new(Front.Thrust,2.32f,.284f,.47f,0,manifest:true,path:new(.32f,.031f,.06f,.34f,start:.22f,finish:.59f,baseReach:.31f)));
        art("cooking_flame",B.HearthFire,soup,on:K.StatusApplied,response:B.Wick,tail:2.13f);
        art("split_meal",B.ServeDish,soup,Seat.Exchange);
        art("warm_meal",B.WarmBroth,soup,Seat.Aid,K.Healed,B.RegainColour);
        art("nourish",B.Dates,soup,Seat.Aid,K.ResourceRestored,B.FlareKnot);
        art("taste_venom",B.SilverPick,P.Steel,on:K.StatusCleared,response:B.ExtractThorn,tail:1.79f);
        art("feast",B.SeatedGuests,soup,Seat.Exchange);
        art("hundred_flavours",B.StackedBaskets,soup,on:K.Healed,response:B.RegainColour);

        art("wine_arrow",B.ClaretJet,wine,on:K.StatusApplied,response:B.DrunkPetal,tail:4.87f);
        art("drunk_step",B.Stumble,wine,Seat.Trace,K.Arrived,B.SplashDrop,tail:5.47f);
        art("light_wine",B.TrailOfFire,wine,on:K.StatusApplied,response:B.Wick,tail:5.83f);
        art("drunk_fist",B.TipsyBlow,wine,on:K.Arrived,response:B.WeightDrop,
            beat:new(Front.Thrust,2.71f,.484f,.75f,0,sweep:true,path:new(.563f,.039f,.55f,.86f,start:.42f,finish:.85f,baseReach:.29f)));
        art("sober",B.SoberUp,P.Glass,Seat.Wear,K.StatusCleared,B.ClearDraught);
        art("inebriate",B.UpendJar,wine,Seat.Wear,K.StatusApplied,B.DrunkPetal);
        art("hold_wine",B.ImmovableCup,wine,Seat.Wear,K.StatusApplied,B.WeightDrop);
        art("wine_fog",B.IntoxicatingMist,wine,on:K.StatusApplied,response:B.DrunkPetal);
    }
}
