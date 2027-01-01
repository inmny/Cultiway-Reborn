using System.Collections.Generic;
using Cultiway.Content.YaoBeasts;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    /// <summary>六种身体本领和三种显性血脉共用五重悟法。</summary>
    private static void AddBestiary(Dictionary<string,Line> books)
    {
        books.Add("talon",new("claw_gale","rend_heavens",
            ["tear_hide","wild_pounce","grasp_claw","back_rake","hone_claw","blood_track"]));
        books.Add("fang",new("bite_deep","mountain_maw",
            ["throat_lock","engulf","jaw_crush","show_teeth","scent_blood","tusk_guard"]));
        books.Add("plume",new("plume_edge","wing_storm",
            ["wing_beat","stoop","wing_shield","cyclone_cut","wing_talon","return_feather"]));
        books.Add("hide",new("flying_scale","dragon_wall",
            ["harden","rebound_scale","shed_scale","scale_screen","quill","reverse_scale"]));
        books.Add("tails",new("tail_sweep","coiling_hill",
            ["constrict","cast_tail","twine_tail","drag_tail","tail_brush","tail_sting"]));
        books.Add("antler",new("horn_bolt","sky_horn",
            ["butt","gore_screen","lift_horn","rush_horn","horn_hook","hold_ground"]));
        books.Add("flood",new("dragon_water","drake_descent",
            ["call_wind","call_rain","dragon_cry","cloud_step","tide_pearl","seize_stream"]));
        books.Add("moonfox",new("foxfire","nine_tails",
            ["fox_charm","fox_image","moon_escape","moon_shard","dream_dust","veil_fox"]));
        books.Add("sunbird",new("sun_fire","solar_crow",
            ["rainbow_pass","scorch_plume","eat_sun","dawn_call","solar_dart","gold_claw"]));
        books["flood"].Interest=YaoAspect.Flood.Primary;
        books["moonfox"].Interest=YaoAspect.Fox.Primary;
        books["sunbird"].Interest=YaoAspect.Crow.Primary;
    }
}
