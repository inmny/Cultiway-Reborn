using Cultiway.Content.Extensions;
using strings;

namespace Cultiway.Content;

public partial class Actors
{
    /// <summary>使用资源目录中的四帧马车动画，移动由城市商路调度。</summary>
    private void SetupWagon()
    {
        Wagon.SetAnimWalk("walk_0", "walk_1", "walk_2", "walk_3")
            .SetAnimWalkSpeed(5f)
            .SetAnimSwimRaw("swim_0,swim_1,swim_2,swim_3")
            .SetAnimSwimSpeed(5f)
            .SetAnimIdleRaw("walk_0");
        Wagon.animation_speed_based_on_walk_speed = false;
        Wagon.texture_asset = new ActorTextureSubAsset("actors/wagon/", false)
        {
            texture_path_main = "actors/wagon",
            texture_heads = string.Empty
        };
        Wagon.name_locale = "Cultiway.Wagons.Wagon";
        Wagon.icon = "iconBoat";
        Wagon.need_colored_sprite = true;
        Wagon.kingdom_id_wild = SK.nature;
        Wagon.special = true;
        Wagon.unit_other = true;
        Wagon.count_as_unit = false;
        Wagon.has_ai_system = false;
        Wagon.split_ai_update = false;
        Wagon.skip_fight_logic = true;
        Wagon.can_flip = true;
        Wagon.can_be_killed_by_life_eraser = true;
        Wagon.can_be_killed_by_stuff = true;
        Wagon.can_be_hurt_by_powers = true;
        Wagon.can_be_inspected = true;
        Wagon.disable_jump_animation = true;
        Wagon.ignore_tile_speed_multiplier = true;
        Wagon.show_task_icon = false;
        Wagon.base_stats[S.speed] = 30f;
        Wagon.base_stats[S.health] = 100f;
    }
}
