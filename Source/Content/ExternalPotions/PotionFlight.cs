using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Const;
using Cultiway.Content.Patch;

namespace Cultiway.Content.ExternalPotions;

/// <summary>借用现有飞行移动。魔药人物没有修仙组件，单独记录起飞点并在行程结束时降落。</summary>
internal static class PotionFlight
{
    /// <summary>只在主线程记录本次飞行，换世界时清空。</summary>
    private static readonly Dictionary<long, WorldTile> origins = new();
    /// <summary>检查结束后再移除已降落的人物。</summary>
    private static readonly List<long> finished = new();

    /// <summary>不要求修仙境界、武器或飞行法器。</summary>
    internal static bool Eligible(Actor actor) => GeneralSettings.EnableSkillSystems &&
        PotionWorld.Get(actor)?.CanFly == true && !actor.asset.is_boat;

    /// <summary>同岛沿用原有规则，跨岛只允许飞往可以降落的地块。</summary>
    internal static bool CanReach(Actor actor, WorldTile goal) => actor.current_tile.isSameIsland(goal) ||
        Eligible(actor) && CanLand(actor, goal);

    /// <summary>水生物回落到水中，其他单位不能把海面当作终点。</summary>
    internal static bool CanLand(Actor actor, WorldTile tile) =>
        actor.isWaterCreature() && !actor.asset.force_land_creature
            ? tile?.Type?.liquid == true && !tile.Type.lava && !tile.Type.damage_units
            : PotionSearch.Safe(tile);

    /// <summary>空中改道时保留原来的安全起点。</summary>
    internal static void TakeOff(Actor actor)
    {
        if (!origins.ContainsKey(actor.id) || CanLand(actor, actor.current_tile))
            origins[actor.id] = actor.current_tile;
    }

    /// <summary>行程和附身都已结束时交还原生飞行状态，不清除击退速度。</summary>
    internal static void Update()
    {
        if (origins.Count == 0) return;
        finished.Clear();
        foreach (var pair in origins)
        {
            var actor = World.world.units.get(pair.Key);
            if (actor?.data != null && actor.isAlive() && actor.data.hasFlag(ContentActorDataKeys.IsFlying_flag))
            {
                bool manual = actor.data.hasFlag(ContentActorDataKeys.ManualControlledFlight_flag);
                if (Eligible(actor))
                {
                    if (manual && ControllableUnit.isControllingUnit(actor)) continue;
                    if (!manual && (actor.is_moving || actor.isFollowingLocalPath())) continue;
                    // 追踪在海面中断时先返回起点，避免悬停或落水。
                    if (!CanLand(actor, actor.current_tile) && CanLand(actor, pair.Value) &&
                        !ControllableUnit.isControllingUnit(actor) && PotionWorld.Present(actor) &&
                        !actor.is_ai_frozen && !actor.under_forces && !actor.has_attack_target)
                    {
                        actor.data.removeFlag(ContentActorDataKeys.ManualControlledFlight_flag);
                        actor.moveTo(pair.Value);
                        continue;
                    }
                }
                actor.data.removeFlag(ContentActorDataKeys.ManualControlledFlight_flag);
                PatchAboutFly.StopCultiwayFlight(actor, false);
            }
            finished.Add(pair.Key);
        }
        foreach (long id in finished) origins.Remove(id);
    }

    /// <summary>不跨存档保留地块引用。</summary>
    internal static void Clear()
    {
        origins.Clear();
        finished.Clear();
    }
}
