using System.Collections.Generic;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    /// <summary>同一门课可以辅修。园中本株、同行活物、可用餐份和法衣随真实归属取用。</summary>
    private static void AddLiving(Dictionary<string,Line> books)
    {
        books.Add("garden",new("draw_roots","wake_tree",
            ["sprout_pulse","bind_vine","wood_pass","sow_lot","graft","pollen_mist"]));
        books.Add("beasts",new("beast_word","drive_pack",
            ["call_beast","twin_gaze","same_breath","beast_mail","borrow_strength","join_spirit"]));
        books.Add("hive",new("attract_insect","gather_hive",
            ["pollinate","scout","insect_screen","split_hive","moult","migrate"]));
        books.Add("tea",new("draw_spring","wash_dust",
            ["snow_brew","clear_tea","sweet_return","disperse_haze","focus_tea","share_tea"]));
        books.Add("kitchen",new("knife_work","hundred_flavours",
            ["cooking_flame","split_meal","warm_meal","nourish","taste_venom","feast"]));
        books.Add("wine",new("wine_arrow","wine_fog",
            ["drunk_step","light_wine","drunk_fist","sober","inebriate","hold_wine"]));
        books.Add("loom",new("draw_silk","weave_net",
            ["entwine","weave_shield","mend_robe","flying_shuttle","cut_thread","heaven_robe"]));
    }
}
