using System.Collections.Generic;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    /// <summary>以不同起手成篇。可以先走旁支，已有的弦音、落子和画虎原术直接入卷。</summary>
    private static void AddHumanities(Dictionary<string,Line> books)
    {
        books.Add("strings",new("plucked_string","battle_song",
            ["chord_blade","overtone","quiet_song","soul_chime","chord_step","resonate",
             "broken_string"]));
        books.Add("stones",new("play_stone","settle_board",
            ["enclose","give_stone","stone_swap","ko_fight","close_road","end_game"]));
        books.Add("script",new("ink_point","edict",
            ["ink_cut","press_word","swift_word","lock_word","finish_word","erase_word"]));
        books.Add("landscape",new("splash_ink","unroll",
            ["paint_wall","brush_tiger","fill_eyes","paint_bridge","in_picture","shift_view"]));
        books.Add("footpath",new("seek_vein","leave_mark",
            ["shorten_land","water_step","borrow_ridge","track","cross_sea","return_way"]));
        books.Add("balance",new("let_go","survival",
            ["take_hurt","prune","fill_gap","renounce","give_self","save_one"]));
    }
}
