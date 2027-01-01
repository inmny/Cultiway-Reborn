using System.Collections.Generic;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    /// <summary>同一门内，准备、施展、收回与修补均可单独领悟。器物从原工序来。</summary>
    private static void AddCraft(Dictionary<string,Line> books)
    {
        books.Add("elixir",new("tame_flame","seal_kiln",
            ["elixir_flame","warm_kiln","herbal_fog","melt_pill","lead_herb","burst_pill"]));
        books.Add("healer",new("silver_needle","rekindle",
            ["diagnose","stop_blood","set_bone","expel_poison","lend_qi","close_pulse"]));
        books.Add("forge",new("drive_relic","treasure_song",
            ["quench_steel","draw_iron","mend_relic","chime_relic","split_weapon","mail_relic"]));
        books.Add("seal",new("paper_dart","chain_seal",
            ["draw_paper","call_paper","close_seal","paper_decoy","paper_army","burn_seal"]));
        books.Add("array",new("link_vein","death_array",
            ["set_flag","move_array","trap_array","guard_array","tear_array","reverse_array"]));
        books.Add("doll",new("puppet_thread","combine_dolls",
            ["order_doll","puppet_swap","sew_doll","share_mind","leave_doll","burst_doll"]));
    }
}
