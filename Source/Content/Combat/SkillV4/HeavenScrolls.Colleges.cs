using System.Collections.Generic;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    /// <summary>本命模型只决定研究方向。各环可以先读别的模型，再从已有领悟合成。</summary>
    private static void AddColleges(Dictionary<string,Line> books)
    {
        books.Add("elements",new("ember_arrow","crosswind",
            ["glacier_pike","arc_chain","slicing_gust","basalt_star","hail_ward","fire_gems"],ranks:10));
        books.Add("evocation",new("mana_bullet","mana_rapids",
            ["straight_ray","spark_burst","pressure_field","vacuum","levitate","boost_jump"],ranks:10));
        books.Add("defence",new("keeper_mark","firmament",
            ["glass_shield","refract","cleanse","threshold","toll_bell","break_sigil",
             "protect_ally"],ranks:10));
        books.Add("summoning",new("gate_hook","worldgates",
            ["conjure","translocate","pact","banish","ferry_light","hunting_wisp","gate_stride"],ranks:10));
        books.Add("necromancy",new("bone_spur","grave_winter",
            ["raise_bones","rot","direct_dead","grave_tithe","bone_cage","mend_spirit"],ranks:10));
        books.Add("alteration",new("mercury","all_forms",
            ["turn_stone","change_shape","enlarge","shrink","brittle","featherweight"],ranks:10));
        books.Add("telepathy",new("whisper","mindstorm",
            ["hypnosis","terror","dream_charm","mind_join","mind_lock","wake"],ranks:10));
        books.Add("arcana",new("ether_probe","sky_keep",
            ["unweave","transcribe","mana_snare","counterspell","inhibit","fold_gate"],ranks:10));
    }
}
