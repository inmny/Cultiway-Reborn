using System.Collections.Generic;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    /// <summary>武备决定哪些动作可以训练。斗气循个人呼吸，军阵还要有人接令。</summary>
    private static void AddOrders(Dictionary<string,Line> books)
    {
        books.Add("vitality",new("vigor_burst","war_ancestor",
            ["vigor_coat","awe","vigor_wing","spark_punch","vigor_shout","steady_breath",
             "blood_dash"],ranks:10));
        books.Add("company",new("flag_thrust","legion",
            ["mass_charge","cover_line","battle_order","full_attack","bow_screen","wind_banner",
             "beat_drum"],ranks:10));
    }
}
