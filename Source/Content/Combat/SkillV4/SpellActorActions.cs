using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals.ActorActions;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>招式按实际用途选择起手。词条和派生配方继承基础动作。</summary>
internal static class SpellActorActions
{
    /// <summary>有中空区域的地面形体用有效刃带对准目标，近于最小半径时交给其他招式。</summary>
    internal static bool AimAtFoot(SpellRecipe recipe, UnityEngine.Vector2 source, float capacity, ref UnityEngine.Vector3 point)
    {
        if (recipe.SelfTarget || recipe.Shape.ContactOffset(recipe.Size) == 0f) return true;
        var size = UnityEngine.Vector3.Scale(recipe.Size, SpellScale.Plan(recipe, capacity).Body);
        float offset = recipe.Shape.ContactOffset(size);
        var delta = (UnityEngine.Vector2)point - source;
        if (delta.magnitude <= offset) return false;
        point -= (UnityEngine.Vector3)(delta.normalized * offset);
        return true;
    }

    /// <summary>近招沿正前方真正能够首触的距离。点选距离还可以包含拐弯后的路程。</summary>
    internal static (float Min, float Max) StraightReach(SpellRecipe recipe, float capacity = 1f)
    {
        if (recipe.Shape is IStrikeReach strike)
        {
            var band = strike.StraightReach(UnityEngine.Vector3.Scale(recipe.Size, SpellScale.Plan(recipe, capacity).Body));
            return (band.Min, recipe.SelfTarget ? band.Max : UnityEngine.Mathf.Min(recipe.Range, band.Max));
        }
        return (0f, recipe.Range);
    }

    /// <summary>按原式的身体动作、距离、出手与实伤规则认定贴身攻击。</summary>
    internal static bool IsDirectStrike(SpellRecipe recipe)
    {
        if (recipe.SelfTarget || recipe.Range is <= 0f or > 3.5f || recipe.HasEffectPayment ||
            recipe.Shape is not (IWorldSpellBody or IWorldSpellLaunch) || recipe.Shape is ISpellTravel ||
            recipe.ActorAction is not (ActorActionId.Thrust or ActorActionId.Slash or ActorActionId.PalmPush or
                ActorActionId.FoldedElbow or ActorActionId.Unarmed or ActorActionId.Heavy)) return false;
        foreach (var rule in recipe.Effects)
            if (rule.ConfirmsDirectHit && rule.Repeat == SpellRepeat.OncePerTarget) return true;
        return false;
    }

    /// <summary>登记缺省动作，允许有特殊画面的配方明确指定自己的动作。</summary>
    internal static ActorActionId Resolve(string id, SpellRecipe recipe) => recipe.ActorAction ?? (id switch
    {
        "v4.wind_step" or "v4.wind_retreat" or "v4.void_step" or "v4.grapple_step" or
            "v4.side_shade_step" or "v4.wave_stride" or "v4.sea_skim" or "v4.brush_step" => ActorActionId.Dash,
        "v4.fish_leap" or "v4.stone_hop" or "v4.shadow_pounce" or "v4.updraft" => ActorActionId.Leap,
        "v4.snowball" or "v4.lob_stone" or "v4.returning_disc" or "v4.ember_star" or "v4.smoke_pearl" or
            "v4.bouncing_seed" or "v4.rolling_stone" or "v4.hopping_coal" => ActorActionId.Throw,
        "v4.sky_spear" or "v4.thorn_pierce" or "v4.ice_lance" or "v4.frost_awl" or
            "v4.copper_rivet" or "v4.copper_hook" => ActorActionId.Thrust,
        "v4.back_blade" or "v4.cross_blades" or "v4.ember_sickle" or "v4.metal_sweep" or
            "v4.shadow_shears" or "v4.wing_sweep" or "v4.wind_cut" or "v4.moon_crescent" => ActorActionId.Slash,
        "v4.iron_hammer" or "v4.ice_mallet" or "v4.thunder_stomp" or "v4.dropped_bell" or
            "v4.shatter_frost" or "v4.sand_meteor" or "v4.cross_fall" or "v4.star_drop" => ActorActionId.Heavy,
        "v4.gust_palm" or "v4.rock_palm" or "v4.thunder_palm" => ActorActionId.PalmPush,
        "v4.flame_elbow" => ActorActionId.FoldedElbow,
        "v4.swim_slap" or "v4.water_press" => ActorActionId.Unarmed,
        "v4.guide_branch" or "v4.vine_tether" or "v4.undertow" or "v4.shadow_siphon" or
            "v4.loose_bough" or "v4.downdraft" => ActorActionId.Pull,
        "v4.spirit_guard" or "v4.ice_screen" or "v4.bark_shelter" or "v4.clay_guard" or "v4.stone_wall" or
            "v4.return_mirror" or "v4.rebuff_tide" or "v4.bark_scale" or "v4.orbit_plate" or
            "v4.ice_lock" or "v4.stone_skin" or "v4.fold_sail" or "v4.veil_self" => ActorActionId.Ward,
        "v4.dawn_line" or "v4.sunbeam" or "v4.sweep_ray" or "v4.sear_thread" or "v4.dampen_ray" or
            "v4.flame_breath" or "v4.forked_flame" or "v4.lightning_link" or "v4.channel_ripple" => ActorActionId.Channel,
        "v4.spirit_summon" or "v4.ally_portal" or "v4.revive_ally" or "v4.black_hole" or
            "v4.time_stop" or "v4.healing_rain" or "v4.spring_ring" or "v4.spring_well" => ActorActionId.Summon,
        "v4.lateral_bolt" or "v4.venom_dart" or "v4.bent_volt" or "v4.ricochet_needle" or
            "v4.metal_needles" or "v4.homing_volley" or "v4.twin_leaf" or "v4.heavy_nail" => ActorActionId.Shoot,
        _ => ActorActionId.Cast
    });
}

/// <summary>有固定落点或中途转向的形体声明自身能直接够到的区间。</summary>
internal interface IStrikeReach
{
    /// <summary>从本人脚下量到第一段可接触的近端和远端。</summary>
    (float Min, float Max) StraightReach(UnityEngine.Vector3 size);
}
