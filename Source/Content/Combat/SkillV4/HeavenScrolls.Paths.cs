using System.Collections.Generic;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    /// <summary>举灯、入梦与超度均按独立原术学习。两个旁路各用不同起手。</summary>
    private static void AddPaths(Dictionary<string,Line> books)
    {
        books.Add("vow",new("grace_ray","vajra_palm",
            ["precept","sutra","exorcise_demon","redeem","monk_beads","mercy_step"]));
        books.Add("altar",new("votive","holy_precinct",
            ["give_incense","bless","invoke_guardian","divine_form","ward_house","temple_gate"]));
        books.Add("reverie",new("dream_entry","nightmare",
            ["dream_message","dream_double","dream_step","sleep_sand","wake_dream","night_parade"]));
        books.Add("causes",new("seek_origin","debt_net",
            ["retribution","shift_debt","cut_tie","cause_nail","mirror_law","cause_bridge"]));
        books.Add("rebirth",new("last_breath","six_paths",
            ["past_life","turn_wheel","new_life","white_ford","forget_river","spirit_lantern"]));
    }
}
