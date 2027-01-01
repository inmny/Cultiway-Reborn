using System.Collections.Generic;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    /// <summary>布卦、地脉与商货各有凭据，招式组合仍由通用配方审核。</summary>
    private static void AddTrades(Dictionary<string,Line> books)
    {
        books.Add("lots",new("foresee","proclaim",
            ["ask_sign","avoid_peril","trace_item","bear_omen","change_lot","lamp_vow",
             "crack_shell","hexagram"]));
        books.Add("compass",new("dragon_line","bind_site",
            ["survey","move_breath","stem_vein","still_hill","call_spring","turn_soil"]));
        books.Add("sky",new("starbeck","wheel_sky",
            ["chart_star","dipper_step","starlit","starfall","shift_star","borrow_hours"]));
        books.Add("smelt",new("iron_sand","hundred_heat",
            ["melt_ore","temper_ore","forge_ward","gather_ore","shake_anvil","cast_weapon"]));
        books.Add("pulp",new("paper_cut","paper_sky",
            ["make_sheet","fold_paper","paper_substitute","paper_crane","paper_man","close_scroll"]));
        books.Add("sap",new("gather_dew","marrow",
            ["distil","separate_venom","condense_juice","separate","corrode","restore_form"]));
        books.Add("market",new("abacus_bead","gather_wealth",
            ["assay","price_lot","swap_stock","borrow_gold","share_gold","money_line",
             "weigh_fate"]));
        books.Add("convoy",new("clear_pass","guard_cart",
            ["guard_patron","lock_goods","follow_track","rear_guard","rush_pass","call_flag"]));
        books.Add("pledge",new("vermillion","bond_law",
            ["sign_note","test_seal","reclaim_gold","seal_bond","stand_surety","broken_word",
             "ink_clamp","pledge_arrow"]));
    }
}
