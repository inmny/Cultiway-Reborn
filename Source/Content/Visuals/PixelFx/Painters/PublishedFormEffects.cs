namespace PixelFx.Cultiway;

public sealed partial class OfficialEffects
{
    /// <summary>已经发布的形体编号及用于实际施放的画法。常驻身体与器物另行绘制。</summary>
    private static Shape? PublishedShape(string form) => form switch
    {
        "chaos_orb_impact" or "earth_burst" or "earth_wall_strata_rubble" or "entropy_burst" or
        "falling_rock" or "falling_rock_0" or "falling_rock_1" or "falling_rock_2" or
        "falling_rock_impact" or "falling_timber_impact" or "ice_burst" or "ice_shard" or
        "ice_shared_shard" or "icefall" or "icefall_impact" or "icefall_rain" or
        "rock_projectile" or "rock_shared_shard" or "shell_black" or "stone_cone" => Shape.Shard,
        "baleful_wind_shear" or "entropy_wedge" or "fire_blade" or "fire_blade_bright" or
        "fire_blade_fork" or "fire_blade_hook" or "sword_qi" or "sword_qi_1" or
        "water_blade" or "water_blade_1" or "water_blade_2" or "water_blade_3" or
        "wind_blade" or "wind_blade_1" or "yin_blade" or "yin_blade_0" => Shape.Blade,
        "fire_shared_sword" or "flying_sword" or "flying_sword_1" or "gold_shared_sword" or
        "ice_shared_sword" or "iron_short_sword" or "stone_short_sword" or "sword" or
        "sword_curtain" or "sword_grave_left" or "sword_grave_right" or "sword_grave_spine" => Shape.Sword,
        "hand" or "limb" or "spirit_arm" => Shape.Palm,
        "fire_burst" or "fireball" or "fireball_1" or "fireball_10" or
        "fireball_11" or "fireball_12" or "fireball_13" or "fireball_14" or
        "fireball_15" or "fireball_16" or "fireball_17" or "fireball_2" or
        "fireball_3" or "fireball_4" or "fireball_5" or "fireball_6" or
        "fireball_7" or "fireball_8" or "fireball_9" or "flame_meteor" or
        "flame_meteor_0" or "flame_meteor_impact" or "flame_meteor_impact_motion" or "fox_breath" or
        "solar_scale_release" => Shape.Flame,
        "poison_mist" or "wind_vortex_dust" => Shape.Vapor,
        "pressure_wave" or "purification_surge" or "purification_wave" or "sky_furnace_stream" or "tidal_wave" or
        "tidal_wave_0" or "water_curtain" or "water_flow" or "water_wave" or
        "water_whale_spill" => Shape.Wave,
        "bowing_mountain_slab" or "earth_wall" or "earth_wall_strata" or "earth_wall_strata_motion" or
        "fire_wall" or "ice_wall" or "ice_wall_clear" or "terrain_raised_slab" or
        "wind_wall" or "wood_wall" => Shape.Wall,
        "entropy_guard" or "flame_aegis" or "flame_aegis_1" or "ice_shell" or
        "lightning_aegis" or "lightning_aegis_1" or "shield" or "solar_aegis" or
        "spirit_aegis" or "wind_aegis" or "wind_aegis_1" => Shape.Shield,
        "branch" or "creeping_vine" or "creeping_vine_0" or "falling_timber" or
        "falling_timber_0" or "falling_timber_1" or "five_phase_roots" or "hanging_grip" or
        "hanging_lateral_root" or "hanging_root" or "hanging_tree" or "life_wood_graft" or
        "root_network" or "spirit_vine" or "utility_young_growth" or "wood_burst" => Shape.Growth,
        "lightning_burst" or "lightning_charge" or "lightning_contact" or "lightning_spear" or
        "lightning_strike" or "lightning_strike_0" or "lightning_strike_1" or "lightning_strike_10" or
        "lightning_strike_2" or "lightning_strike_3" or "lightning_strike_4" or "lightning_strike_5" or
        "lightning_strike_6" or "lightning_strike_7" or "lightning_strike_8" or "lightning_strike_9" or
        "lightning_strike_focused" or "lightning_strike_impact" or "thunder_channel" or "thunder_eruption" or
        "thunder_impact_bed" or "thunder_orb_impact" or "thunder_strata" => Shape.Lightning,
        "baleful_wind_mark" or "battle_knot" or "guard_seal" or "polarity_packet" or
        "polarity_receiver" or "polarity_seal" or "polarity_sender" or "signal_sight_tablet" or
        "soul_pact_seal" or "talisman_contact_seal" or "time_fold_imprint" or "time_weathering_stamp" => Shape.Seal,
        "entropy_field" or "five_phase_mantle" or "formation_area_sphere" or "poison_pit" or
        "poison_pool" or "rejuvenation_ground" or "world_domain" or "yao_tribulation_ground" or
        "yin_field" or "yin_field_basin" => Shape.Field,
        "water_whale" => Shape.Whale,
        "spirit_colossus" or "thunder_colossus" => Shape.Colossus,
        "chaos_orb" or "chaos_orb_0" or "five_phase_kiln" or "five_phase_press" or
        "material_handoff" or "ritual_vessel" or "sky_furnace" or "spirit_bolt" or
        "spirit_bolt_0" or "thunder_orb" or "thunder_orb_1" or "thunder_orb_2" or
        "thunder_orb_3" or "water_orb" or "water_orb_1" or "water_orb_2" or
        "water_orb_3" or "water_orb_4" or "wind_bullet" or "wind_bullet_1" or
        "wind_vortex" or "wind_vortex_lean" or "wind_vortex_open" or "wind_vortex_sweep" or
        "yang_bolt" or "yang_bolt_0" or "yin_bolt" or "yin_bolt_0" or
        "yin_transfer_wrap" => Shape.Orbit,
        "rift_burst" or "rift_opening" or "ritual_mirror" or "space_fold_gate" or "spirit_host_gate" or "truth_mirror" => Shape.Portal,
        "haste_vanes" or "talisman_folded_leaf" or "utility_ripe_grain" => Shape.Leaf,
        "frost_flower" or "healing_seed" or "life_tissue_join" or "rejuvenation_bloom" => Shape.Bloom,
        "baleful_wind_column" or "energy_ray" or "golden_needle" or "ice_lance" or
        "poison_needle" or "poison_needle_0" or "solar_ray" or "solar_ray_luminous" or
        "spear" or "spirit_ray" or "spirit_ray_luminous" or "water_arrow" or
        "water_arrow_1" or "water_arrow_2" or "water_arrow_3" or "wood_spear" or
        "wood_spear_1" or "yin_transfer_flow" => Shape.Beam,
        "earth_ridge" or "earth_ridge_0" or "earth_spikes" or "earth_spikes_0" or
        "earth_spikes_1" or "earth_spikes_2" or "earth_spikes_3" or "folding_ground_slab" or
        "fracture_slab" or "terrain_lowered_steps" => Shape.Crack,
        "utility_rain_condensate" => Shape.Spark,
        _ => null
    };
}
