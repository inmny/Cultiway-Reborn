using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using B = Cultiway.Content.Visuals.PixelFx.Brushwork;
using P = Cultiway.Content.Visuals.PixelFx.Pigment;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SchoolGestures
{
    private static void WildLimbsBook(Page art)
    {
        var bone=new P("#352337","#693846","#bf7c5a","#eeb984","#fff8db","#d64929");
        var blood=new P("#34142e","#832138","#b84639","#ef9165","#fff3c7","#fc4c36");
        var air=new P("#18203f","#33577e","#458fa1","#a2dfd0","#fff6cb","#8dc6ff");
        var shell=new P("#172a39","#236168","#288c89","#99cd75","#ffeea7","#70e0d7");
        var bristle=new P("#271e37","#564075","#795898","#c3a4b6","#ffdfbb","#f28879");
        var horn=new P("#202343","#424572","#84668d","#d8a96c","#fff7ab","#96e4f9");
        art("claw_gale",B.TalonGale,bone,on:K.StatusApplied,response:B.FurCuts,tail:2.99f);
        art("tear_hide",B.HookedSwipe,blood,on:K.StatusApplied,response:B.FurCuts,
            beat:new(Front.Thrust,2.23f,.29f,.57f,0,path:new(.46f,.07f,-.38f,start:.32f,finish:.71f)));
        art("wild_pounce",B.LeapingPaws,bone,Seat.Trace,K.Arrived,B.PawPad,tail:4.49f);
        art("grasp_claw",B.GatherClaw,bone,on:K.Pulled,response:B.PawPad,
            beat:new(Front.Thrust,2.51f,.43f,.79f,0,path:new(.41f,.13f,.47f,start:.46f)));
        art("back_rake",B.OverShoulder,P.Steel,on:K.Arrived,response:B.FurCuts,
            beat:new(Front.Thrust,2.38f,.33f,.68f,0,sweep:true,path:new(.53f,0,-.32f,-1.52f,finish:.84f)));
        art("hone_claw",B.HoneNails,bone,Seat.Wear,K.StatusApplied,B.Clang);
        art("blood_track",B.BrokenScent,blood,on:K.StatusCleared,response:B.WildEyes,tail:6.81f);
        art("rend_heavens",B.TalonField,bone,on:K.StatusApplied,response:B.Shackle);

        art("bite_deep",B.DeepBite,blood,on:K.Healed,response:B.BloodPulse,
            beat:new(Front.Thrust,2.31f,.38f,.63f,0,manifest:true,path:new(.39f,.14f,.19f,start:.34f,finish:.64f)));
        art("throat_lock",B.LockingTeeth,bone,on:K.StatusApplied,response:B.BrokenNote,
            beat:new(Front.Thrust,2.31f,.41f,.74f,0,path:new(.41f,.29f,-.31f,start:.38f,finish:.79f)));
        art("engulf",B.ThroatVortex,blood,on:K.Healed,response:B.BloodPulse,
            beat:new(Front.Thrust,2.67f,.61f,.99f,0,path:new(.47f,.16f,.17f,start:.48f,finish:.83f)));
        art("jaw_crush",B.JawCrusher,bone,on:K.StatusApplied,response:B.FurCuts,
            beat:new(Front.Thrust,2.46f,.66f,.71f,0,path:new(.51f,.12f,-.09f,start:.46f,finish:.67f)));
        art("show_teeth",B.Snarl,bone,on:K.Arrived,response:B.WeightDrop,
            beat:new(Front.Ripple,7.71f,.34f,.77f,.71f,directional:true));
        art("scent_blood",B.FollowBreath,blood,on:K.StatusCleared,response:B.WildEyes,
            beat:new(Front.Inward,8.34f,.39f,.93f,.36f,directional:true));
        art("tusk_guard",B.TuskFence,bone,on:K.Intercepted,response:B.Clang);
        art("mountain_maw",B.StoneJaws,blood,on:K.Pulled,response:B.CrestFoam);

        art("plume_edge",B.RazorPlume,air,on:K.StatusApplied,response:B.FurCuts,tail:2.74f);
        art("wing_beat",B.FlapGust,air,on:K.Arrived,response:B.GroundScud,
            beat:new(Front.Ripple,8.24f,.45f,.82f,.46f,directional:true));
        art("stoop",B.BankingDive,air,Seat.Trace,K.Arrived,B.ShedDown,tail:4.77f);
        art("wing_shield",B.FoldedWings,air,Seat.Wear,K.StatusApplied,B.ShedDown);
        art("cyclone_cut",B.Crosswind,air,on:K.Arrived,response:B.ShedDown,
            beat:new(Front.Line,8.46f,.41f,.73f,.93f));
        art("wing_talon",B.SkySnatch,air,on:K.StatusApplied,response:B.GroundScud,
            beat:new(Front.Thrust,2.79f,.51f,.81f,0,path:new(.49f,.061f,.34f,start:.43f)));
        art("return_feather",B.HomingDown,air,on:K.Intercepted,response:B.ShedDown,tail:1.73f);
        art("wing_storm",B.PinionsOfWind,air,on:K.Arrived,response:B.GroundScud);

        art("flying_scale",B.MirrorScute,shell,on:K.StatusApplied,response:B.Clang,tail:2.79f);
        art("harden",B.FitLamellae,shell,Seat.Wear,K.StatusApplied,B.Clang);
        art("rebound_scale",B.TurnedScales,shell,Seat.Native,K.Reflected,B.FlashScale);
        art("shed_scale",B.CastArmour,shell,Seat.Wear,K.StatusCleared,B.Unlace);
        art("scale_screen",B.NestedScales,shell,on:K.Intercepted,response:B.FlashScale);
        art("quill",B.HardQuill,shell,on:K.StatusApplied,response:B.PittedIron,
            beat:new(Front.Thrust,2.34f,.27f,.64f,0,path:new(.34f,.17f,.09f,baseReach:.17f)));
        art("reverse_scale",B.RaisedScale,shell,on:K.Arrived,response:B.WeightDrop,
            beat:new(Front.Thrust,2.68f,.49f,.73f,0,path:new(.37f,.039f,.23f,start:.28f,finish:.61f)));
        art("dragon_wall",B.DragonBulwark,shell,on:K.Intercepted,response:B.FlashScale);

        art("tail_sweep",B.WhippingTail,bristle,on:K.Arrived,response:B.GroundScud,
            beat:new(Front.Thrust,2.82f,.36f,.79f,0,sweep:true,manifest:true,path:new(.51f,0,.24f,1.48f,.16f,.84f)));
        art("constrict",B.TighteningLoop,bristle,on:K.StatusApplied,response:B.SilkWrap,
            beat:new(Front.Thrust,2.71f,.47f,.91f,0,path:new(.39f,.27f,.63f,start:.46f)));
        art("cast_tail",B.CastOffTail,bristle,Seat.Wear,K.StatusCleared,B.Unlace);
        art("twine_tail",B.SinuousTail,bristle,on:K.StatusApplied,response:B.SilkWrap,
            beat:new(Front.Line,3.29f,.41f,.99f,.84f));
        art("drag_tail",B.TailHook,bristle,on:K.Pulled,response:B.GroundScud,
            beat:new(Front.Thread,8.11f,.38f,.78f,.61f));
        art("tail_brush",B.PlumeTail,bristle,Seat.Aid,K.StatusApplied,B.FlashScale);
        art("tail_sting",B.ScorpionTip,bristle,on:K.StatusApplied,response:B.ExtractThorn,
            beat:new(Front.Thrust,2.65f,.39f,.61f,0,path:new(.34f,.13f,-.61f,start:.28f,finish:.57f)));
        art("coiling_hill",B.HeavyCoils,bristle,on:K.Pulled,response:B.PawPad);

        art("horn_bolt",B.AntlerArc,horn,on:K.StatusApplied,response:B.StarDust,
            beat:new(Front.Line,8.39f,.36f,.71f,.61f,manifest:true));
        art("butt",B.HeadLong,horn,Seat.Trace,K.Damage,B.WeightDrop,tail:3.81f);
        art("gore_screen",B.GoringHorn,horn,on:K.ObjectContact,response:B.SnappedEdge,
            beat:new(Front.Line,3.28f,.74f,.61f,.79f));
        art("lift_horn",B.LiftingHorn,horn,on:K.Arrived,response:B.WeightDrop,
            beat:new(Front.Thrust,2.69f,.45f,.76f,0,path:new(.44f,.07f,.23f,start:.34f)));
        art("rush_horn",B.HornRun,horn,Seat.Trace,K.StatusApplied,B.GroundScud,tail:4.71f);
        art("horn_hook",B.TineHook,horn,on:K.Arrived,response:B.FurCuts,
            beat:new(Front.Thrust,2.56f,.41f,.81f,0,sweep:true,path:new(.43f,.07f,.39f,-.97f,.37f,.77f)));
        art("hold_ground",B.BracedHead,horn,Seat.Wear,K.StatusApplied,B.WeightDrop);
        art("sky_horn",B.EarthTines,horn,Seat.Relief,on:K.Arrived,response:B.UnsealEarth);
    }
}
