using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void BrushAndSealBook(Page art)
    {
        var black=new P("#14132b","#27263a","#414669","#728b9a","#ede9d9","#aedacc");
        var mineral=new P("#1b2731","#174654","#26776d","#83c398","#edf3c9","#cee3ef");
        var red=new P("#4b1e32","#86212b","#c73d28","#ef992e","#fff4a1","#ffd461");
        var paper=new P("#392f3b","#907254","#d4b983","#ffe9b5","#fffdeb","#dadbdc");
        art("ink_point",B.LoadedNib,black,on:K.StatusApplied,response:B.SplashDrop,tail:2.59f,
            travel:Course(.54f,.25f,1,.18f,.21f));
        art("ink_cut",B.BrushLine,black,on:K.Arrived,response:B.SplashDrop,beat:new(Front.Ripple,8.31f,.42f,.67f,.56f,directional:true));
        art("press_word",B.Impress,red,on:K.StatusApplied,response:B.CommandSeal);
        art("swift_word",B.RunningScript,black,Seat.Aid,K.StatusApplied,B.StepInk);
        art("lock_word",B.LockScript,red,on:K.StatusApplied,response:B.BrokenNote,beat:new(Front.Line,8.4f,.55f,.76f,.61f));
        art("finish_word",B.NewStroke,black,Seat.Exchange,K.Repaired,B.FlushInk);
        art("erase_word",B.EraseStroke,black,Seat.Exchange,K.ResourceDrained,B.SplashDrop);
        art("edict",B.Stelae,black,on:K.StatusApplied,response:B.BrowLock);

        art("splash_ink",B.RoamingCliff,mineral,on:K.StatusApplied,response:B.SplashDrop,tail:3.12f);
        art("paint_wall",B.MountainScreen,mineral,on:K.Intercepted,response:B.SplashDrop);
        art("brush_tiger",B.MottledHide,black,on:K.Arrived,response:B.FlushInk);
        art("fill_eyes",B.CinnabarPoint,red,on:K.StatusCleared,response:B.WakeLamp,
            beat:new(Front.Thread,8.36f,.23f,.71f,.58f));
        art("paint_bridge",B.DrawArch,mineral,Seat.Exchange,K.Repaired,B.NewLeaf);
        art("in_picture",B.EnterScroll,mineral,Seat.Exchange);
        art("shift_view",B.ExchangeHills,mineral,Seat.Exchange,K.TileChanged,B.UnsealEarth);
        art("unroll",B.RollingLandscape,mineral,on:K.Pulled,response:B.CrestFoam);

        art("paper_dart",B.TalismanLeaf,red,on:K.StatusApplied,response:B.BrokenNote,tail:2.61f);
        art("draw_paper",B.PrintSeal,red,Seat.Exchange,K.ResourceRestored,B.CommandSeal);
        art("call_paper",B.HookedPaper,red,on:K.Pulled,response:B.WrongWay,beat:new(Front.Thread,8.46f,.34f,.87f,.71f));
        art("close_seal",B.PaperScreen,red,on:K.Intercepted,response:B.PaperShreds);
        art("paper_decoy",B.ShadowTalisman,red,on:K.Arrived,response:B.PaperShreds);
        art("paper_army",B.FoldedGuard,red,on:K.StatusApplied,response:B.Shackle);
        art("burn_seal",B.CinderCharm,red,on:K.StatusApplied,response:B.Wick,beat:new(Front.Ripple,7.36f,.59f,.94f,.68f,directional:true));
        art("chain_seal",B.TalismanTie,red,on:K.StatusApplied,response:B.PinStrike);

        art("paper_cut",B.PaperRazor,paper,on:K.StatusApplied,response:B.PaperShreds,tail:1.44f);
        art("make_sheet",B.Mould,paper,Seat.Exchange,K.Grown,B.FlushInk);
        art("fold_paper",B.Creases,paper,Seat.Exchange);
        art("paper_substitute",B.Silhouette,paper,on:K.Arrived,response:B.PaperShreds);
        art("paper_crane",B.Crane,paper,on:K.StatusCleared,response:B.WakeLamp,tail:2.34f,
            travel:Course(1.17f,1.73f,1,.89f,.43f));
        art("paper_man",B.PaperSoldier,paper,on:K.StatusApplied,response:B.CommandSeal);
        art("close_scroll",B.RollUp,paper,on:K.StatusApplied,response:B.Shackle,
            beat:new(Front.Line,8.37f,.49f,.96f,.73f));
        art("paper_sky",B.WalledPaper,paper,on:K.Intercepted,response:B.PaperShreds);
    }
}
