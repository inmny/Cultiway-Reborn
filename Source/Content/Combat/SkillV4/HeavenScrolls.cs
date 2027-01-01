using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Spells;
using R = Cultiway.Core.Skills.Spells.SpellFlightRoute;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using M = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;
using L = Cultiway.Core.Skills.Spells.SwarmLayout;
using B = Cultiway.Core.Skills.Spells.SwarmBond;
using A = Cultiway.Content.Combat.SkillV4.SpellV4Catalog;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>道统只提供领悟顺序与可复现的创法部件。成品按现有创法登记、收取法力、保存和传授。</summary>
internal static partial class HeavenScrolls
{
    /// <summary>一门道统的起手、落势和各境成品。进阶条件从已掌握的基础术和成品反推。</summary>
    internal sealed class Line
    {
        /// <summary>原术和接续依赖的原有编号。</summary>
        internal readonly string Basis, Finish;
        /// <summary>卷外经历只能提高领悟倾向，不给出施法资格或免费材料。</summary>
        internal Func<ActorExtend, bool> Interest;
        /// <summary>可以从旧术接回本卷的旁支。人物只保存原术本身。</summary>
        internal readonly string[] Related;
        /// <summary>可直接就学的各门原术。首传、接续用术与其余同门术地位相同。</summary>
        internal readonly string[] Basics;
        /// <summary>另一门原术起手的编法。只存草稿，悟成时才写进所属世界。</summary>
        internal readonly List<Branch> Branches = new();
        /// <summary>按本门境界排出主干变化，每一层都是可另行学习的正式配方。</summary>
        internal readonly string[] Keys;
        /// <summary>登记时只读的创法草稿。进入世界前按值复制。</summary>
        private readonly SpellV4Design[] designs;
        /// <summary>仅供本卷取出学习草稿，交给编译器前复制。</summary>
        internal SpellV4Design DesignAt(int rank) => designs[rank];

        /// <summary>卷首、收势和同门可学原术只列一次。未编入的层次不能进入学术目录。</summary>
        internal Line(string basis,string finish,string[] related,int ranks=5)
        {
            Basis="v4."+basis;
            Finish="v4."+finish;
            Related=Array.ConvertAll(related,name=>"v4."+name);
            Basics=[Basis,..Related,Finish];
            Keys=new string[ranks];
            Keys[0]=Basis;
            designs=new SpellV4Design[ranks];
        }

        /// <summary>天地行道共用首变、首阵、合参、合阵四层。仍由同一个装配入口计算成品身份。</summary>
        internal Line(string basis, string finish, string turn, L from, L to, B bond, int count, int wave,
            int delay, string[] related, string gather = A.GatherForce, int repeat = 1,
            int beat = 74, int spacing = 128, K trigger = K.Damage, int minimum = 0,
            R[] route = null, int returns = 0, SpellStage solo = null, SpellStage array = null) : this(basis,finish,related)
        {
            SpellStage Echo(int times, int contributors = 0) => new()
            {
                On = trigger, Spell = Finish, Delay = delay, Gather = contributors,
                Repeat = times, Interval = times > 1 ? 335 : 0
            };
            SpellSwarm Group(int n, bool final = false) => new()
            {
                From = from, To = to, Bond = bond, Beat = beat, Window = (n - 1) * beat,
                Extent = n < 5 ? 7 : 12, Wave = Math.Min(wave,n), Spacing = spacing, Shift = n < 5 ? 345 : 610,
                Path = final && route != null ? route : [], Returns = final ? returns : 0,
                Distribute = bond != B.Converge
            };
            Bind([
                new([turn]),
                new([],Group(Math.Min(4,count/2))),
                new([gather],stages:[solo ?? Echo(1)]),
                new([gather],Group(count,true),[array ?? Echo(repeat,minimum)])
            ],[]);
        }

        /// <summary>零号是原术。练习谱同样按成品身份去重。</summary>
        internal SpellV4Design[] Variations { get; private set; }=[];
        internal string[] VariationKeys { get; private set; }=[];

        /// <summary>登记一次即成谱。初授、进阶、旁支、演武和传人沿用相同的身份。</summary>
        internal void Bind(Verse[] stages, Branch[] branches, Verse[] practice=null)
        {
            if(stages.Length+1!=Keys.Length || designs[1]!=null)
                throw new ArgumentException("本卷进阶段数不符或重复登记 "+Basis);
            for(int i=1;i<Keys.Length;i++)
            {
                designs[i]=stages[i-1].Bind(Basis);
                Keys[i]=designs[i].Identity();
            }
            foreach(var branch in branches)
            {
                if(branch.Level<0||branch.Level>=Keys.Length||Array.IndexOf(Basics,branch.Draft.Basis)<0)
                    throw new ArgumentException("旁支根法或修为不在本卷 "+branch.Draft.Basis);
                Branches.Add(branch);
            }
            if(practice==null)return;
            Variations=Array.ConvertAll(practice,verse=>verse.Bind(Basis));
            VariationKeys=Array.ConvertAll(Variations,v=>v.Identity());
        }

        /// <summary>按此人的所学决定下一个缺口。合参前要先学会后招。</summary>
        internal int Next(HashSet<string> known, int level)
        {
            if (!known.Contains(Basis)) return 0;
            for (int i = 1; i <= level && i < Keys.Length; i++)
            {
                if (known.Contains(Keys[i])) continue;
                if (designs[i].Stages is { } stages)
                    foreach (var stage in stages)
                        if (!known.Contains(stage.Spell))
                        {
                            int index = Array.IndexOf(Basics, stage.Spell);
                            if (index < 0) throw new InvalidOperationException("后招不在本卷");
                            return index - Basics.Length;
                        }
                return i;
            }
            return int.MinValue;
        }

        /// <summary>由正式创法编译，原术没有额外的世界成品。跨世界不保留登记结果。</summary>
        internal string Teach(ActorExtend actor, int rank)
        {
            string key = rank < 0 ? Basics[Basics.Length + rank] : Keys[rank];
            if (rank <= 0) return LearnedSpellV4Abilities.TryLearn(actor, key) ? key : null;
            return Pass(actor, designs[rank], key);
        }
    }

    /// <summary>按需登记。只有学成才留下成品，失败仅回收自己新建的定义。</summary>
    internal static string Pass(ActorExtend actor, SpellV4Design design, string key)
    {
        var spell = SpellV4Creations.Find(key) ?? SpellV4Creations.TryCompile(design.CopyForEdit());
        if (spell == null || spell.Id != key || !SpellV4Creations.TryRegister(spell, out bool added)) return null;
        if (LearnedSpellV4Abilities.TryLearn(actor, key)) return key;
        if (added) SpellV4Creations.Discard(default, key, true);
        return null;
    }

    /// <summary>各道按节拍、阵形、飞行联系和后招条件分别登记。原术只有一个来源。</summary>
    internal static readonly Dictionary<string, Line> All = new(StringComparer.Ordinal)
    {
        [M.Metal] = new("spirit_blade","hanging_blade",A.FlankFlight,L.Wings,L.Dome,B.Converge,16,4,115,
            ["metal_needles","orbit_plate","copper_hook","armor_fade","gold_mail","draw_metal","split_mail","mend_armor","returning_disc","iron_hammer","cross_blades","heavy_nail"],A.Growth,2,beat:55, spacing:96, route:[R.Flank,R.Dive], solo:Wound("hanging_blade",115)),
        [M.Wood] = new("thorn_pod","bramble_grove","arc",L.Spiral,L.Arc,B.Enclose,7,2,90,
            ["thorn_pierce","bough_cage","spring_heal","wind_step","guide_branch","wood_pass","transplant","leaf_cover","sprout_pulse","ripen_berries","vine_tether","nourish_dew","bark_shelter"],beat:108, spacing:177, trigger:K.StatusApplied),
        [M.Water] = new("tide_arrow","well_prison",A.DiveFlight,L.Funnel,L.Dome,B.Train,10,2,180,
            ["wave_stride","water_veil","channel_ripple","douse_mist","divert","veil_mist","water_orb","healing_rain","cleanse_miasma","undertow","stamina_spring"],A.Growth,beat:82, spacing:145, route:[R.Native,R.Dive], solo:Landing("well_prison",180)),
        [M.Fire] = new("fireball","fire_pillar",A.OrbitRelease,L.Wings,L.Ring,B.Converge,9,3,40,
            ["fire_serpent","fire_curtain","wind_step","ember_trail","fire_pass","heart_fire","kindle_spark","dry_shore","thaw_aid","flame_breath","flame_ring"],A.GatherForce,3,beat:66, spacing:172, solo:Wound("fire_pillar",40)),
        [M.Earth] = new("peak_seal","mud_pool","sky_fall",L.Ranks,L.Dome,B.Converge,5,1,155,
            ["earth_spike","stone_wall","stone_hop","wind_step","sinkhole","earth_pass","move_rock","restore_land","smother_tile","stone_skin","plane_slope","rolling_stone"],A.DeepGatherForce,beat:149, spacing:214),
        [M.Lightning] = new("thunder_writ","lightning_lane",A.OrbitRelease,L.Halo,L.Funnel,B.Train,9,3,70,
            ["thunder_palm","lightning","thunder_cloud","wind_step","lightning_link","storm_pass","thunder_finger","fulgur_net","thunder_might","bent_volt","thunder_stomp","spark_mine"],A.Growth,2,beat:51, spacing:87),
        [M.Wind] = new("unseen_wind","sky_spiral",A.FlankFlight,L.Arc,L.Spiral,B.Wheel,8,2,50,
            ["wind_cut","wind_step","wind_curtain","tailwind","ride_gale","wind_eye","downdraft","updraft","wind_spiral","wind_retreat","feather_brake"],A.Growth,beat:78, spacing:149, returns:1, solo:Landing("sky_spiral",50)),
        [M.Ice] = new("ice_lance","frost_bank",A.OrbitRelease,L.Ranks,L.Wings,B.Independent,8,4,125,
            ["ice_lock","frost_soil","ice_screen","shatter_frost","ice_cell","cold_mirror","frost_footing","frost_fan","hail_fall","blizzard_vortex"],A.GatherForce,2,beat:94, spacing:202, route:[R.Dive]),
        [M.Poison] = new("venom_moth","miasma_nest","low_arc",L.Wings,L.Spiral,B.Enclose,7,2,260,
            ["venom_dart","venom_mist","armor_fade","poison_pool","leach","venom_brew","caustic","fume_pod","venom_pouch"],A.Growth,beat:126, spacing:204, trigger:K.StatusApplied),
        [M.Yin] = new("moon_eclipse","black_tide",A.DeepOrbitRelease,L.Ring,L.Halo,B.Wheel,6,2,140,
            ["moon_crescent","veil_self","shadow_siphon","side_shade_step","grave_wind","soul_snare","ground_shade","shadow_pounce","spirit_erode","snuff_gleam"],beat:112, spacing:167, trigger:K.StatusApplied),
        [M.Yang] = new("sun_crow","day_break",A.DiveFlight,L.Dome,L.Halo,B.Converge,6,3,80,
            ["sunbeam","reveal_gleam","uncurse_touch","dawn_line","solar_flare","exorcise","purify","cleanse_poison","clear_corruption","spirit_guard","return_mirror"],A.DeepGatherForce,beat:105, spacing:192, minimum:2),
        [M.Space] = new("fold_space","sky_fence",A.FlankFlight,L.Ranks,L.Funnel,B.Enclose,6,2,175,
            ["void_step","rift","ally_portal","black_hole","fetch","exchange"],A.Growth,beat:92, spacing:178, route:[R.Flank,R.Native], solo:Landing("sky_fence",175), array:Landing("sky_fence",155)),
        [M.Time] = new("turn_sand","yesterday",A.OrbitRelease,L.Halo,L.Ring,B.Train,8,1,280,
            ["tailwind","afterimage","time_stop","borrow_hour"],A.Growth,beat:119, spacing:215, trigger:K.StatusApplied),
        [M.Chaos] = new("return_origin","hungry_void",A.DeepOrbitRelease,L.Spiral,L.Funnel,B.Converge,9,3,80,
            ["spirit_erode","break_screen","fivefold_ray","chaos_ring","dissolve","meld","sever","chaos_splinters","inward_crystal","fray_ward"],beat:84, spacing:127, minimum:2),
        ["sword"] = new("flying_blade","sword_tomb",
            ["river_edge","whet_edge","chase_sword","sword_vow","cross_blades","spirit_blade",
             "hanging_blade","back_blade","grapple_step","jian_qi","sword_guard","sword_prison",
             "sword_draw","sword_ride","sunder_heart"]),
        ["sabre"] = new("ebb_cut","part_sea",
            ["draw_cut","break_ranks","full_moon","metal_sweep","ember_sickle","wing_sweep",
             "wind_cut","split_mail","sabre_might","no_retreat","sever_stream","sheath_guard"]),
        ["body"] = new("ridge_fist","giant_stride",
            ["gold_bones","ground_palm","iron_shoulder","rock_palm","flame_elbow","stone_skin",
             "thunder_stomp","gust_palm","stone_lift","body_guard","mountain_frame","earth_step",
             "reverse_elbow"]),
        ["mind"] = new("thought_pin","open_eyes",
            ["thread_pull","clear_mind","soul_bell","sense","fetch","soul_snare",
             "spirit_erode","reveal_gleam","watch_sense","hands_free","sense_duel","inner_wall"]),
        ["mirage"] = new("butterfly_dream","mirror_lake",
            ["false_body","lost_path","fog_steps","veil_self","smoke_pearl","bewilder",
             "side_shade_step","afterimage","mute_world","snow_blind","shadow_cross","five_haze"]),
        ["mandate"] = new("royal_writ","land_seal",
            ["drum_order","citadel","border_flag","stone_wall","spirit_screen","message",
             "dawn_chime","thunder_might","oath_guard","ordered_ranks","conscript","return_flag"]),
        ["astral"] = new("star_hook","meteor_shower",
            ["north_star","fire_star","orbit_well","star_drop","moon_crescent","sunbeam",
             "sand_meteor","hail_fall","starlight","pale_orbit","shooting_star","sidereal"]),
        ["crimson"] = new("blood_river","lotus_host",
            ["blood_arrow","blood_edge","blood_vest","blood_escape","draw_blood","kindle_blood"]),
        ["spectre"] = new("shade_arrow","nether_gate",
            ["call_echo","soul_claw","soul_rope","soul_lamp","borrow_soul","hungry_host"]),
        ["ossuary"] = new("bone_lance","grave_fog",
            ["grave_hand","bone_vest","corpse_order","stitch_dead","corpse_burst","raise_dead"]),
        ["hostility"] = new("war_edge","seven_cuts",
            ["war_roar","war_mail","gather_malice","war_charge","forge_edge","asura"]),
        ["maw"] = new("eat_spell","abyss_mouth",
            ["siphon","swallow_star","refine_meal","eat_flame","eat_relic","eat_hill"]),
        ["tempter"] = new("demon_song","false_heaven",
            ["bewitch","demon_shadow","move_thought","heart_lure","demon_seed","possess_form"]),
        ["weal"] = new("ill_seal","call_calamity",
            ["read_weal","take_luck","pledge_luck","carry_doom","pass_doom","reverse_lot"]),
        ["brood"] = new("gu_flight","gu_cloud",
            ["spirit_gu","charm_gu","life_gu","gu_vest","feed_gu","hive_call"])
    };

    /// <summary>通用身法和旁门的交接点。学过前后两术才能取到这段线索。</summary>
    internal static readonly Dictionary<string, SpellV4Design> Links = new(StringComparer.Ordinal)
    {
        ["wood_escape"] = Join("wind_step", SpellEventKind.Arrived, "bramble_grove"),
        ["fire_escape"] = Join("wind_step", SpellEventKind.Travelled, "ember_trail", 2),
        ["earth_escape"] = Join("wind_step", SpellEventKind.Arrived, "mud_pool"),
        ["thunder_escape"] = Join("wind_step", SpellEventKind.Travelled, "lightning_lane", 2),
        ["ice_mirror"] = Join("ice_screen", SpellEventKind.Intercepted, "frost_bank"),
        ["fast_hour"] = Join("turn_sand", SpellEventKind.Damage, "tailwind"),
        ["river_lotus"] = Join("blood_river", SpellEventKind.Damage, "lotus_host"),
        ["draw_poison"] = Join("venom_dart", SpellEventKind.StatusApplied, "miasma_nest"),

        ["blade_chorus"]=Combine("plucked_string","flying_blade",K.Pulse,StageUse.Beat,[A.Bide],3,2),
        ["blood_temper"]=Combine("flying_blade","draw_blood",K.Damage,terms:[SpellProjectileOptions.Pierce,A.OrbitRelease]),
        ["echo_song"]=Combine("plucked_string","call_echo",K.Pulse,StageUse.Beat,[A.Returning],2),
        ["running_script"]=Combine("finish_word","draw_paper",K.Repaired),
        ["living_ink"]=Combine("brush_tiger","twin_gaze",K.Released),
        ["bitter_dose"]=Combine("herbal_fog","venom_dart",K.Actor),
        ["walking_post"]=Combine("death_array","order_doll",K.Released),
        ["bolt_forging"]=Combine("thunder_writ","drive_relic",K.Damage),
        ["grave_bloom"]=Combine("sow_lot","raise_dead",K.Grown),
        ["drunken_bronze"]=Combine("drunk_step","gold_bones",K.Arrived),
        ["oracle_stones"]=Combine("play_stone","foresee",K.Released,terms:[A.Crossing]),
        ["aether_house"]=Combine("death_array","mana_bullet",K.Pulse,StageUse.Post,[A.Storage],3),
        ["vigor_blade"]=Combine("spark_punch","flying_blade",K.Damage,StageUse.Relay),
        ["spirit_body"]=Combine("ridge_fist","claw_gale",K.Damage,StageUse.Relay,[A.Manifest],2)
    };

    /// <summary>卷内只排两端和时机。阶段自身决定能否出力、能借什么、该由哪一门付款。</summary>
    private static SpellV4Design Combine(string main,string aid,K on,StageUse use=StageUse.Borrow,
        string[] terms=null,int count=1,int repeat=1)
    {
        if (terms!=null) Array.Sort(terms,StringComparer.Ordinal);
        return new SpellV4Design { Rules=3,Basis="v4."+main,Affixes=terms??[],
            Stages=[new SpellStage { Spell="v4."+aid,On=on,Use=use,Limit=count,
                Repeat=repeat,Interval=repeat>1?127:0 }] };
    }

    /// <summary>布痕只认已经走过的距离，反击只认真实拦截。</summary>
    private static SpellV4Design Join(string basis, SpellEventKind trigger, string next, int limit = 1) =>
        new() { Rules = 3, Basis = "v4." + basis, Stages = [new() { Spell = "v4." + next, On = trigger, Limit = limit }] };

    /// <summary>只记完整配方的稳定身份。即使由普通创法碰巧悟得同样的法，也沿用题名。</summary>
    private static readonly Dictionary<string, (string Title, int Level)> lessons = IndexLessons();
    /// <summary>合参的身份只随固定卷册构造一次。领悟时不重新序列化草稿。</summary>
    private static readonly Dictionary<string, SpellV4Design> joins = IndexJoins();

    /// <summary>按成品身份索引自带的双术组合。</summary>
    private static Dictionary<string, SpellV4Design> IndexJoins()
    {
        var result = new Dictionary<string, SpellV4Design>(StringComparer.Ordinal);
        foreach (var design in Links.Values) result.Add(design.Identity(), design);
        return result;
    }

    /// <summary>原术、各境进阶与旁支共用同一份登记。共用的原术只有一个身份。</summary>
    private static Dictionary<string, (string Title, int Level)> IndexLessons()
    {
        var result = new Dictionary<string, (string Title, int Level)>(StringComparer.Ordinal);
        AddVolumes(All);
        ArrangeBooks();
        Repertoire();
        foreach (var pair in All)
        {
            var steps = pair.Value.Keys;
            if(steps[steps.Length-1]==null)throw new InvalidOperationException("未编入进阶的道统 "+pair.Key);
            for (int i=0;i<pair.Value.Variations.Length;i++)
            {
                var id = pair.Value.Variations[i].Identity();
                if (Array.IndexOf(steps,id)<0) result.Add(id, ("Cultiway.Heaven."+pair.Key+".variant"+i, 2));
            }
            foreach (string key in pair.Value.Basics) if (!result.ContainsKey(key)) result.Add(key, (null, 0));
            foreach (var branch in pair.Value.Branches)
            {
                result.Add(branch.Key, (branch.Title, branch.Level));
                RememberFigure(branch.Key, branch.Draft);
            }
            for (int rank = 1; rank < steps.Length; rank++)
            {
                result.Add(steps[rank], ("Cultiway.Heaven." + pair.Key + (rank == steps.Length - 1 ? "" : "." + rank), rank));
                RememberFigure(steps[rank], pair.Value.DesignAt(rank));
            }
        }
        foreach (var pair in Links)
            result.Add(pair.Value.Identity(), ("Cultiway.Heaven." + pair.Key,
                Array.IndexOf(pair.Value.Affixes,A.Manifest)>=0 ? 4 : 1));
        return result;
    }

    /// <summary>同源的其他词条仍由创法命名。</summary>
    internal static string Title(string key) => lessons.TryGetValue(key, out var lesson) ? lesson.Title : null;

    /// <summary>已经学过的本境卷内招式，可以和普通基础术一起参与仙修选招。未到境界仍走通常战术判断。</summary>
    internal static bool InReach(string key, ActorExtend caster) =>
        lessons.TryGetValue(key, out var lesson) && Level(caster, ArtRoot.For(SpellV4Catalog.RecipeFor(key))) >= lesson.Level;

    /// <summary>大型模型的附加结构也占环位。旧术和未知变体保留原本的估价。</summary>
    internal static int Rings(string key,int cost) => lessons.TryGetValue(key,out var lesson) &&
        lesson.Level>0 && Scholarly(SpellV4Catalog.RecipeFor(key))
        ? Math.Max(cost,Cultisyses.GetMaxSpellRing(lesson.Level)) : cost;

    /// <summary>卷中定了境界的成品还须符合本人的准备层次。其他改作仍按实际环级。</summary>
    internal static bool Admitted(string key,int level) => !lessons.TryGetValue(key,out var lesson) || level>=lesson.Level;

    /// <summary>通用仙术每一类先抽一门，避免术目较多的一类挤掉其余门类。</summary>
    internal static readonly string[][] Common =
    [
        ["spirit_intake","breath","mana_dew"],
        ["spirit_blade","spirit_pearl","water_orb"],
        ["spirit_guard","spirit_screen","gold_mail","return_mirror"],
        ["wind_step","ride_gale","feather_brake","void_step"],
        ["veil_self","reveal_gleam","sense"],
        ["fetch","draw_metal","move_rock","transplant"],
        ["sky_fence","ice_lock","thunder_writ","bough_cage"],
        ["cleanse_miasma","sever","uncurse_touch","cleanse_poison","unseal_voice"],
        ["spring_heal","first_aid","revive_ally","healing_rain","stamina_spring"],
        ["restore_land","kindle_spark","douse_mist","sprout_pulse","wash_circle","mend_timber"],
        ["message","sense"],
        ["heart_fire","venom_brew","blood_oath"]
    ];

}
