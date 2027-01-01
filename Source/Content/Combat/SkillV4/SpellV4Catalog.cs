using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.BasicSpells.EmberStar;
using Cultiway.Content.Combat.BasicSpells.Lightning;
using Cultiway.Core.Semantics;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Usage;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using Material = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>登记四代形态和可配置的组合，同一配方走正常技能栏入口。</summary>
internal static partial class SpellV4Catalog
{
    /// <summary>模组登记的基础术及其默认执行资料。</summary>
    private static readonly Dictionary<string, (BasicSpellDefinition Definition, SpellRecipe Recipe)> bases =
        new(StringComparer.Ordinal);

    /// <summary>只索引固定目录的修行来历，不缓存人物或世界成品。</summary>
    internal static readonly Dictionary<string, ArtRoot> Traditions = new();

    /// <summary>以主术为同族研究的依据。</summary>
    internal static string FamilyOf(string id) => SpellV4Creations.DesignOf(id)?.Basis ?? id;

    /// <summary>供学习资料登记和正式施放使用的完整配方。</summary>
    internal static IEnumerable<(BasicSpellDefinition Definition, SpellRecipe Recipe)> Recipes
    {
        get
        {
            foreach (var entry in bases.Values) yield return scores.TryGetValue(entry.Definition.Id,out var score) ? score.Original : entry;
        }
    }

    /// <summary>按已经记录在人物身上的稳定编号读取招式。</summary>
    internal static bool TryGet(string id, out BasicSpellDefinition definition)
    {
        definition = scores.TryGetValue(id,out var score) ? score.Original.Definition : bases.TryGetValue(id, out var entry) ? entry.Definition : SpellV4Creations.Find(id)?.Definition;
        return definition != null;
    }

    /// <summary>已学招式估算真实起手与路线时沿用正式配方。</summary>
    internal static SpellRecipe RecipeFor(string id) => bound.TryGetValue(id, out var owned) ? owned.Original :
        scores.TryGetValue(id,out var score) ? score.Original.Recipe : bases.TryGetValue(id, out var entry) ? entry.Recipe : SpellV4Creations.Find(id)?.Recipe;

    /// <summary>从术式本身取元素，时空两类在现有灵根体系中共用混沌。</summary>
    internal static SemanticAsset ResolveElement(SpellRecipe recipe) => recipe?.Material switch
    {
        Material.Fire => SkillSemantics.Element.Fire,
        Material.Ice => SkillSemantics.Element.Ice,
        Material.Water => SkillSemantics.Element.Water,
        Material.Wind => SkillSemantics.Element.Wind,
        Material.Lightning => SkillSemantics.Element.Lightning,
        Material.Metal => SkillSemantics.Element.Iron,
        Material.Wood => SkillSemantics.Element.Wood,
        Material.Earth => SkillSemantics.Element.Earth,
        Material.Poison => SkillSemantics.Element.Poison,
        Material.Yin => SkillSemantics.Element.Neg,
        Material.Yang => SkillSemantics.Element.Pos,
        Material.Chaos or Material.Space or Material.Time => SkillSemantics.Element.Entropy,
        _ => SkillSemantics.Element.Generic,
    };

    /// <summary>只把已经拆出画法和效果的基础术放进四代目录。</summary>
    internal static void Register()
    {
        Core.Combat.Tactical.CombatWorldService.RallyCompanion = YaoBeasts.SpiritBond.Rally;
        Core.Combat.Tactical.CombatWorldService.LinkedAlly = (a, b) =>
            YaoBeasts.SpiritBond.Other(a) == b && !Core.Skills.Effects.SkillTargetRelationResolver.HasHostileRelation(a, b);
        if (bases.Count != 0) return;
        AddPrepared(SpellV4Content.PlainFire, SpellV4Content.Fireball, Material.Fire);
        AddPrepared(SpellV4Content.PlainWater, SpellV4Content.WaterVeil, Material.Water);
        RegisterMigrated();
        foreach (var art in Arts.Offerings()) AddBasis(art.Spell, art.Material, art.Recipe);
        foreach (var art in HeavenArts.Offerings()) AddBasis(art.Spell, art.Material, art.Recipe);
        foreach (var operation in Crafting.WorkSpells.All.Values)
            AddBasis(operation.Definition, operation.Material, operation.Recipe);
        foreach (var contribution in FieldSpells.Offerings())
            AddBasis(contribution.Spell, contribution.Material, contribution.Recipe);
        AddBasis(SpellV4Content.PoisonPoolId, Material.Poison, SpellV4Content.PlainPoison, SpellV4Content.PoisonPool, "Cultiway.SkillV4.PoisonPool");
        AddGround("lightning_lane", Material.Lightning, "LightningLane", "thunder", GroundAreaV4.LightningLane, 12f, 5.5f);
        AddGround("frost_bank", Material.Ice, "FrostBank", "ice", GroundAreaV4.FrostBank, 9f, 3.1f, BasicSpellRole.Control);
        AddGround("spring_well", Material.Wood, "SpringWell", "wood", GroundAreaV4.SpringWell, 10f, 3.1f, BasicSpellRole.Support);
        AddGround("spring_ring", Material.Wood, "SpringRing", "wood", GroundAreaV4.SpringRing, 10f, 3.1f, BasicSpellRole.Support);
        AddGround("ember_trail", Material.Fire, "EmberTrail", "fire", GroundAreaV4.EmberTrail, 6f, 1.25f);
        AddGround("mud_pool", Material.Earth, "MudPool", "earth", GroundAreaV4.MudPool, 8f, 2.8f, BasicSpellRole.Control);
        AddPrepared(TimeStopV4.Definition, TimeStopV4.Recipe, Material.Time);
        AddPrepared(ReviveAllyV4.Definition, ReviveAllyV4.Recipe, Material.Wood);
        AddPrepared(BlackHoleV4.Definition, BlackHoleV4.Recipe, Material.Space);
        AddBasis(ElementalStormsV4.FireDefinition, Material.Fire, ElementalStormsV4.FireRecipe);
        AddBasis(ElementalStormsV4.IceDefinition, Material.Ice, ElementalStormsV4.IceRecipe);
        AddBasis(ElementalStormsV4.ThunderDefinition, Material.Lightning, ElementalStormsV4.ThunderRecipe);
        AddPrepared(StoneAndCharmV4.StoneDefinition, StoneAndCharmV4.StoneRecipe, Material.Earth);
        AddPrepared(StoneAndCharmV4.CharmDefinition, StoneAndCharmV4.CharmRecipe, Material.Yin);
        AddPrepared(SummonAndPortalV4.SummonDefinition, SummonAndPortalV4.SummonRecipe, Material.Yang);
        AddPrepared(SummonAndPortalV4.PortalDefinition, SummonAndPortalV4.PortalRecipe, Material.Space);
        AddBasis("v4.spirit_blade", Material.Metal, SpellV4Content.Register("v4.spirit_blade", "SpiritBlade", "iron",
            SpiritBladeV4.Recipe, 5f, hostileGround: true), SpiritBladeV4.Recipe, "Cultiway.SkillV4.SpiritBlade");
        AddPrepared(HomingVolleyV4.Definition, HomingVolleyV4.Recipe, Material.Metal);
        foreach (var art in HeavenArts.Supplement()) AddBasis(art.Spell, art.Material, art.Recipe);
        foreach (var art in ImmortalArts.Offerings()) AddBasis(art.Spell, art.Material, art.Recipe);
        foreach (var art in ImmortalArts.Forbidden()) AddBasis(art.Spell, art.Material, art.Recipe);
        foreach (var art in ImmortalArts.Adversity()) AddBasis(art.Spell, art.Material, art.Recipe);
        foreach (var art in ImmortalArts.Volumes()) AddBasis(art.Spell, art.Material, art.Recipe);
        ImmortalArts.RegisterMeasures();
        ImmortalArts.OpenSchools();
        SchoolGestures.Arrange();
        ExternalPotions.PotionArts.Register();

    }

    private static void AddGround(string key, string material, string name, string icon, SpellRecipe recipe, float cost, float radius,
        BasicSpellRole role = BasicSpellRole.Attack)
    {
        string id = "v4." + key;
        var definition = SpellV4Content.Register(id, name, icon, recipe, cost, radius);
        definition.Role = role;
        AddBasis(id, material, definition, recipe, "Cultiway.SkillV4." + name);
    }

    /// <summary>登记已经带有四代施放入口的基础术。</summary>
    private static void AddPrepared(BasicSpellDefinition definition, SpellRecipe recipe, string material)
    {
        PrepareBase(definition.Id,definition,recipe,material);
        bases.Add(definition.Id, (definition, recipe));
    }

    /// <summary>为一项新编写的基础术绑定默认的四代施放入口。</summary>
    private static void AddBasis(BasicSpellDefinition definition, string material, SpellRecipe recipe) =>
        AddBasis(definition.Id, material, definition, recipe, definition.Label);

    /// <summary>为已经完成拆分的招式登记基础版本。</summary>
    private static void RegisterMigrated()
    {
        AddBasis("v4.earth_spike", Material.Earth, EarthSpikeCast.Registration, EarthSpikeV4.Recipe, "Cultiway.SkillV4.EarthSpike");
        AddBasis("v4.falling_bough", Material.Wood, FallingBoughCast.Registration, FallingBoughV4.Recipe, "Cultiway.SkillV4.FallingBough");
        AddBasis("v4.water_surge", Material.Water, WaterSurgeCast.Registration, WaterSurgeV4.Recipe, "Cultiway.SkillV4.WaterSurge");
        AddBasis("v4.hail_fall", Material.Ice, HailFallCast.Registration, HailFallV4.Recipe, "Cultiway.SkillV4.HailFall");
        AddBasis("v4.spark_mine", Material.Lightning, SparkMineCast.Registration, SparkMineV4.Recipe, "Cultiway.SkillV4.SparkMine");
        AddBasis("v4.wind_prune", Material.Wind, WindPruneCast.Registration, WindPruneV4.Recipe, "Cultiway.SkillV4.WindPrune");
        AddBasis("v4.douse_mist", Material.Water, DouseMistCast.Registration, DouseMistV4.Recipe, "Cultiway.SkillV4.DouseMist");
        AddBasis("v4.restore_land", Material.Earth, new BasicSpellDefinition("v4.restore_land", "Cultiway.SkillV4.RestoreLand",
            "element_root/earth", 5f, 8f, 0f, ActiveAbilityTargetMode.Point)
        {
            AimRule = (actor, order) => order.Object == null && WorldInfluence.CanRepair(GroundCoverageV4.At(order.Position)) &&
                (actor.current_position - (Vector2)order.Position).sqrMagnitude <= 64f
        }, TileWorkV4.Restore, "Cultiway.SkillV4.RestoreLand");
        AddBasis("v4.clean_earth", Material.Earth, CleanEarthCast.Registration, TileWorkV4.CleanEarth, "Cultiway.SkillV4.CleanEarth");
        AddBasis("v4.smother_tile", Material.Earth, SmotherTileCast.Registration, TileWorkV4.SmotherTile, "Cultiway.SkillV4.SmotherTile");
        AddBasis("v4.loam_press", Material.Earth, LoamPressCast.Registration, TileWorkV4.LoamPress, "Cultiway.SkillV4.LoamPress");
        AddBasis("v4.leaf_cover", Material.Wood, LeafCoverCast.Registration, TileWorkV4.LeafCover, "Cultiway.SkillV4.LeafCover");
        AddBasis("v4.clear_corruption", Material.Yang, ClearCorruptionCast.Registration, TileProjectileV4.ClearCorruption, "Cultiway.SkillV4.ClearCorruption");
        AddBasis("v4.thaw_tile", Material.Yang, ThawTileCast.Registration, TileProjectileV4.ThawTile, "Cultiway.SkillV4.ThawTile");
        AddBasis("v4.water_lash", Material.Water, WaterLashCast.Registration, WaterLashV4.Recipe, "Cultiway.SkillV4.WaterLash");
        AddBasis("v4.wood_stitch", Material.Wood, WoodStitchCast.Registration, WoodStitchV4.Recipe, "Cultiway.SkillV4.WoodStitch");
        AddBasis("v4.wind_cut", Material.Wind, WindCutCast.Registration, WindCutV4.Recipe, "Cultiway.SkillV4.WindCut");
        AddBasis("v4.dampen_ray", Material.Yang, DampenRayCast.Registration, DampenRayV4.Recipe, "Cultiway.SkillV4.DampenRay");
        AddBasis("v4.frost_soil", Material.Ice, FrostSoilCast.Registration, TileProjectileV4.FrostSoil, "Cultiway.SkillV4.FrostSoil");
        AddBasis("v4.chill_lava", Material.Water, ChillLavaCast.Registration, TileProjectileV4.ChillLava, "Cultiway.SkillV4.ChillLava");
        AddBasis("v4.heavy_dew", Material.Water, HeavyDewCast.Registration, HeavyDewV4.Recipe, "Cultiway.SkillV4.HeavyDew");
        AddBasis("v4.ember_snare", Material.Fire, EmberSnareCast.Registration, TrapV4.EmberSnare, "Cultiway.SkillV4.EmberSnare");
        AddBasis("v4.fume_pod", Material.Poison, FumePodCast.Registration, TrapV4.FumePod, "Cultiway.SkillV4.FumePod");
        AddBasis("v4.kindle_spark", Material.Fire, KindleSparkCast.Registration, KindleSparkV4.Recipe, "Cultiway.SkillV4.KindleSpark");
        AddBasis("v4.dry_shore", Material.Fire, DryShoreCast.Registration, DryShoreV4.Recipe, "Cultiway.SkillV4.DryShore");
        AddBasis("v4.plane_slope", Material.Earth, PlaneSlopeCast.Registration, PlaneSlopeV4.Recipe, "Cultiway.SkillV4.PlaneSlope");
        AddBasis("v4.frost_ground", Material.Ice, FrostGroundCast.Registration, FrostGroundV4.Recipe, "Cultiway.SkillV4.FrostGround");
        AddBasis("v4.sear_thread", Material.Fire, SearThreadCast.Registration, SearThreadV4.Recipe, "Cultiway.SkillV4.SearThread");
        AddBasis("v4.healing_rain", Material.Water, HealingRainCast.Registration, HealingRainV4.Recipe, "Cultiway.SkillV4.HealingRain");
        AddBasis("v4.mana_dew", Material.Water, ManaDewCast.Registration, RecipientSpellV4.Mana, "Cultiway.SkillV4.ManaDew");
        AddBasis("v4.nourish_dew", Material.Wood, NourishDewCast.Registration, RecipientSpellV4.Nourish, "Cultiway.SkillV4.NourishDew");
        AddBasis("v4.stamina_spring", Material.Water, StaminaSpringCast.Registration, RecipientSpellV4.Stamina, "Cultiway.SkillV4.StaminaSpring");
        AddBasis("v4.grain_breath", Material.Wood, GrainBreathCast.Registration, GrainBreathV4.Recipe, "Cultiway.SkillV4.GrainBreath");
        AddBasis("v4.reed_spark", Material.Fire, ReedSparkCast.Registration, ReedSparkV4.Recipe, "Cultiway.SkillV4.ReedSpark");
        AddBasis("v4.copper_rivet", Material.Metal, CopperRivetCast.Registration, CopperRivetV4.Recipe, "Cultiway.SkillV4.CopperRivet");
        AddBasis("v4.frost_footing", Material.Ice, FrostFootingCast.Registration, FrostFootingV4.Recipe, "Cultiway.SkillV4.FrostFooting");
        AddBasis("v4.lateral_bolt", Material.Lightning, LateralBoltCast.Registration, LateralBoltV4.Recipe, "Cultiway.SkillV4.LateralBolt");
        AddBasis("v4.frost_fold", Material.Ice, FrostFoldCast.Registration, FrostFoldV4.Recipe, "Cultiway.SkillV4.FrostFold");
        AddBasis("v4.ripen_berries", Material.Wood, RipenBerriesCast.Registration, RipenBerriesV4.Recipe, "Cultiway.SkillV4.RipenBerries");
        AddBasis("v4.snowball", Material.Ice, SnowballCast.Registration, RoundThrowV4.Snowball, "Cultiway.SkillV4.Snowball");
        AddBasis("v4.lob_stone", Material.Earth, LobStoneCast.Registration, RoundThrowV4.LobStone, "Cultiway.SkillV4.LobStone");
        AddBasis("v4.armor_fade", Material.Metal, ArmorFadeCast.Registration, ArmorFadeV4.Recipe, "Cultiway.SkillV4.ArmorFade");
        AddBasis("v4.dusk_lull", Material.Chaos, DuskLullCast.Registration, DuskLullV4.Recipe, "Cultiway.SkillV4.DuskLull");
        AddBasis("v4.snuff_gleam", Material.Yin, SnuffGleamCast.Registration, SnuffGleamV4.Recipe, "Cultiway.SkillV4.SnuffGleam");
        AddBasis("v4.spirit_pearl", Material.Yang, SpiritPearlCast.Registration, RecipientSpellV4.SpiritPearl,
            "Cultiway.SkillV4.SpiritPearl");
        AddBasis("v4.star_drop", Material.Chaos, StarDropCast.Registration, StarDropV4.Recipe, "Cultiway.SkillV4.StarDrop");
        AddBasis("v4.sprout_pulse", Material.Wood, SproutPulseCast.Registration, SproutPulseV4.Recipe, "Cultiway.SkillV4.SproutPulse");
        AddBasis("v4.wind_spiral", Material.Wind, WindSpiralCast.Registration, WindSpiralV4.Recipe, "Cultiway.SkillV4.WindSpiral");
        AddBasis("v4.warm_lantern", Material.Yang, WarmLanternCast.Registration, WarmLanternV4.Recipe,
            "Cultiway.SkillV4.WarmLantern");
        AddBasis("v4.mend_armor", Material.Metal, MendArmorCast.Registration, RecipientSpellV4.MendArmor,
            "Cultiway.SkillV4.MendArmor");
        AddBasis("v4.thaw_aid", Material.Fire, ThawAidCast.Registration, RecipientSpellV4.ThawAid,
            "Cultiway.SkillV4.ThawAid");
        AddBasis("v4.daze_shade", Material.Yin, DazeShadeCast.Registration, RecipientSpellV4.DazeShade,
            "Cultiway.SkillV4.DazeShade");
        AddBasis("v4.restore_gait", Material.Yang, RestoreGaitCast.Registration, RecipientSpellV4.RestoreGait,
            "Cultiway.SkillV4.RestoreGait");
        AddBasis("v4.cleanse_poison", Material.Yang, CleansePoisonCast.Registration, RecipientSpellV4.CleansePoison,
            "Cultiway.SkillV4.CleansePoison");
        AddBasis("v4.break_screen", Material.Metal, BreakScreenCast.Registration, BreakScreenV4.Recipe, "Cultiway.SkillV4.BreakScreen");
        AddBasis("v4.flare_crack", Material.Fire, FlareCrackCast.Registration, FlareCrackV4.Recipe, "Cultiway.SkillV4.FlareCrack");
        AddBasis("v4.pillar_flake", Material.Earth, PillarFlakeCast.Registration, PillarFlakeV4.Recipe, "Cultiway.SkillV4.PillarFlake");
        AddBasis("v4.shore_ring", Material.Water, ShoreRingCast.Registration, ShoreRingV4.Recipe, "Cultiway.SkillV4.ShoreRing");
        AddBasis("v4.bark_shelter", Material.Wood, BarkShelterCast.Registration, RecipientSpellV4.BarkShelter,
            "Cultiway.SkillV4.BarkShelter");
        AddBasis("v4.wood_wisp", Material.Wood, WoodWispCast.Registration, RecipientSpellV4.WoodWisp, "Cultiway.SkillV4.WoodWisp");
        AddBasis("v4.smoke_pearl", Material.Yin, SmokePearlCast.Registration, RecipientSpellV4.SmokePearl,
            "Cultiway.SkillV4.SmokePearl");
        AddBasis("v4.heavy_nail", Material.Metal, HeavyNailCast.Registration, RecipientSpellV4.HeavyNail,
            "Cultiway.SkillV4.HeavyNail");
        AddBasis("v4.spirit_erode", Material.Yin, SpiritErodeCast.Registration, RecipientSpellV4.SpiritErode,
            "Cultiway.SkillV4.SpiritErode");
        AddBasis("v4.veil_self", Material.Yin, VeilSelfCast.Registration, VeilSelfV4.Recipe, "Cultiway.SkillV4.VeilSelf");
        AddBasis("v4.vine_snap", Material.Wood, VineSnapCast.Registration, VineSnapV4.Recipe, "Cultiway.SkillV4.VineSnap");
        AddBasis("v4.ice_lock", Material.Ice, IceLockCast.Registration, RecipientSpellV4.IceLock, "Cultiway.SkillV4.IceLock");
        AddBasis("v4.hanging_blade", Material.Metal, HangingBladeCast.Registration, HangingBladeV4.Recipe,
            "Cultiway.SkillV4.HangingBlade");
        AddBasis("v4.stone_skin", Material.Earth, StoneSkinCast.Registration, StoneSkinV4.Recipe, "Cultiway.SkillV4.StoneSkin");
        AddBasis("v4.dropped_bell", Material.Metal, DroppedBellCast.Registration, RoundThrowV4.DroppedBell,
            "Cultiway.SkillV4.DroppedBell");
        AddBasis("v4.dawn_chime", Material.Yang, DawnChimeCast.Registration, RecipientSpellV4.DawnChime,
            "Cultiway.SkillV4.DawnChime");
        AddBasis("v4.uncurse_touch", Material.Yang, UncurseTouchCast.Registration, RecipientSpellV4.UncurseTouch,
            "Cultiway.SkillV4.UncurseTouch");
        AddBasis("v4.mend_timber", Material.Wood, MendTimberCast.Registration, BuildingSpellV4.MendTimber,
            "Cultiway.SkillV4.MendTimber");
        AddBasis("v4.rinse_timber", Material.Water, RinseTimberCast.Registration, BuildingSpellV4.RinseTimber,
            "Cultiway.SkillV4.RinseTimber");
        AddBasis("v4.unbind_vigor", Material.Fire, UnbindVigorCast.Registration, RecipientSpellV4.UnbindVigor,
            "Cultiway.SkillV4.UnbindVigor");
        AddBasis("v4.wash_circle", Material.Water, WashCircleCast.Registration, WashCircleV4.Recipe, "Cultiway.SkillV4.WashCircle");
        AddBasis("v4.reveal_gleam", Material.Yang, RevealGleamCast.Registration, RevealGleamV4.Recipe, "Cultiway.SkillV4.RevealGleam");
        AddBasis("v4.mud_snare", Material.Earth, MudSnareCast.Registration, RecipientSpellV4.MudSnare, "Cultiway.SkillV4.MudSnare");
        AddBasis("v4.venom_pouch", Material.Poison, VenomPouchCast.Registration, VenomPouchV4.Recipe, "Cultiway.SkillV4.VenomPouch");
        AddBasis("v4.quench_ally", Material.Water, QuenchAllyCast.Registration, RecipientSpellV4.QuenchAlly,
            "Cultiway.SkillV4.QuenchAlly");
        AddBasis("v4.unseal_voice", Material.Yang, UnsealVoiceCast.Registration, RecipientSpellV4.UnsealVoice,
            "Cultiway.SkillV4.UnsealVoice");
        AddBasis("v4.scour_grit", Material.Earth, ScourGritCast.Registration, ScourGritV4.Recipe, "Cultiway.SkillV4.ScourGrit");
        AddBasis("v4.clear_blight", Material.Yang, ClearBlightCast.Registration, RecipientSpellV4.ClearBlight,
            "Cultiway.SkillV4.ClearBlight");
        AddBasis("v4.ground_shade", Material.Yin, GroundShadeCast.Registration, GroundShadeV4.Recipe, "Cultiway.SkillV4.GroundShade");
        AddBasis("v4.nudge_feather", Material.Wind, NudgeFeatherCast.Registration, RecipientSpellV4.NudgeFeather,
            "Cultiway.SkillV4.NudgeFeather");
        AddBasis("v4.flare_lift", Material.Fire, FlareLiftCast.Registration, FlareLiftV4.Recipe, "Cultiway.SkillV4.FlareLift");
        AddBasis("v4.bark_scale", Material.Wood, BarkScaleCast.Registration, BarkScaleV4.Recipe, "Cultiway.SkillV4.BarkScale");
        AddBasis("v4.shadow_pounce", Material.Yin, ShadowPounceCast.Registration, ShadowPounceV4.Recipe, "Cultiway.SkillV4.ShadowPounce");
        AddBasis("v4.moon_crescent", Material.Yin, MoonCrescentCast.Registration, MoonCrescentV4.Recipe, "Cultiway.SkillV4.MoonCrescent");
        AddBasis("v4.sunbeam", Material.Yang, SunbeamCast.Registration, SunbeamV4.Recipe, "Cultiway.SkillV4.Sunbeam");
        AddBasis("v4.fan_ember", Material.Fire, FanEmberCast.Registration, FanEmberV4.Recipe, "Cultiway.SkillV4.FanEmber");
        AddBasis("v4.sand_spray", Material.Earth, SandSprayCast.Registration, SandSprayV4.Recipe, "Cultiway.SkillV4.SandSpray");
        AddBasis("v4.steady_step", Material.Wind, SteadyStepCast.Registration, RecipientSpellV4.SteadyStep, "Cultiway.SkillV4.SteadyStep");
        AddBasis("v4.rouse_stance", Material.Yang, RouseStanceCast.Registration, RecipientSpellV4.RouseStance, "Cultiway.SkillV4.RouseStance");
        AddBasis("v4.branch_snap", Material.Wood, BranchSnapCast.Registration, BranchSnapV4.Recipe, "Cultiway.SkillV4.BranchSnap");
        AddBasis("v4.stone_wedge", Material.Earth, StoneWedgeCast.Registration, StoneWedgeV4.Recipe, "Cultiway.SkillV4.StoneWedge");
        AddBasis("v4.gust_palm", Material.Wind, GustPalmCast.Registration, GustPalmV4.Recipe, "Cultiway.SkillV4.GustPalm");
        AddBasis("v4.bough_cage", Material.Wood, BoughCageCast.Registration, BoughCageV4.Recipe, "Cultiway.SkillV4.BoughCage");
        AddBasis("v4.undertow", Material.Water, UndertowCast.Registration, UndertowV4.Recipe, "Cultiway.SkillV4.Undertow");
        AddBasis("v4.thunder_might", Material.Lightning, ThunderMightCast.Registration, ThunderMightV4.Recipe, "Cultiway.SkillV4.ThunderMight");
        AddBasis("v4.tailwind", Material.Wind, TailwindCast.Registration, TailwindV4.Recipe, "Cultiway.SkillV4.Tailwind");
        AddBasis("v4.channel_ripple", Material.Water, ChannelRippleCast.Registration, ChannelRippleV4.Recipe, "Cultiway.SkillV4.ChannelRipple");
        AddBasis("v4.sea_skim", Material.Water, SeaSkimCast.Registration, SeaSkimV4.Recipe, "Cultiway.SkillV4.SeaSkim");
        AddBasis("v4.swim_slap", Material.Water, SwimSlapCast.Registration, SwimSlapV4.Recipe, "Cultiway.SkillV4.SwimSlap");
        AddBasis("v4.foam_tide", Material.Water, FoamTideCast.Registration, FoamTideV4.Recipe, "Cultiway.SkillV4.FoamTide");
        AddBasis("v4.return_current", Material.Lightning, ReturnCurrentCast.Registration, ReturnCurrentV4.Recipe, "Cultiway.SkillV4.ReturnCurrent");
        AddBasis("v4.sand_spindle", Material.Earth, SandSpindleCast.Registration, SandSpindleV4.Recipe, "Cultiway.SkillV4.SandSpindle");
        AddBasis("v4.frost_awl", Material.Ice, FrostAwlCast.Registration, FrostAwlV4.Recipe, "Cultiway.SkillV4.FrostAwl");
        AddBasis("v4.ice_lance", Material.Ice, IceLanceCast.Registration, IceLanceV4.Recipe, "Cultiway.SkillV4.IceLance");
        AddBasis("v4.venom_dart", Material.Poison, VenomDartCast.Registration, VenomDartV4.Recipe, "Cultiway.SkillV4.VenomDart");
        AddBasis("v4.ember_sickle", Material.Fire, EmberSickleCast.Registration, EmberSickleV4.Recipe, "Cultiway.SkillV4.EmberSickle");
        AddBasis("v4.sand_meteor", Material.Earth, SandMeteorCast.Registration, SandMeteorV4.Recipe, "Cultiway.SkillV4.SandMeteor");
        AddBasis("v4.bent_volt", Material.Lightning, BentVoltCast.Registration, BentVoltV4.Recipe, "Cultiway.SkillV4.BentVolt");
        AddBasis("v4.loosen_wind", Material.Wind, LoosenWindCast.Registration, RecipientSpellV4.LoosenWind,
            "Cultiway.SkillV4.LoosenWind");
        AddBasis("v4.rolling_stone", Material.Earth, RollingStoneCast.Registration, RollingStoneV4.Recipe, "Cultiway.SkillV4.RollingStone");
        AddBasis("v4.rolling_cobble", Material.Earth, RollingCobbleCast.Registration, RollingCobbleV4.Recipe, "Cultiway.SkillV4.RollingCobble");
        AddBasis("v4.sand_jaws", Material.Earth, SandJawsCast.Registration, SandJawsV4.Recipe, "Cultiway.SkillV4.SandJaws");
        AddBasis("v4.ice_mallet", Material.Ice, IceMalletCast.Registration, IceMalletV4.Recipe, "Cultiway.SkillV4.IceMallet");
        AddBasis("v4.fissure_ridge", Material.Earth, FissureRidgeCast.Registration, FissureRidgeV4.Recipe, "Cultiway.SkillV4.FissureRidge");
        AddBasis("v4.crawling_bolt", Material.Lightning, CrawlingBoltCast.Registration, CrawlingBoltV4.Recipe, "Cultiway.SkillV4.CrawlingBolt");
        AddBasis("v4.brush_step", Material.Wind, BrushStepCast.Registration, RecipientSpellV4.BrushStep, "Cultiway.SkillV4.BrushStep");
        AddBasis("v4.clay_guard", Material.Earth, ClayGuardCast.Registration, ClayGuardV4.Recipe, "Cultiway.SkillV4.ClayGuard");
        AddBasis("v4.spirit_guard", Material.Yang, SpiritGuardCast.Registration, SpiritGuardV4.Recipe, "Cultiway.SkillV4.SpiritGuard");
        AddBasis("v4.iron_hammer", Material.Metal, IronHammerCast.Registration, IronHammerV4.Recipe, "Cultiway.SkillV4.IronHammer");
        AddBasis("v4.rock_palm", Material.Earth, RockPalmCast.Registration, RockPalmV4.Recipe, "Cultiway.SkillV4.RockPalm");
        AddBasis("v4.thunder_palm", Material.Lightning, ThunderPalmCast.Registration, ThunderPalmV4.Recipe, "Cultiway.SkillV4.ThunderPalm");
        AddBasis("v4.updraft", Material.Wind, UpdraftCast.Registration, UpdraftV4.Recipe, "Cultiway.SkillV4.Updraft");
        AddBasis("v4.downdraft", Material.Wind, DowndraftCast.Registration, DowndraftV4.Recipe, "Cultiway.SkillV4.Downdraft");
        AddBasis("v4.thunder_knock", Material.Lightning, ThunderKnockCast.Registration, ThunderKnockV4.Recipe, "Cultiway.SkillV4.ThunderKnock");
        AddBasis("v4.flame_elbow", Material.Fire, FlameElbowCast.Registration, FlameElbowV4.Recipe, "Cultiway.SkillV4.FlameElbow");
        AddBasis("v4.fray_ward", Material.Chaos, FrayWardCast.Registration, RecipientSpellV4.FrayWard, "Cultiway.SkillV4.FrayWard");
        AddBasis("v4.frost_fan", Material.Ice, FrostFanCast.Registration, FrostFanV4.Recipe, "Cultiway.SkillV4.FrostFan");
        AddBasis("v4.loose_bough", Material.Wood, LooseBoughCast.Registration, RecipientSpellV4.LooseBough, "Cultiway.SkillV4.LooseBough");
        AddBasis("v4.shatter_frost", Material.Ice, ShatterFrostCast.Registration, ShatterFrostV4.Recipe, "Cultiway.SkillV4.ShatterFrost");
        AddBasis("v4.prism_burst", Material.Yang, PrismBurstCast.Registration, PrismBurstV4.Recipe, "Cultiway.SkillV4.PrismBurst");
        AddBasis("v4.bouncing_seed", Material.Wood, BouncingSeedCast.Registration, BouncingSeedV4.Recipe, "Cultiway.SkillV4.BouncingSeed");
        AddBasis("v4.rebuff_tide", Material.Water, RebuffTideCast.Registration, RebuffTideV4.Recipe, "Cultiway.SkillV4.RebuffTide");
        AddBasis("v4.wake_spark", Material.Lightning, WakeSparkCast.Registration, RecipientSpellV4.WakeSpark, "Cultiway.SkillV4.WakeSpark");
        AddBasis("v4.roof_pebble", Material.Earth, RoofPebbleCast.Registration, RoofPebbleV4.Recipe, "Cultiway.SkillV4.RoofPebble");
        AddBasis("v4.wind_retreat", Material.Wind, WindRetreatCast.Registration, GroundStepV4.Retreat, "Cultiway.SkillV4.WindRetreat");
        AddBasis("v4.side_shade_step", Material.Yin, SideShadeStepCast.Registration, GroundStepV4.Shade, "Cultiway.SkillV4.SideShadeStep");
        AddBasis("v4.wind_step", Material.Wind, WindStepCast.Registration, GroundStepV4.Wind, "Cultiway.SkillV4.WindStep");
        AddBasis("v4.stone_hop", Material.Earth, StoneHopCast.Registration, FootJumpV4.Stone, "Cultiway.SkillV4.StoneHop");
        AddBasis("v4.thunder_stomp", Material.Lightning, ThunderStompCast.Registration, FootJumpV4.Thunder, "Cultiway.SkillV4.ThunderStomp");
        AddBasis("v4.cross_fall", Material.Water, CrossFallCast.Registration, CrossFallV4.Recipe, "Cultiway.SkillV4.CrossFall");
        AddBasis("v4.geyser_lift", Material.Water, GeyserLiftCast.Registration, GeyserLiftV4.Recipe, "Cultiway.SkillV4.GeyserLift");
        AddBasis("v4.feather_brake", Material.Wind, FeatherBrakeCast.Registration, FeatherBrakeV4.Recipe, "Cultiway.SkillV4.FeatherBrake");
        AddBasis("v4.back_blade", Material.Metal, BackBladeCast.Registration, BackBladeV4.Recipe, "Cultiway.SkillV4.BackBlade");
        AddBasis("v4.cross_blades", Material.Metal, CrossBladesCast.Registration, CrossBladesV4.Recipe, "Cultiway.SkillV4.CrossBlades");
        AddBasis("v4.inward_crystal", Material.Chaos, InwardCrystalCast.Registration, InwardCrystalV4.Recipe, "Cultiway.SkillV4.InwardCrystal");
        AddBasis("v4.forked_flame", Material.Fire, ForkedFlameCast.Registration, ForkedFlameV4.Recipe, "Cultiway.SkillV4.ForkedFlame");
        AddBasis("v4.twin_leaf", Material.Wood, TwinLeafCast.Registration, TwinLeafV4.Recipe, "Cultiway.SkillV4.TwinLeaf");
        AddBasis("v4.stone_wall", Material.Earth, StoneWallCast.Registration, StoneWallV4.Recipe, "Cultiway.SkillV4.StoneWall");
        AddBasis("v4.lightning_link", Material.Lightning, LightningLinkCast.Registration, LightningLinkV4.Recipe, "Cultiway.SkillV4.LightningLink");
        AddBasis("v4.shadow_siphon", Material.Yin, ShadowSiphonCast.Registration, ShadowSiphonV4.Recipe, "Cultiway.SkillV4.ShadowSiphon");
        AddBasis("v4.flame_breath", Material.Fire, FlameBreathCast.Registration, FlameBreathV4.Recipe, "Cultiway.SkillV4.FlameBreath");
        AddBasis("v4.shadow_shears", Material.Yin, ShadowShearsCast.Registration, ShadowShearsV4.Recipe, "Cultiway.SkillV4.ShadowShears");
        AddBasis("v4.void_step", Material.Space, VoidStepCast.Registration, GroundStepV4.Void, "Cultiway.SkillV4.VoidStep");
        AddBasis("v4.metal_sweep", Material.Metal, MetalSweepCast.Registration, MetalSweepV4.Recipe, "Cultiway.SkillV4.MetalSweep");
        AddBasis("v4.thorn_pierce", Material.Wood, ThornPierceCast.Registration, ThornPierceV4.Recipe, "Cultiway.SkillV4.ThornPierce");
        AddBasis("v4.rising_prism", Material.Ice, RisingPrismCast.Registration, RisingPrismV4.Recipe, "Cultiway.SkillV4.RisingPrism");
        AddBasis("v4.sky_spear", Material.Wind, SkySpearCast.Registration, SkySpearV4.Recipe, "Cultiway.SkillV4.SkySpear");
        AddBasis("v4.chaos_ring", Material.Chaos, ChaosRingCast.Registration, ChaosRingV4.Recipe, "Cultiway.SkillV4.ChaosRing");
        AddBasis("v4.flow_silver", Material.Metal, FlowSilverCast.Registration, FlowSilverV4.Recipe, "Cultiway.SkillV4.FlowSilver");
        AddBasis("v4.curved_twig", Material.Wood, CurvedTwigCast.Registration, CurvedTwigV4.Recipe, "Cultiway.SkillV4.CurvedTwig");
        AddBasis("v4.return_mirror", Material.Yang, ReturnMirrorCast.Registration, ReturnMirrorV4.Recipe.Copy(), "Cultiway.SkillV4.ReturnMirror");
        AddBasis("v4.fold_sail", Material.Wind, FoldSailCast.Registration, FoldSailV4.Recipe, "Cultiway.SkillV4.FoldSail");
        AddBasis("v4.vine_tether", Material.Wood, VineTetherCast.Registration, VineTetherV4.Recipe, "Cultiway.SkillV4.VineTether");
        AddBasis("v4.guide_branch", Material.Wood, GuideBranchCast.Registration, GuideBranchV4.Recipe, "Cultiway.SkillV4.GuideBranch");
        AddBasis("v4.grapple_step", Material.Metal, GrappleStepCast.Registration, GroundStepV4.Grapple, "Cultiway.SkillV4.GrappleStep");
        AddBasis("v4.fish_leap", Material.Water, FishLeapCast.Registration, FishLeapV4.Recipe, "Cultiway.SkillV4.FishLeap");
        AddBasis("v4.orbit_plate", Material.Metal, OrbitPlateCast.Registration, OrbitPlateV4.Recipe, "Cultiway.SkillV4.OrbitPlate");
        AddBasis("v4.ricochet_needle", Material.Metal, RicochetNeedleCast.Registration, RicochetNeedleV4.Recipe, "Cultiway.SkillV4.RicochetNeedle");
        AddBasis("v4.returning_disc", Material.Metal, ReturningDiscCast.Registration, ReturningDiscV4.Recipe, "Cultiway.SkillV4.ReturningDisc");
        AddBasis("v4.wing_sweep", Material.Wind, WingSweepCast.Registration, WingSweepV4.Recipe, "Cultiway.SkillV4.WingSweep");
        AddBasis("v4.sweep_ray", Material.Yang, SweepRayCast.Registration, SweepRayV4.Recipe, "Cultiway.SkillV4.SweepRay");
        AddBasis("v4.metal_needles", Material.Metal, MetalNeedlesCast.Registration, MetalNeedlesV4.Recipe, "Cultiway.SkillV4.MetalNeedles");
        AddBasis("v4.tile_scatter", Material.Earth, TileScatterCast.Registration, TileScatterV4.Recipe, "Cultiway.SkillV4.TileScatter");
        AddBasis("v4.split_frost", Material.Ice, SplitFrostCast.Registration, SplittingProjectileV4.Frost, "Cultiway.SkillV4.SplitFrost");
        AddBasis("v4.chaos_splinters", Material.Chaos, ChaosSplintersCast.Registration, SplittingProjectileV4.Chaos, "Cultiway.SkillV4.ChaosSplinters");
        AddBasis("v4.water_orb", Material.Water, WaterOrbCast.Registration, WaterOrbV4.Recipe, "Cultiway.SkillV4.WaterOrb");
        AddBasis("v4.venom_mist", Material.Poison, VenomMistCast.Registration, VenomMistV4.Recipe, "Cultiway.SkillV4.VenomMist");
        AddBasis("v4.ice_screen", Material.Ice, IceScreenCast.Registration, IceScreenV4.Recipe, "Cultiway.SkillV4.IceScreen");
        AddBasis("v4.spring_heal", Material.Wood, SpringHealCast.Registration, SpringHealV4.Recipe, "Cultiway.SkillV4.SpringHeal");
        AddBasis("v4.wave_stride", Material.Water, WaveStrideCast.Registration, WaveStrideV4.Recipe, "Cultiway.SkillV4.WaveStride");
        AddBasis("v4.flame_ring", Material.Fire, FlameRingCast.Registration, FlameRingV4.Recipe, "Cultiway.SkillV4.FlameRing");
        AddBasis("v4.fire_pillar", Material.Fire, FirePillarCast.Registration, FirePillarV4.Recipe, "Cultiway.SkillV4.FirePillar");
        AddBasis("v4.dune_fan", Material.Earth, DuneFanCast.Registration, DuneFanV4.Recipe, "Cultiway.SkillV4.DuneFan");
        AddBasis("v4.copper_hook", Material.Metal, CopperHookCast.Registration, CopperHookV4.Recipe, "Cultiway.SkillV4.CopperHook");
        AddBasis("v4.ember_star", Material.Fire, EmberStarSkills.Registration, EmberStarV4.Recipe, "Cultiway.SkillV4.EmberStar");
        AddBasis("v4.dawn_line", Material.Yang, DawnLineCast.Registration, DawnLineV4.Recipe, "Cultiway.SkillV4.DawnLine");
        AddBasis("v4.gleam_mend", Material.Yang, GleamMendCast.Registration, GleamMendV4.Recipe, "Cultiway.SkillV4.GleamMend");
        AddBasis("v4.verdant_balm", Material.Wood, VerdantBalmCast.Registration, VerdantBalmV4.Recipe, "Cultiway.SkillV4.VerdantBalm");
        AddBasis("v4.hopping_coal", Material.Fire, HoppingCoalCast.Registration, HoppingCoalV4.Recipe, "Cultiway.SkillV4.HoppingCoal");
        AddBasis("v4.water_press", Material.Water, WaterPressCast.Registration, WaterPressV4.Recipe, "Cultiway.SkillV4.WaterPress");
        AddBasis("v4.wall_spark", Material.Lightning, WallSparkCast.Registration, WallSparkV4.Recipe, "Cultiway.SkillV4.WallSpark");
        LightningSpec thunder = LightningSkills.Basic;
        AddBasis("v4.lightning", Material.Lightning, new BasicSpellDefinition(thunder.Id, thunder.Label, "artifact_atoms/thunder_pattern",
            thunder.Cost, thunder.Range, thunder.Radius, (_, _) => null, ActiveAbilityTargetMode.ObjectOrPoint)
            { Relation = SkillUseTargetRelation.Hostile },
            LightningV4.Recipe, "Cultiway.SkillV4.Lightning");
    }

    /// <summary>直接从身体推出、伤害由首次接触确认的点地攻击，排除身法、造物和持续维持。</summary>
    internal static bool BodyAttack(SpellRecipe recipe)
    {
        if (recipe?.Shape is not (IWorldSpellBody and IWorldSpellLaunch) || recipe.Shape is ISpellTravel ||
            recipe.SelfTarget || recipe.HasEffectPayment) return false;
        foreach (var rule in recipe.Effects)
            if (rule.ConfirmsDirectHit && rule.Repeat == SpellRepeat.OncePerTarget) return true;
        return false;
    }

    /// <summary>沿用原术的名字、选择条件和正常支付资料，执行时传入四代配方。</summary>
    private static void AddBasis(string id, string material, BasicSpellDefinition original, SpellRecipe recipe, string label)
    {
        PrepareBase(id,original,recipe,material);
        recipe.DirectStrike = SpellActorActions.IsDirectStrike(recipe);
        // 点地投射仍可手动瞄准，具有实际伤害的攻击法体也可由战斗选招。
        bool damagingFlight = original.Role == BasicSpellRole.Attack && original.TargetMode == ActiveAbilityTargetMode.Point &&
            AllowsSlots(original) && !original.PayOnEffect && !recipe.NeedsMotion && !recipe.SingleActivation &&
            recipe.Shape is IWorldSpellLaunch and not (IWorldSpellBody or IWorldSpellResolvedAim) &&
            recipe.Trajectory != (TrajectoryRule)SpellTrajectories.Still &&
            (RecipeComposer.AvailableEvents(recipe) & SpellEventKind.Damage) != 0;
        if (recipe.DirectStrike || damagingFlight || BodyAttack(recipe)) original.Channel |= ActiveAbilityChannel.Combat;
        BasicSpellDefinition definition = WithRecipe(id, original, RecipeComposer.Compose(recipe), label, allowAutonomous: true);
        bases.Add(id, (definition, recipe));

    }

    /// <summary>自带施放入口与共用入口都在编谱之前取得原术的材质、出手与画稿。</summary>
    private static void PrepareBase(string id,BasicSpellDefinition definition,SpellRecipe recipe,string material)
    {
        SpellMaterialEffects.Assign(recipe,material);
        SetPayment(definition,recipe);
        recipe.ActorAction=SpellActorActions.Resolve(id,recipe);
        SchoolGestures.Bind(id,recipe);
    }

    private static void SetPayment(BasicSpellDefinition definition, SpellRecipe recipe)
    {
        // 一次登记，预览、正式出手、阵位分敌和接续均在排位后投地。离地运动与落地判定仍由法体负责。
        recipe.GroundAim = recipe.Shape is IWorldSpellGroundBurst or GroundAreaV4.AreaShape;
        foreach (var rule in recipe.ContactEvents)
            if (rule.Apply == WorldSpellEffects.TouchGroundAtEnd && recipe.Shape is not IWorldSpellBody)
                recipe.GroundAim = true;
        recipe.NativeCount = recipe.Count;
        recipe.Extent = recipe.Shape is PlacedArt ? SpellExtent.Surface :
            recipe.WornProtection || recipe.Contact.Barrier > 0f ? SpellExtent.Guard :
            recipe.Shape is GroundAreaV4.AreaShape ? SpellExtent.Surface :
            recipe.Shape is IWorldSpellBody || recipe.NeedsMotion ? SpellExtent.Strike :
            definition.PayOnEffect || recipe.SingleActivation || definition.TargetMode == ActiveAbilityTargetMode.Self ||
            definition.TargetMode == ActiveAbilityTargetMode.Object && recipe.Trajectory == (TrajectoryRule)SpellTrajectories.Still
                ? SpellExtent.Attached : SpellExtent.Body;
        recipe.Range = definition.Range;
        recipe.Radius = definition.Radius;
        // 选点关系和实际作用对象可能不同，优先采用法体声明的受体关系。
        recipe.Relation ??= definition.Relation;
        recipe.SelfTarget = definition.TargetMode == ActiveAbilityTargetMode.Self;
        recipe.UpfrontCost = definition.PayOnEffect ? 0f : definition.Cost;
        recipe.EffectCost = definition.PayOnEffect ? definition.Cost : 0f;
        recipe.HasEffectPayment = definition.PayOnEffect;
        WorldInfluence.Bind(recipe);
        if (definition.PayOnEffect) recipe.SingleActivation = true;
    }

    /// <summary>沿用主术的目标、支付和行动规则，组合术使用自己的消耗与实际编排。</summary>
    private static BasicSpellDefinition WithRecipe(string id, BasicSpellDefinition original, SpellRecipe recipe, string label,
        bool allowAutonomous = false, float? cost = null, string basisId = null, string follow = null) =>
        new(id, label, original.Icon, cost ?? original.Cost, recipe.Shape is BeatShape || recipe.Companions != null ? recipe.Range : original.Range,
            basisId == null || recipe.Count == 1 ? original.Radius : 0f,
            (input, aim) => WorldSpellCast.Create(id, recipe, input.Source, aim, input.Target,
                powerLevel: input.PowerLevel, scopeAbility: basisId, scopeFollow: follow,
                arrangementRange: recipe.Shape is BeatShape ? recipe.Range : original.Range), original.TargetMode)
        {
            Channel = original.Channel,
            Mobility = original.Mobility,
            Relation = original.Relation,
            Ready = SpellStation.Mobile(recipe.Source?.Kind)
                ? actor => (original.Ready?.Invoke(actor) ?? true) && SpellStation.Available(actor, recipe.Source.Kind)
                : recipe.Source?.Kind == SpellSourceKind.Artifact
                ? actor => (original.Ready?.Invoke(actor) ?? true) && SpellSourceRuntime.CanBorrow(actor)
                : original.Ready,
            MinimumTargetLift = original.MinimumTargetLift,
            PrepareTarget = original.PrepareTarget,
            PrepareWithAim = original.PrepareWithAim,
            AimRule = recipe.Arrangement?.Mode == SpellArrangementMode.Route
                ? (actor, target) => CanPlanRoute(actor, target, recipe, basisId) : original.AimRule,
            AlsoCheckDefaultAim = recipe.Arrangement?.Mode == SpellArrangementMode.Route || original.AlsoCheckDefaultAim,
            Outlet = recipe.Source?.Kind != SpellSourceKind.Borrow ? null :
                (actor, target) => SpellSourceRuntime.CanDrawFrom(recipe, target.Position, SpellFieldIndex.Main,
                    new SpellFieldIndex.Search(actor, target.AttackKingdom, target.WorldScope, basisId ?? id, follow)),
            PayOnEffect = original.PayOnEffect,
            PermissionId = basisId,
            Role = original.Role,
            AdvancedCombat = !allowAutonomous || original.AdvancedCombat,
            AiWeight = original.AiWeight,
        };
}
