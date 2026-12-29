using Cultiway.Abstract;
using Cultiway.Content.Extensions;
using strings;

namespace Cultiway.Content;

public partial class Actors
{
    /// <summary>无名游魂、战魂与诱影只持有短命载体的身份。</summary>
    [CloneSource("$basic_unit$")] public static ActorAsset Wanderer { get; private set; }
    [CloneSource("$basic_unit$")] public static ActorAsset Vanguard { get; private set; }
    [CloneSource("$basic_unit$")] public static ActorAsset Double { get; private set; }

    /// <summary>临时载体不产生可领取的遗身。</summary>
    internal static readonly System.Collections.Generic.HashSet<ActorAsset> Carriers = new();

    /// <summary>短命的衔实蜉蝣。行走使用原版路径，去向由所在地点的送种任务决定。</summary>
    [CloneSource("$basic_unit$")]
    public static ActorAsset SeedFly { get; private set; }

    /// <summary>不入居民册，无自动繁殖、战利品与索敌行为。</summary>
    private static void SetupCarrier()
    {
        Configure(SeedFly, "seedfly");
        Configure(Wanderer, "wanderer");
        Configure(Vanguard, "vanguard");
        Configure(Double, "double");
    }

    /// <summary>只允许场地派出和回收，不能承继死者的身份。</summary>
    private static void Configure(ActorAsset a, string folder)
    {
        Carriers.Add(a);
        a.SetAnimWalk("walk_0", "walk_1", "walk_2", "walk_3").SetAnimWalkSpeed(9f)
            .SetAnimSwimRaw("walk_0,walk_1,walk_2,walk_3").SetAnimIdleRaw("walk_0,walk_1,walk_2,walk_3");
        a.texture_asset = new ActorTextureSubAsset($"actors/{folder}/", false)
            { texture_path_main = $"actors/{folder}", texture_heads = string.Empty };
        a.name_locale = a.id;
        a.icon = "iconButterfly";
        a.kingdom_id_wild = SK.nature;
        a.special = a.unit_other = a.can_flip = a.can_be_inspected = true;
        a.count_as_unit = a.has_ai_system = a.split_ai_update = a.source_meat = false;
        a.skip_fight_logic = a.disable_jump_animation = true;
        a.can_be_killed_by_life_eraser = a.can_be_killed_by_stuff = a.can_be_hurt_by_powers = true;
        a.allow_possession = a.show_task_icon = false;
        a.base_stats[S.speed] = 13f;
        a.base_stats[S.health] = 9f;
    }
}
