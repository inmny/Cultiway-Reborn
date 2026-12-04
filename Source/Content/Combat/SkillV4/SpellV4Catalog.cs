using System;
using System.Collections.Generic;
using System.IO;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.BasicSpells.EmberStar;
using Cultiway.Content.Combat.BasicSpells.Lightning;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;
using Cultiway.Core.Skills.Spells;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>登记四代形态和可配置的组合，同一配方走正常技能栏入口。</summary>
internal static class SpellV4Catalog
{
    /// <summary>组合配方与其基础术共享同一个法术族。</summary>
    private static readonly Dictionary<string, string> families = new(StringComparer.Ordinal);

    internal static string FamilyOf(string id) => families.TryGetValue(id, out string family) ? family : id;
    /// <summary>配方与技能栏资料分开保存，组合直接引用基础术的画法。</summary>
    private static readonly Dictionary<string, (BasicSpellDefinition Definition, SpellRecipe Recipe,
        Func<Actor, ActiveAbilityTarget, bool> ReplacementAim, Func<Actor, BaseSimObject, bool> ReplacementTarget)> bases =
        new(StringComparer.Ordinal);

    /// <summary>供学习资料登记和正式施放使用的完整配方。</summary>
    internal static IEnumerable<(BasicSpellDefinition Definition, SpellRecipe Recipe)> Recipes
    {
        get
        {
            foreach (var entry in bases.Values) yield return (entry.Definition, entry.Recipe);
        }
    }

    /// <summary>按已经记录在人物身上的稳定编号读取招式。</summary>
    internal static bool TryGet(string id, out BasicSpellDefinition definition)
    {
        bool found = bases.TryGetValue(id, out var entry);
        definition = entry.Definition;
        return found;
    }

    /// <summary>已学招式估算真实起手与路线时沿用正式配方。</summary>
    internal static SpellRecipe RecipeFor(string id) => bases.TryGetValue(id, out var entry) ? entry.Recipe : null;

    /// <summary>每条词条只负责自己的设置，效果也可由配置指定接到哪一种实际事件上。</summary>
    private static readonly IReadOnlyDictionary<string, SpellAffix> affixes = new Dictionary<string, SpellAffix>
    {
        ["source"] = new() { Origin = SpellOrigins.AtSource },
        ["shoulder"] = new() { Origin = SpellOrigins.AboveSource(.55f) },
        ["slot"] = new() { Origin = SpellOrigins.AtSlot },
        ["sky"] = new() { Origin = SpellOrigins.AboveSlot(5.5f) },
        ["source_sky"] = new() { Origin = SpellOrigins.AboveSource(5.5f) },
        ["row_three"] = new() { Layout = SpellLayout.Line, Count = 3, Spacing = 3.4f, Interval = .23f },
        ["row_three_close"] = new() { Layout = SpellLayout.Line, Count = 3, Spacing = 1.25f, Interval = .18f },
        ["column_three"] = new() { Layout = SpellLayout.Column, Count = 3, Spacing = 1.6f, Interval = .20f },
        ["ring_six"] = new() { Layout = SpellLayout.Ring, Count = 6, Spacing = 3.6f, Interval = .13f },
        ["fan_five"] = new() { Layout = SpellLayout.Fan, Count = 5, Spacing = 12f, Interval = 0f },
        ["three_beats"] = new() { Count = 3, Spacing = 0f, Interval = .30f },
        ["two_beats"] = new() { Count = 2, Spacing = 0f, Interval = .20f },
        ["two_waypoints"] = new() { Layout = SpellLayout.Column, Count = 2, Spacing = 1.45f, Interval = .85f },
        ["three_steps"] = new() { Count = 3, Spacing = 0f, Interval = .72f },
        ["three_waypoints"] = new() { Layout = SpellLayout.Column, Count = 3, Spacing = 1.075f, Interval = .86f },
        ["three_hops"] = new() { Count = 3, Spacing = 0f, Interval = .91f },
        ["straight"] = new() { Trajectory = SpellTrajectories.ToAim(.48f), Duration = .54f },
        ["straight_hold"] = new() { Trajectory = SpellTrajectories.ToAim(.48f) },
        ["quick_line"] = new() { Trajectory = SpellTrajectories.ToAim(.23f), Duration = .26f },
        ["level"] = new() { Trajectory = SpellTrajectories.LevelToAim(.48f), Duration = .54f },
        ["arc"] = new() { Trajectory = SpellTrajectories.ArcToAim(.54f, 2.6f), Duration = .60f },
        ["low_arc"] = new() { Trajectory = SpellTrajectories.ArcToAim(.39f, .80f), Duration = .42f },
        ["fall"] = new() { Trajectory = SpellTrajectories.ToAim(.72f), Duration = .78f },
        ["drift"] = new() { Trajectory = SpellTrajectories.Advance(1.35f) },
        ["still"] = new() { Trajectory = SpellTrajectories.Still },
        ["wide_ground"] = new() { SizeMultiplier = new Vector3(1.5f, 1.5f, 1f) },
        ["slender"] = new() { SizeMultiplier = Vector3.one * .76f },
        ["grand_view"] = new() { VisualMultiplier = 4f },
        ["slow_orbit"] = new()
        {
            Windup = OrbitPlateCast.ReleaseAt * OrbitPlateCast.GrandTempo,
            Duration = (OrbitPlateCast.CatchAt - OrbitPlateCast.ReleaseAt) * OrbitPlateCast.GrandTempo,
        },
        ["long_ray_turn"] = new() { Duration = SweepRayCast.GrandRecover - SweepRayCast.ReleaseAt },
    };

    /// <summary>只把已经拆出画法和效果的基础术放进四代目录。</summary>
    internal static void Register()
    {
        if (bases.Count != 0) return;
        AddPrepared(SpellV4Content.PlainFire, SpellV4Content.Fireball);
        AddPrepared(SpellV4Content.PlainWater, SpellV4Content.WaterVeil);
        RegisterMigrated();
        AddPrepared(SpellV4Content.PoisonFire, SpellV4Content.PoisonFireRecipe);
        AddPrepared(SpellV4Content.PoisonWater, SpellV4Content.PoisonWaterRecipe);
        families.Add(SpellV4Content.PoisonFire.Id, SpellV4Content.PlainFire.Id);
        families.Add(SpellV4Content.PoisonWater.Id, SpellV4Content.PlainWater.Id);
        AddBasis(SpellV4Content.PoisonPoolId, SpellV4Content.PlainPoison, SpellV4Content.PoisonPool, "Cultiway.SkillV4.PoisonPool");
        AddGround("lightning_lane", "LightningLane", "thunder", GroundAreaV4.LightningLane, 12f, 5.5f);
        AddGround("frost_bank", "FrostBank", "ice", GroundAreaV4.FrostBank, 9f, 3.1f);
        AddGround("spring_well", "SpringWell", "wood", GroundAreaV4.SpringWell, 10f, 3.1f);
        AddGround("spring_ring", "SpringRing", "wood", GroundAreaV4.SpringRing, 10f, 3.1f);
        AddGround("ember_trail", "EmberTrail", "fire", GroundAreaV4.EmberTrail, 6f, 1.25f);
        AddGround("mud_pool", "MudPool", "earth", GroundAreaV4.MudPool, 8f, 2.8f);
        AddPrepared(TimeStopV4.Definition, TimeStopV4.Recipe);
        AddPrepared(ReviveAllyV4.Definition, ReviveAllyV4.Recipe);
        AddPrepared(BlackHoleV4.Definition, BlackHoleV4.Recipe);
        AddBasis(ElementalStormsV4.FireDefinition, ElementalStormsV4.FireRecipe);
        AddBasis(ElementalStormsV4.IceDefinition, ElementalStormsV4.IceRecipe);
        AddBasis(ElementalStormsV4.ThunderDefinition, ElementalStormsV4.ThunderRecipe);
        AddPrepared(StoneAndCharmV4.StoneDefinition, StoneAndCharmV4.StoneRecipe);
        AddPrepared(StoneAndCharmV4.CharmDefinition, StoneAndCharmV4.CharmRecipe);
        AddPrepared(SummonAndPortalV4.SummonDefinition, SummonAndPortalV4.SummonRecipe);
        AddPrepared(SummonAndPortalV4.PortalDefinition, SummonAndPortalV4.PortalRecipe);
        AddPrepared(HomingVolleyV4.Definition, HomingVolleyV4.Recipe);

        string path = Path.Combine(ModClass.I.GetDeclaration().FolderPath, "Content", "SkillV4Combinations.json");
        if (!File.Exists(path)) return;
        var settings = new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error };
        settings.Converters.Add(new StringEnumConverter { AllowIntegerValues = false });
        Combination[] combinations;
        try
        {
            combinations = JsonConvert.DeserializeObject<Combination[]>(File.ReadAllText(path), settings);
        }
        catch (Exception error) when (error is IOException or JsonException)
        {
            UnityEngine.Debug.LogWarning($"Cultiway 读取四代词条组合失败：{error.Message}");
            return;
        }
        var definitions = new Dictionary<string, Combination>(StringComparer.Ordinal);
        foreach (Combination combination in combinations ?? Array.Empty<Combination>())
            if (!string.IsNullOrWhiteSpace(combination?.Id) && !bases.ContainsKey(combination.Id) &&
                !definitions.ContainsKey(combination.Id)) definitions.Add(combination.Id, combination);

        var compiling = new HashSet<string>(StringComparer.Ordinal);
        foreach (Combination combination in definitions.Values)
        {
            try
            {
                Resolve(combination.Id);
            }
            catch (ArgumentException error)
            {
                UnityEngine.Debug.LogWarning($"Cultiway 四代配方「{combination?.Id}」无效：{error.Message}");
            }
        }

        (BasicSpellDefinition Definition, SpellRecipe Recipe) Resolve(string id)
        {
            if (bases.TryGetValue(id ?? "", out var known)) return (known.Definition, known.Recipe);
            if (id == null || !definitions.TryGetValue(id, out Combination data))
                throw new ArgumentException($"未找到后招「{id}」");
            if (!compiling.Add(id)) throw new ArgumentException($"配方「{id}」的接续形成循环");
            try
            {
                var built = RegisterCombination(data, Resolve);
                bases.Add(id, (built.Definition, built.Recipe, null, null));
                families.Add(id, data.Base);
                return built;
            }
            finally
            {
                compiling.Remove(id);
            }
        }
    }

    private static void AddGround(string key, string name, string icon, SpellRecipe recipe, float cost, float radius)
    {
        string id = "v4." + key;
        AddBasis(id, SpellV4Content.Register(id, name, icon, recipe, cost, radius), recipe, "Cultiway.SkillV4." + name);
    }

    /// <summary>登记已经带有四代施放入口的基础术。</summary>
    private static void AddPrepared(BasicSpellDefinition definition, SpellRecipe recipe)
    {
        recipe.ActorAction = SpellActorActions.Resolve(definition.Id, recipe);
        bases.Add(definition.Id, (definition, recipe, null, null));
    }

    /// <summary>为一项新编写的基础术绑定默认的四代施放入口。</summary>
    private static void AddBasis(BasicSpellDefinition definition, SpellRecipe recipe) =>
        AddBasis(definition.Id, definition, recipe, definition.Label);

    /// <summary>为已经完成拆分的招式登记基础版本。</summary>
    private static void RegisterMigrated()
    {
        AddBasis("v4.earth_spike", EarthSpikeCast.Registration, EarthSpikeV4.Recipe, "Cultiway.SkillV4.EarthSpike");
        AddBasis("v4.falling_bough", FallingBoughCast.Registration, FallingBoughV4.Recipe, "Cultiway.SkillV4.FallingBough");
        AddBasis("v4.water_surge", WaterSurgeCast.Registration, WaterSurgeV4.Recipe, "Cultiway.SkillV4.WaterSurge");
        AddBasis("v4.hail_fall", HailFallCast.Registration, HailFallV4.Recipe, "Cultiway.SkillV4.HailFall");
        AddBasis("v4.spark_mine", SparkMineCast.Registration, SparkMineV4.Recipe, "Cultiway.SkillV4.SparkMine");
        AddBasis("v4.wind_prune", WindPruneCast.Registration, WindPruneV4.Recipe, "Cultiway.SkillV4.WindPrune");
        AddBasis("v4.douse_mist", DouseMistCast.Registration, DouseMistV4.Recipe, "Cultiway.SkillV4.DouseMist");
        AddBasis("v4.clean_earth", CleanEarthCast.Registration, TileWorkV4.CleanEarth, "Cultiway.SkillV4.CleanEarth");
        AddBasis("v4.smother_tile", SmotherTileCast.Registration, TileWorkV4.SmotherTile, "Cultiway.SkillV4.SmotherTile");
        AddBasis("v4.loam_press", LoamPressCast.Registration, TileWorkV4.LoamPress, "Cultiway.SkillV4.LoamPress");
        AddBasis("v4.leaf_cover", LeafCoverCast.Registration, TileWorkV4.LeafCover, "Cultiway.SkillV4.LeafCover");
        AddBasis("v4.clear_corruption", ClearCorruptionCast.Registration, TileProjectileV4.ClearCorruption, "Cultiway.SkillV4.ClearCorruption");
        AddBasis("v4.thaw_tile", ThawTileCast.Registration, TileProjectileV4.ThawTile, "Cultiway.SkillV4.ThawTile");
        AddBasis("v4.water_lash", WaterLashCast.Registration, WaterLashV4.Recipe, "Cultiway.SkillV4.WaterLash");
        AddBasis("v4.wood_stitch", WoodStitchCast.Registration, WoodStitchV4.Recipe, "Cultiway.SkillV4.WoodStitch",
            static (source, request) => WoodStitchCast.CanReach(source, request));
        AddBasis("v4.wind_cut", WindCutCast.Registration, WindCutV4.Recipe, "Cultiway.SkillV4.WindCut");
        AddBasis("v4.dampen_ray", DampenRayCast.Registration, DampenRayV4.Recipe, "Cultiway.SkillV4.DampenRay",
            static (source, request) => DampenRayCast.CanChooseTarget(source, request));
        AddBasis("v4.frost_soil", FrostSoilCast.Registration, TileProjectileV4.FrostSoil, "Cultiway.SkillV4.FrostSoil");
        AddBasis("v4.chill_lava", ChillLavaCast.Registration, TileProjectileV4.ChillLava, "Cultiway.SkillV4.ChillLava");
        AddBasis("v4.heavy_dew", HeavyDewCast.Registration, HeavyDewV4.Recipe, "Cultiway.SkillV4.HeavyDew");
        AddBasis("v4.ember_snare", EmberSnareCast.Registration, TrapV4.EmberSnare, "Cultiway.SkillV4.EmberSnare");
        AddBasis("v4.fume_pod", FumePodCast.Registration, TrapV4.FumePod, "Cultiway.SkillV4.FumePod");
        AddBasis("v4.kindle_spark", KindleSparkCast.Registration, KindleSparkV4.Recipe, "Cultiway.SkillV4.KindleSpark");
        AddBasis("v4.dry_shore", DryShoreCast.Registration, DryShoreV4.Recipe, "Cultiway.SkillV4.DryShore");
        AddBasis("v4.plane_slope", PlaneSlopeCast.Registration, PlaneSlopeV4.Recipe, "Cultiway.SkillV4.PlaneSlope");
        AddBasis("v4.frost_ground", FrostGroundCast.Registration, FrostGroundV4.Recipe, "Cultiway.SkillV4.FrostGround");
        AddBasis("v4.sear_thread", SearThreadCast.Registration, SearThreadV4.Recipe, "Cultiway.SkillV4.SearThread");
        AddBasis("v4.healing_rain", HealingRainCast.Registration, HealingRainV4.Recipe, "Cultiway.SkillV4.HealingRain");
        AddBasis("v4.mana_dew", ManaDewCast.Registration, RecipientSpellV4.Mana, "Cultiway.SkillV4.ManaDew",
            static (caster, target) => target.Object is Actor { data: not null } ally &&
                ManaDewCast.CanReachBody(caster, ally, target));
        AddBasis("v4.nourish_dew", NourishDewCast.Registration, RecipientSpellV4.Nourish, "Cultiway.SkillV4.NourishDew",
            static (caster, target) => target.Object is Actor { data: not null } ally &&
                NourishDewCast.CanReach(caster, ally, caster.current_position, target));
        AddBasis("v4.stamina_spring", StaminaSpringCast.Registration, RecipientSpellV4.Stamina, "Cultiway.SkillV4.StaminaSpring",
            static (caster, target) => target.Object is Actor { data: not null } ally &&
                StaminaSpringCast.CanReach(caster, ally, target));
        AddBasis("v4.grain_breath", GrainBreathCast.Registration, GrainBreathV4.Recipe, "Cultiway.SkillV4.GrainBreath");
        AddBasis("v4.reed_spark", ReedSparkCast.Registration, ReedSparkV4.Recipe, "Cultiway.SkillV4.ReedSpark");
        AddBasis("v4.copper_rivet", CopperRivetCast.Registration, CopperRivetV4.Recipe, "Cultiway.SkillV4.CopperRivet",
            static (caster, target) => CopperRivetCast.CanPickWall(caster, target));
        AddBasis("v4.frost_footing", FrostFootingCast.Registration, FrostFootingV4.Recipe, "Cultiway.SkillV4.FrostFooting");
        AddBasis("v4.lateral_bolt", LateralBoltCast.Registration, LateralBoltV4.Recipe, "Cultiway.SkillV4.LateralBolt");
        AddBasis("v4.frost_fold", FrostFoldCast.Registration, FrostFoldV4.Recipe, "Cultiway.SkillV4.FrostFold");
        AddBasis("v4.ripen_berries", RipenBerriesCast.Registration, RipenBerriesV4.Recipe, "Cultiway.SkillV4.RipenBerries",
            static (caster, target) => RipenBerriesCast.CanChooseBush(caster, target));
        AddBasis("v4.snowball", SnowballCast.Registration, RoundThrowV4.Snowball, "Cultiway.SkillV4.Snowball");
        AddBasis("v4.lob_stone", LobStoneCast.Registration, RoundThrowV4.LobStone, "Cultiway.SkillV4.LobStone");
        AddBasis("v4.armor_fade", ArmorFadeCast.Registration, ArmorFadeV4.Recipe, "Cultiway.SkillV4.ArmorFade");
        AddBasis("v4.dusk_lull", DuskLullCast.Registration, DuskLullV4.Recipe, "Cultiway.SkillV4.DuskLull");
        AddBasis("v4.snuff_gleam", SnuffGleamCast.Registration, SnuffGleamV4.Recipe, "Cultiway.SkillV4.SnuffGleam",
            SnuffGleamV4.CanReach);
        AddBasis("v4.spirit_pearl", SpiritPearlCast.Registration, RecipientSpellV4.SpiritPearl,
            "Cultiway.SkillV4.SpiritPearl", RecipientSpellV4.CanSendSpirit);
        AddBasis("v4.star_drop", StarDropCast.Registration, StarDropV4.Recipe, "Cultiway.SkillV4.StarDrop");
        AddBasis("v4.sprout_pulse", SproutPulseCast.Registration, SproutPulseV4.Recipe, "Cultiway.SkillV4.SproutPulse");
        AddBasis("v4.wind_spiral", WindSpiralCast.Registration, WindSpiralV4.Recipe, "Cultiway.SkillV4.WindSpiral");
        AddBasis("v4.warm_lantern", WarmLanternCast.Registration, WarmLanternV4.Recipe,
            "Cultiway.SkillV4.WarmLantern", WarmLanternV4.CanSend);
        AddBasis("v4.mend_armor", MendArmorCast.Registration, RecipientSpellV4.MendArmor,
            "Cultiway.SkillV4.MendArmor", RecipientSpellV4.CanSendPlates);
        AddBasis("v4.thaw_aid", ThawAidCast.Registration, RecipientSpellV4.ThawAid,
            "Cultiway.SkillV4.ThawAid", RecipientSpellV4.CanSendWarmth);
        AddBasis("v4.daze_shade", DazeShadeCast.Registration, RecipientSpellV4.DazeShade,
            "Cultiway.SkillV4.DazeShade", RecipientSpellV4.CanSendDaze);
        AddBasis("v4.restore_gait", RestoreGaitCast.Registration, RecipientSpellV4.RestoreGait,
            "Cultiway.SkillV4.RestoreGait", RecipientSpellV4.CanSendGait);
        AddBasis("v4.cleanse_poison", CleansePoisonCast.Registration, RecipientSpellV4.CleansePoison,
            "Cultiway.SkillV4.CleansePoison", RecipientSpellV4.CanSendCleanse, RecipientSpellV4.CanChooseCleanseFriend);
        AddBasis("v4.break_screen", BreakScreenCast.Registration, BreakScreenV4.Recipe, "Cultiway.SkillV4.BreakScreen");
        AddBasis("v4.flare_crack", FlareCrackCast.Registration, FlareCrackV4.Recipe, "Cultiway.SkillV4.FlareCrack");
        AddBasis("v4.pillar_flake", PillarFlakeCast.Registration, PillarFlakeV4.Recipe, "Cultiway.SkillV4.PillarFlake");
        AddBasis("v4.shore_ring", ShoreRingCast.Registration, ShoreRingV4.Recipe, "Cultiway.SkillV4.ShoreRing");
        AddBasis("v4.bark_shelter", BarkShelterCast.Registration, RecipientSpellV4.BarkShelter,
            "Cultiway.SkillV4.BarkShelter", RecipientSpellV4.CanShelterFriend);
        AddBasis("v4.wood_wisp", WoodWispCast.Registration, RecipientSpellV4.WoodWisp, "Cultiway.SkillV4.WoodWisp");
        AddBasis("v4.smoke_pearl", SmokePearlCast.Registration, RecipientSpellV4.SmokePearl,
            "Cultiway.SkillV4.SmokePearl", RecipientSpellV4.CanSendPlainSmoke);
        AddBasis("v4.heavy_nail", HeavyNailCast.Registration, RecipientSpellV4.HeavyNail,
            "Cultiway.SkillV4.HeavyNail", RecipientSpellV4.CanAimBareNail);
        AddBasis("v4.spirit_erode", SpiritErodeCast.Registration, RecipientSpellV4.SpiritErode,
            "Cultiway.SkillV4.SpiritErode", RecipientSpellV4.CanSendPlainErode);
        AddBasis("v4.veil_self", VeilSelfCast.Registration, VeilSelfV4.Recipe, "Cultiway.SkillV4.VeilSelf");
        AddBasis("v4.vine_snap", VineSnapCast.Registration, VineSnapV4.Recipe, "Cultiway.SkillV4.VineSnap");
        AddBasis("v4.ice_lock", IceLockCast.Registration, RecipientSpellV4.IceLock, "Cultiway.SkillV4.IceLock");
        AddBasis("v4.hanging_blade", HangingBladeCast.Registration, HangingBladeV4.Recipe,
            "Cultiway.SkillV4.HangingBlade");
        AddBasis("v4.stone_skin", StoneSkinCast.Registration, StoneSkinV4.Recipe, "Cultiway.SkillV4.StoneSkin");
        AddBasis("v4.dropped_bell", DroppedBellCast.Registration, RoundThrowV4.DroppedBell,
            "Cultiway.SkillV4.DroppedBell");
        AddBasis("v4.dawn_chime", DawnChimeCast.Registration, RecipientSpellV4.DawnChime,
            "Cultiway.SkillV4.DawnChime", RecipientSpellV4.CanChimeFriend);
        AddBasis("v4.uncurse_touch", UncurseTouchCast.Registration, RecipientSpellV4.UncurseTouch,
            "Cultiway.SkillV4.UncurseTouch", RecipientSpellV4.CanUncurseAnyFriend);
        AddBasis("v4.mend_timber", MendTimberCast.Registration, BuildingSpellV4.MendTimber,
            "Cultiway.SkillV4.MendTimber", BuildingSpellV4.CanTouchHealthyTimber);
        AddBasis("v4.rinse_timber", RinseTimberCast.Registration, BuildingSpellV4.RinseTimber,
            "Cultiway.SkillV4.RinseTimber", BuildingSpellV4.CanRinseUnburnedHouse);
        AddBasis("v4.unbind_vigor", UnbindVigorCast.Registration, RecipientSpellV4.UnbindVigor,
            "Cultiway.SkillV4.UnbindVigor", RecipientSpellV4.CanSendVigor);
        AddBasis("v4.wash_circle", WashCircleCast.Registration, WashCircleV4.Recipe, "Cultiway.SkillV4.WashCircle");
        AddBasis("v4.reveal_gleam", RevealGleamCast.Registration, RevealGleamV4.Recipe, "Cultiway.SkillV4.RevealGleam");
        AddBasis("v4.mud_snare", MudSnareCast.Registration, RecipientSpellV4.MudSnare, "Cultiway.SkillV4.MudSnare");
        AddBasis("v4.venom_pouch", VenomPouchCast.Registration, VenomPouchV4.Recipe, "Cultiway.SkillV4.VenomPouch");
        AddBasis("v4.quench_ally", QuenchAllyCast.Registration, RecipientSpellV4.QuenchAlly,
            "Cultiway.SkillV4.QuenchAlly", replacementTarget: RecipientSpellV4.CanQuenchAnyFriend);
        AddBasis("v4.unseal_voice", UnsealVoiceCast.Registration, RecipientSpellV4.UnsealVoice,
            "Cultiway.SkillV4.UnsealVoice", RecipientSpellV4.CanSendUnseal);
        AddBasis("v4.scour_grit", ScourGritCast.Registration, ScourGritV4.Recipe, "Cultiway.SkillV4.ScourGrit");
        AddBasis("v4.clear_blight", ClearBlightCast.Registration, RecipientSpellV4.ClearBlight,
            "Cultiway.SkillV4.ClearBlight", RecipientSpellV4.CanClearAnyFriend);
        AddBasis("v4.ground_shade", GroundShadeCast.Registration, GroundShadeV4.Recipe, "Cultiway.SkillV4.GroundShade");
        AddBasis("v4.nudge_feather", NudgeFeatherCast.Registration, RecipientSpellV4.NudgeFeather,
            "Cultiway.SkillV4.NudgeFeather");
        AddBasis("v4.flare_lift", FlareLiftCast.Registration, FlareLiftV4.Recipe, "Cultiway.SkillV4.FlareLift");
        AddBasis("v4.bark_scale", BarkScaleCast.Registration, BarkScaleV4.Recipe, "Cultiway.SkillV4.BarkScale");
        AddBasis("v4.shadow_pounce", ShadowPounceCast.Registration, ShadowPounceV4.Recipe, "Cultiway.SkillV4.ShadowPounce");
        AddBasis("v4.moon_crescent", MoonCrescentCast.Registration, MoonCrescentV4.Recipe, "Cultiway.SkillV4.MoonCrescent");
        AddBasis("v4.sunbeam", SunbeamCast.Registration, SunbeamV4.Recipe, "Cultiway.SkillV4.Sunbeam");
        AddBasis("v4.fan_ember", FanEmberCast.Registration, FanEmberV4.Recipe, "Cultiway.SkillV4.FanEmber");
        AddBasis("v4.sand_spray", SandSprayCast.Registration, SandSprayV4.Recipe, "Cultiway.SkillV4.SandSpray");
        AddBasis("v4.steady_step", SteadyStepCast.Registration, RecipientSpellV4.SteadyStep, "Cultiway.SkillV4.SteadyStep");
        AddBasis("v4.rouse_stance", RouseStanceCast.Registration, RecipientSpellV4.RouseStance, "Cultiway.SkillV4.RouseStance");
        AddBasis("v4.branch_snap", BranchSnapCast.Registration, BranchSnapV4.Recipe, "Cultiway.SkillV4.BranchSnap");
        AddBasis("v4.stone_wedge", StoneWedgeCast.Registration, StoneWedgeV4.Recipe, "Cultiway.SkillV4.StoneWedge");
        AddBasis("v4.gust_palm", GustPalmCast.Registration, GustPalmV4.Recipe, "Cultiway.SkillV4.GustPalm");
        AddBasis("v4.bough_cage", BoughCageCast.Registration, BoughCageV4.Recipe, "Cultiway.SkillV4.BoughCage");
        AddBasis("v4.undertow", UndertowCast.Registration, UndertowV4.Recipe, "Cultiway.SkillV4.Undertow");
        AddBasis("v4.thunder_might", ThunderMightCast.Registration, ThunderMightV4.Recipe, "Cultiway.SkillV4.ThunderMight");
        AddBasis("v4.tailwind", TailwindCast.Registration, TailwindV4.Recipe, "Cultiway.SkillV4.Tailwind");
        AddBasis("v4.channel_ripple", ChannelRippleCast.Registration, ChannelRippleV4.Recipe, "Cultiway.SkillV4.ChannelRipple");
        AddBasis("v4.sea_skim", SeaSkimCast.Registration, SeaSkimV4.Recipe, "Cultiway.SkillV4.SeaSkim");
        AddBasis("v4.swim_slap", SwimSlapCast.Registration, SwimSlapV4.Recipe, "Cultiway.SkillV4.SwimSlap");
        AddBasis("v4.foam_tide", FoamTideCast.Registration, FoamTideV4.Recipe, "Cultiway.SkillV4.FoamTide");
        AddBasis("v4.return_current", ReturnCurrentCast.Registration, ReturnCurrentV4.Recipe, "Cultiway.SkillV4.ReturnCurrent");
        AddBasis("v4.sand_spindle", SandSpindleCast.Registration, SandSpindleV4.Recipe, "Cultiway.SkillV4.SandSpindle");
        AddBasis("v4.frost_awl", FrostAwlCast.Registration, FrostAwlV4.Recipe, "Cultiway.SkillV4.FrostAwl");
        AddBasis("v4.ice_lance", IceLanceCast.Registration, IceLanceV4.Recipe, "Cultiway.SkillV4.IceLance");
        AddBasis("v4.venom_dart", VenomDartCast.Registration, VenomDartV4.Recipe, "Cultiway.SkillV4.VenomDart");
        AddBasis("v4.ember_sickle", EmberSickleCast.Registration, EmberSickleV4.Recipe, "Cultiway.SkillV4.EmberSickle");
        AddBasis("v4.sand_meteor", SandMeteorCast.Registration, SandMeteorV4.Recipe, "Cultiway.SkillV4.SandMeteor");
        AddBasis("v4.bent_volt", BentVoltCast.Registration, BentVoltV4.Recipe, "Cultiway.SkillV4.BentVolt");
        AddBasis("v4.loosen_wind", LoosenWindCast.Registration, RecipientSpellV4.LoosenWind,
            "Cultiway.SkillV4.LoosenWind", RecipientSpellV4.CanSendLoosening);
        AddBasis("v4.rolling_stone", RollingStoneCast.Registration, RollingStoneV4.Recipe, "Cultiway.SkillV4.RollingStone");
        AddBasis("v4.rolling_cobble", RollingCobbleCast.Registration, RollingCobbleV4.Recipe, "Cultiway.SkillV4.RollingCobble");
        AddBasis("v4.sand_jaws", SandJawsCast.Registration, SandJawsV4.Recipe, "Cultiway.SkillV4.SandJaws");
        AddBasis("v4.ice_mallet", IceMalletCast.Registration, IceMalletV4.Recipe, "Cultiway.SkillV4.IceMallet");
        AddBasis("v4.fissure_ridge", FissureRidgeCast.Registration, FissureRidgeV4.Recipe, "Cultiway.SkillV4.FissureRidge");
        AddBasis("v4.crawling_bolt", CrawlingBoltCast.Registration, CrawlingBoltV4.Recipe, "Cultiway.SkillV4.CrawlingBolt");
        AddBasis("v4.brush_step", BrushStepCast.Registration, RecipientSpellV4.BrushStep, "Cultiway.SkillV4.BrushStep");
        AddBasis("v4.clay_guard", ClayGuardCast.Registration, ClayGuardV4.Recipe, "Cultiway.SkillV4.ClayGuard");
        AddBasis("v4.spirit_guard", SpiritGuardCast.Registration, SpiritGuardV4.Recipe, "Cultiway.SkillV4.SpiritGuard");
        AddBasis("v4.iron_hammer", IronHammerCast.Registration, IronHammerV4.Recipe, "Cultiway.SkillV4.IronHammer");
        AddBasis("v4.rock_palm", RockPalmCast.Registration, RockPalmV4.Recipe, "Cultiway.SkillV4.RockPalm");
        AddBasis("v4.thunder_palm", ThunderPalmCast.Registration, ThunderPalmV4.Recipe, "Cultiway.SkillV4.ThunderPalm");
        AddBasis("v4.updraft", UpdraftCast.Registration, UpdraftV4.Recipe, "Cultiway.SkillV4.Updraft");
        AddBasis("v4.downdraft", DowndraftCast.Registration, DowndraftV4.Recipe, "Cultiway.SkillV4.Downdraft");
        AddBasis("v4.thunder_knock", ThunderKnockCast.Registration, ThunderKnockV4.Recipe, "Cultiway.SkillV4.ThunderKnock");
        AddBasis("v4.flame_elbow", FlameElbowCast.Registration, FlameElbowV4.Recipe, "Cultiway.SkillV4.FlameElbow");
        AddBasis("v4.fray_ward", FrayWardCast.Registration, RecipientSpellV4.FrayWard, "Cultiway.SkillV4.FrayWard");
        AddBasis("v4.frost_fan", FrostFanCast.Registration, FrostFanV4.Recipe, "Cultiway.SkillV4.FrostFan");
        AddBasis("v4.loose_bough", LooseBoughCast.Registration, RecipientSpellV4.LooseBough, "Cultiway.SkillV4.LooseBough");
        AddBasis("v4.shatter_frost", ShatterFrostCast.Registration, ShatterFrostV4.Recipe, "Cultiway.SkillV4.ShatterFrost");
        AddBasis("v4.prism_burst", PrismBurstCast.Registration, PrismBurstV4.Recipe, "Cultiway.SkillV4.PrismBurst");
        AddBasis("v4.bouncing_seed", BouncingSeedCast.Registration, BouncingSeedV4.Recipe, "Cultiway.SkillV4.BouncingSeed");
        AddBasis("v4.rebuff_tide", RebuffTideCast.Registration, RebuffTideV4.Recipe, "Cultiway.SkillV4.RebuffTide");
        AddBasis("v4.wake_spark", WakeSparkCast.Registration, RecipientSpellV4.WakeSpark, "Cultiway.SkillV4.WakeSpark");
        AddBasis("v4.roof_pebble", RoofPebbleCast.Registration, RoofPebbleV4.Recipe, "Cultiway.SkillV4.RoofPebble");
        AddBasis("v4.wind_retreat", WindRetreatCast.Registration, GroundStepV4.Retreat, "Cultiway.SkillV4.WindRetreat");
        AddBasis("v4.side_shade_step", SideShadeStepCast.Registration, GroundStepV4.Shade, "Cultiway.SkillV4.SideShadeStep");
        AddBasis("v4.wind_step", WindStepCast.Registration, GroundStepV4.Wind, "Cultiway.SkillV4.WindStep");
        AddBasis("v4.stone_hop", StoneHopCast.Registration, FootJumpV4.Stone, "Cultiway.SkillV4.StoneHop");
        AddBasis("v4.thunder_stomp", ThunderStompCast.Registration, FootJumpV4.Thunder, "Cultiway.SkillV4.ThunderStomp");
        AddBasis("v4.cross_fall", CrossFallCast.Registration, CrossFallV4.Recipe, "Cultiway.SkillV4.CrossFall");
        AddBasis("v4.geyser_lift", GeyserLiftCast.Registration, GeyserLiftV4.Recipe, "Cultiway.SkillV4.GeyserLift");
        AddBasis("v4.feather_brake", FeatherBrakeCast.Registration, FeatherBrakeV4.Recipe, "Cultiway.SkillV4.FeatherBrake");
        AddBasis("v4.back_blade", BackBladeCast.Registration, BackBladeV4.Recipe, "Cultiway.SkillV4.BackBlade");
        AddBasis("v4.cross_blades", CrossBladesCast.Registration, CrossBladesV4.Recipe, "Cultiway.SkillV4.CrossBlades");
        AddBasis("v4.inward_crystal", InwardCrystalCast.Registration, InwardCrystalV4.Recipe, "Cultiway.SkillV4.InwardCrystal");
        AddBasis("v4.forked_flame", ForkedFlameCast.Registration, ForkedFlameV4.Recipe, "Cultiway.SkillV4.ForkedFlame");
        AddBasis("v4.twin_leaf", TwinLeafCast.Registration, TwinLeafV4.Recipe, "Cultiway.SkillV4.TwinLeaf");
        AddBasis("v4.stone_wall", StoneWallCast.Registration, StoneWallV4.Recipe, "Cultiway.SkillV4.StoneWall");
        AddBasis("v4.lightning_link", LightningLinkCast.Registration, LightningLinkV4.Recipe, "Cultiway.SkillV4.LightningLink");
        AddBasis("v4.shadow_siphon", ShadowSiphonCast.Registration, ShadowSiphonV4.Recipe, "Cultiway.SkillV4.ShadowSiphon");
        AddBasis("v4.flame_breath", FlameBreathCast.Registration, FlameBreathV4.Recipe, "Cultiway.SkillV4.FlameBreath");
        AddBasis("v4.shadow_shears", ShadowShearsCast.Registration, ShadowShearsV4.Recipe, "Cultiway.SkillV4.ShadowShears",
            ShadowShearsV4.CanAim);
        AddBasis("v4.void_step", VoidStepCast.Registration, GroundStepV4.Void, "Cultiway.SkillV4.VoidStep");
        AddBasis("v4.metal_sweep", MetalSweepCast.Registration, MetalSweepV4.Recipe, "Cultiway.SkillV4.MetalSweep");
        AddBasis("v4.thorn_pierce", ThornPierceCast.Registration, ThornPierceV4.Recipe, "Cultiway.SkillV4.ThornPierce");
        AddBasis("v4.rising_prism", RisingPrismCast.Registration, RisingPrismV4.Recipe, "Cultiway.SkillV4.RisingPrism");
        AddBasis("v4.sky_spear", SkySpearCast.Registration, SkySpearV4.Recipe, "Cultiway.SkillV4.SkySpear");
        AddBasis("v4.chaos_ring", ChaosRingCast.Registration, ChaosRingV4.Recipe, "Cultiway.SkillV4.ChaosRing");
        AddBasis("v4.flow_silver", FlowSilverCast.Registration, FlowSilverV4.Recipe, "Cultiway.SkillV4.FlowSilver");
        AddBasis("v4.curved_twig", CurvedTwigCast.Registration, CurvedTwigV4.Recipe, "Cultiway.SkillV4.CurvedTwig");
        AddBasis("v4.return_mirror", ReturnMirrorCast.Registration, ReturnMirrorV4.Recipe, "Cultiway.SkillV4.ReturnMirror");
        AddBasis("v4.fold_sail", FoldSailCast.Registration, FoldSailV4.Recipe, "Cultiway.SkillV4.FoldSail");
        AddBasis("v4.vine_tether", VineTetherCast.Registration, VineTetherV4.Recipe, "Cultiway.SkillV4.VineTether");
        AddBasis("v4.guide_branch", GuideBranchCast.Registration, GuideBranchV4.Recipe, "Cultiway.SkillV4.GuideBranch");
        AddBasis("v4.grapple_step", GrappleStepCast.Registration, GroundStepV4.Grapple, "Cultiway.SkillV4.GrappleStep");
        AddBasis("v4.fish_leap", FishLeapCast.Registration, FishLeapV4.Recipe, "Cultiway.SkillV4.FishLeap");
        AddBasis("v4.orbit_plate", OrbitPlateCast.Registration, OrbitPlateV4.Recipe, "Cultiway.SkillV4.OrbitPlate");
        AddBasis("v4.ricochet_needle", RicochetNeedleCast.Registration, RicochetNeedleV4.Recipe, "Cultiway.SkillV4.RicochetNeedle");
        AddBasis("v4.returning_disc", ReturningDiscCast.Registration, ReturningDiscV4.Recipe, "Cultiway.SkillV4.ReturningDisc");
        AddBasis("v4.wing_sweep", WingSweepCast.Registration, WingSweepV4.Recipe, "Cultiway.SkillV4.WingSweep");
        AddBasis("v4.sweep_ray", SweepRayCast.Registration, SweepRayV4.Recipe, "Cultiway.SkillV4.SweepRay");
        AddBasis("v4.metal_needles", MetalNeedlesCast.Registration, MetalNeedlesV4.Recipe, "Cultiway.SkillV4.MetalNeedles");
        AddBasis("v4.tile_scatter", TileScatterCast.Registration, TileScatterV4.Recipe, "Cultiway.SkillV4.TileScatter");
        AddBasis("v4.split_frost", SplitFrostCast.Registration, SplittingProjectileV4.Frost, "Cultiway.SkillV4.SplitFrost");
        AddBasis("v4.chaos_splinters", ChaosSplintersCast.Registration, SplittingProjectileV4.Chaos, "Cultiway.SkillV4.ChaosSplinters");
        AddBasis("v4.water_orb", WaterOrbCast.Registration, WaterOrbV4.Recipe, "Cultiway.SkillV4.WaterOrb");
        AddBasis("v4.venom_mist", VenomMistCast.Registration, VenomMistV4.Recipe, "Cultiway.SkillV4.VenomMist");
        AddBasis("v4.ice_screen", IceScreenCast.Registration, IceScreenV4.Recipe, "Cultiway.SkillV4.IceScreen");
        AddBasis("v4.spring_heal", SpringHealCast.Registration, SpringHealV4.Recipe, "Cultiway.SkillV4.SpringHeal");
        AddBasis("v4.wave_stride", WaveStrideCast.Registration, WaveStrideV4.Recipe, "Cultiway.SkillV4.WaveStride");
        AddBasis("v4.flame_ring", FlameRingCast.Registration, FlameRingV4.Recipe, "Cultiway.SkillV4.FlameRing");
        AddBasis("v4.fire_pillar", FirePillarCast.Registration, FirePillarV4.Recipe, "Cultiway.SkillV4.FirePillar");
        AddBasis("v4.dune_fan", DuneFanCast.Registration, DuneFanV4.Recipe, "Cultiway.SkillV4.DuneFan");
        AddBasis("v4.copper_hook", CopperHookCast.Registration, CopperHookV4.Recipe, "Cultiway.SkillV4.CopperHook");
        AddBasis("v4.ember_star", EmberStarSkills.Registration, EmberStarV4.Recipe, "Cultiway.SkillV4.EmberStar");
        AddBasis("v4.dawn_line", DawnLineCast.Registration, DawnLineV4.Recipe, "Cultiway.SkillV4.DawnLine");
        AddBasis("v4.gleam_mend", GleamMendCast.Registration, GleamMendV4.Recipe, "Cultiway.SkillV4.GleamMend");
        AddBasis("v4.verdant_balm", VerdantBalmCast.Registration, VerdantBalmV4.Recipe, "Cultiway.SkillV4.VerdantBalm");
        AddBasis("v4.hopping_coal", HoppingCoalCast.Registration, HoppingCoalV4.Recipe, "Cultiway.SkillV4.HoppingCoal");
        AddBasis("v4.water_press", WaterPressCast.Registration, WaterPressV4.Recipe, "Cultiway.SkillV4.WaterPress");
        AddBasis("v4.wall_spark", WallSparkCast.Registration, WallSparkV4.Recipe, "Cultiway.SkillV4.WallSpark");
        LightningSpec thunder = LightningSkills.Basic;
        AddBasis("v4.lightning", new BasicSpellDefinition(thunder.Id, thunder.Label, "artifact_atoms/thunder_pattern",
            thunder.Cost, thunder.Range, thunder.Radius, (_, _) => null, ActiveAbilityTargetMode.ObjectOrPoint)
            { Relation = SkillUseTargetRelation.Hostile },
            LightningV4.Recipe, "Cultiway.SkillV4.Lightning");
    }

    /// <summary>沿用原术的名字、选择条件和正常支付资料，执行时传入四代配方。</summary>
    private static void AddBasis(string id, BasicSpellDefinition original, SpellRecipe recipe, string label,
        Func<Actor, ActiveAbilityTarget, bool> replacementAim = null, Func<Actor, BaseSimObject, bool> replacementTarget = null)
    {
        recipe.ActorAction = SpellActorActions.Resolve(id, recipe);
        BasicSpellDefinition definition = WithRecipe(id, original, RecipeComposer.Compose(recipe), label, allowAutonomous: true);
        bases.Add(id, (definition, recipe, replacementAim, replacementTarget));
    }

    /// <summary>从词条组合出完整配方。接出的下一招从当前真实结果开始。</summary>
    private static (BasicSpellDefinition Definition, SpellRecipe Recipe) RegisterCombination(Combination data,
        Func<string, (BasicSpellDefinition Definition, SpellRecipe Recipe)> resolve)
    {
        if (string.IsNullOrWhiteSpace(data?.Id) || !data.Id.StartsWith("v4.", StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(data.Base) || string.IsNullOrWhiteSpace(data.Label) ||
            !bases.TryGetValue(data.Base, out var basis))
            throw new ArgumentException("缺少有效的编号、名称或基础术");
        var rules = new List<SpellAffix>();
        foreach (string affix in data.Affixes ?? Array.Empty<string>())
        {
            if (affix == null || !affixes.TryGetValue(affix, out SpellAffix rule))
                throw new ArgumentException($"没有这个词条「{affix}」");
            rules.Add(rule);
        }
        if (data.ReplaceEffects) rules.Add(new SpellAffix { ReplaceEffects = Array.Empty<EffectRule>() });
        foreach (TileEffectV4 tileEffect in data.TileEffects ?? Array.Empty<TileEffectV4>())
            rules.Add(tileEffect.Build());
        foreach (SpellV4Follow link in data.Follows ?? Array.Empty<SpellV4Follow>())
        {
            var follow = resolve(link.Spell);
            rules.Add(link.Build(follow.Recipe, follow.Definition));
        }
        SpellRecipe recipe = RecipeComposer.Compose(basis.Recipe, rules.ToArray());
        if (recipe.Shape is IWorldSpellBody body && !body.CanSchedule(recipe))
            throw new ArgumentException("实际移动需要一条可通行的路线，同一人物当前只能走一份");
        BasicSpellDefinition definition = WithRecipe(data.Id, basis.Definition, recipe, data.Label,
            data.ReplaceEffects ? basis.ReplacementAim : null, data.ReplaceEffects ? basis.ReplacementTarget : null,
            keepDeferredPayment: !data.ReplaceEffects);
        return (definition, recipe);
    }

    /// <summary>保持原术的正式选点与付费入口。</summary>
    private static BasicSpellDefinition WithRecipe(string id, BasicSpellDefinition original, SpellRecipe recipe, string label,
        Func<Actor, ActiveAbilityTarget, bool> replacementAim = null, Func<Actor, BaseSimObject, bool> replacementTarget = null,
        bool keepDeferredPayment = true, bool allowAutonomous = false) =>
        new(id, label, original.Icon, original.Cost, original.Range, original.Radius,
            (input, aim) => WorldSpellCast.Create(id, recipe, input.Source, aim, input.Target), original.TargetMode)
        {
            Channel = original.Channel,
            Mobility = original.Mobility,
            Relation = original.Relation,
            Ready = original.Ready,
            PrepareTarget = replacementTarget ?? original.PrepareTarget,
            PrepareWithAim = original.PrepareWithAim,
            AimRule = replacementAim ?? original.AimRule,
            AlsoCheckDefaultAim = original.AlsoCheckDefaultAim,
            PayOnEffect = original.PayOnEffect && keepDeferredPayment,
            Role = original.Role,
            AdvancedCombat = !allowAutonomous || original.AdvancedCombat,
            AiWeight = original.AiWeight,
        };

    /// <summary>组合里可以独立选择起点、阵列、轨迹与接在结果上的新效果。</summary>
    private sealed class Combination
    {
        public string Id { get; set; }
        public string Base { get; set; }
        public string Label { get; set; }
        public string[] Affixes { get; set; }
        public bool ReplaceEffects { get; set; }
        public SpellV4Follow[] Follows { get; set; }
        public TileEffectV4[] TileEffects { get; set; }
    }
}
