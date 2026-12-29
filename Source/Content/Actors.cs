using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Content.Extensions;
using Cultiway.Content.Semantics;
using Cultiway.Core;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using NeoModLoader.General;
using NeoModLoader.General.Game.extensions;
using strings;
using UnityEngine;

namespace Cultiway.Content;

[Dependency(typeof(ActorJobs), typeof(Architectures), typeof(KingdomAssets), typeof(ActorTraits), typeof(ItemShapes),
    typeof(CultivationSemantics))]
public partial class Actors : ExtendLibrary<ActorAsset, Actors>
{
    /// <summary>
    ///     原本登记植物生物的群系及其原有生成开关；配置先于内容加载时保持为空。
    /// </summary>
    private static (BiomeAsset Biome, bool SpawnUnitsAuto)[] plantSpawnBiomes = [];

    /// <summary>
    ///     在自定义群系创建前记录原有名单；内容库会先统一创建，再逐个初始化。
    /// </summary>
    public Actors()
    {
        plantSpawnBiomes = AssetManager.biome_library.list
            .Select(biome => (biome, biome.pot_spawn_units_auto)).ToArray();
    }

    protected override bool AutoRegisterAssets() => true;
    class CommonCreatureSetupAttribute : Attribute
    {
        
    }
    [CloneSource("$mob$")] public static ActorAsset Plant { get; private set; }
    /// <summary>由火车头与有序车厢组成的机械载具。</summary>
    public static ActorAsset Train { get; private set; }
    /// <summary>沿固定商路往返的陆路马车。</summary>
    [CloneSource("$basic_unit$")]
    public static ActorAsset Wagon { get; private set; }
    protected override void OnInit()
    {
        SetupPlant();
        SetupTrain();
        SetupWagon();
        SetupCarrier();
        SetupEasternHuman();
        SetupGui();
        SetupMing();
        SetupConstraintSpirit();
        SetupFantasyCreatures();
        SetupYuanyingSoul();
        SetupBodilessYuanshen();
        ConfigureSourceSemantics();
    }

    protected override void GlobalPostInit()
    {
        LoadSkinsFor(SA.orc);
        LoadSkinsFor(SA.elf);
        LoadSkinsFor(SA.dwarf);
        LoadSkinsFor(SA.human);

        // 四个原版种族修炼魔法与骑士（不修仙）：有灵根者走魔法，无灵根的士兵可觉醒为骑士
        ConfigureMagicOnlyRace(SA.human);
        ConfigureMagicOnlyRace(SA.elf);
        ConfigureMagicOnlyRace(SA.dwarf);
        ConfigureMagicOnlyRace(SA.orc);
    }

    private void ConfigureMagicOnlyRace(string id)
    {
        var asset = Get(id);
        if (asset == null) return;
        var ids = asset.GetExtend<ActorAssetExtend>().available_cultisys_ids;
        ids.Clear();
        ids.Add(nameof(Cultisyses.Magic));
        ids.Add(nameof(Cultisyses.Knight)); // 骑士：无灵根的士兵可觉醒
    }
    private void LoadSkinsFor(string id)
    {
        var asset = Get(id);
        if (asset == null) return;

        var path = $"{ModClass.I.GetDeclaration().FolderPath}/GameResources/actors/species/civs/{asset.id}";
        if (!Directory.Exists(path)) return;
        var addition_male_skins = Directory.GetDirectories($"{ModClass.I.GetDeclaration().FolderPath}/GameResources/actors/species/civs/{asset.id}")
            .Select(x => new DirectoryInfo(x).Name)
            .Where(x => x.ToLower().StartsWith("male"))
            .ToArray();
        var addition_female_skins = Directory.GetDirectories($"{ModClass.I.GetDeclaration().FolderPath}/GameResources/actors/species/civs/{asset.id}")
            .Select(x => new DirectoryInfo(x).Name)
            .Where(x => x.ToLower().StartsWith("female"))
            .ToArray();
        var addition_warrior_skins = Directory.GetDirectories($"{ModClass.I.GetDeclaration().FolderPath}/GameResources/actors/species/civs/{asset.id}")
            .Select(x => new DirectoryInfo(x).Name)
            .Where(x => x.ToLower().StartsWith("warrior"))
            .ToArray();
        asset.skin_citizen_male = addition_male_skins.Concat(asset.skin_citizen_male).ToArray();
        asset.skin_citizen_female = addition_female_skins.Concat(asset.skin_citizen_female).ToArray();
        asset.skin_warrior = addition_warrior_skins.Concat(asset.skin_warrior).ToArray();

        if (!asset.isTemplateAsset()) AssetManager.actor_library.loadTexturesAndSprites(asset);
    }

    protected override void ActionAfterCreation(PropertyInfo prop, ActorAsset asset)
    {
        if (prop.GetCustomAttribute<CommonCreatureSetupAttribute>() != null)
        {
            asset.name_locale = asset.id;
            asset.texture_id = asset.id.Replace(".", "/");
            asset.has_advanced_textures = false;
            asset.has_baby_form = false;
            asset.can_turn_into_zombie = false;
            asset.need_colored_sprite = false;
            asset.name_template_sets = [S_NameSet.default_set];
            // 这边设置默认数值, 自己看着调
            asset.Stats(S.health, 100)
                .Stats(S.speed, 20)
                .Stats(S.stamina, 50);
            if (!asset.default_animal && !asset.civ)
            {
                asset.unit_other = true;
            }

            asset.use_phenotypes = false;
        }
    }

    private void SetupPlant()
    {
        Plant.can_turn_into_mush = false;
        Plant.can_turn_into_zombie = false;
        Plant.can_turn_into_ice_one = false;
        Plant.can_turn_into_tumor = false;
        Plant.can_turn_into_demon_in_age_of_chaos = false;
        Plant.run_to_water_when_on_fire = false;
        Plant.inspect_children = false;
        Plant.source_meat = false;
        Plant.color_hex = "#00FF00";
        Plant.base_stats[S.lifespan] = 1000;
        Plant.base_stats[S.speed] = -999999;
        Plant.base_stats._tags?.Remove(S_Tag.needs_food);
        Plant.job = [ActorJobs.PlantXianCultivator.id];
        Plant.actor_size = ActorSize.S0_Bug;
        Plant.shadow_texture = "unitShadow_2";
        Plant.max_random_amount = 1000;
        Plant.name_locale = Plant.id;
        Plant.name_template_sets = [S_NameSet.default_set];
        Plant.texture_id = "plant";
        Plant.default_animal = false;
        Plant.civ = false;
        Plant.unit_other = true;
        Plant.has_advanced_textures = false;
        Plant.animation_idle = "walk_0,walk_1,walk_2".Split(',');
        Plant.animation_walk = "walk_0,walk_1,walk_2".Split(',');
        Plant.animation_swim = "walk_0,walk_1,walk_2".Split(',');

        Plant.kingdom_id_wild = SK.nature;

        Plant.GetExtend<ActorAssetExtend>().must_have_element_root = true;
        Plant.AddDropItemShapes(
            ItemShapes.Herb,
            ItemShapes.Flower,
            ItemShapes.Fruit,
            ItemShapes.Lotus,
            ItemShapes.Mushroom,
            ItemShapes.Root,
            ItemShapes.Vine,
            ItemShapes.Wood,
            ItemShapes.Bamboo);
        t = Plant;
        AddPhenotype("skin_light", "default_color");
        AddPhenotype("skin_dark", "default_color");
        AddPhenotype("skin_mixed", "default_color");

        RefreshPlantNaturalSpawn();
    }

    /// <summary>
    ///     仅更新原有群系的植物生物候选，保留其他生物和植被设置。
    /// </summary>
    public static void RefreshPlantNaturalSpawn()
    {
        foreach (var (biome, spawnUnitsAuto) in plantSpawnBiomes)
            if (GeneralSettings.LimitPlantNaturalSpawn)
            {
                biome.pot_units_spawn?.RemoveAll(id => id == Plant.id);
                // 原版会直接随机索引名单；原本没有生物的群系要恢复为不自动生成。
                biome.pot_spawn_units_auto = spawnUnitsAuto;
            }
            else if (biome.pot_units_spawn == null || !biome.pot_units_spawn.Contains(Plant.id))
            {
                biome.addUnit(Plant.id);
            }
    }

    private void SetupTrain()
    {
        Train.kingdom_id_wild = SK.nature;
        Train.skip_save = false;
        Train.avatar_prefab = "p_train";
        Train.name_locale = "Cultiway.Railways.Train";
        Train.icon = "iconBoat";
        Train.special = true;
        Train.count_as_unit = false;
        Train.has_ai_system = false;
        Train.split_ai_update = false;
        Train.skip_fight_logic = true;
        Train.ignore_generic_render = true;
        Train.has_sprite_renderer = false;
        Train.can_be_killed_by_stuff = true;
        Train.can_be_hurt_by_powers = true;
        Train.can_be_moved_by_powers = false;
        Train.can_be_inspected = true;
        Train.can_flip = false;
        Train.shadow = false;
        Train.update_z = false;
        Train.ignore_blocks = false;
        Train.die_on_blocks = false;
        Train.move_from_block = false;
        Train.disable_jump_animation = true;
        Train.show_task_icon = false;
        Train.show_controllable_tip = false;
        Train.allowed_status_tiers = StatusTier.None;
        Train.base_stats[S.health] = 500f;
        Train.base_stats[S.speed] = 30f;
        Train.base_stats[S.scale] = 0.3f;
        Train.base_stats[S.size] = 8f;
        Train.base_stats["mass_2"] = 2000f;
        // 原版读档会询问主体贴图，列车的贴图来自自己的车头资源。
        Train.get_override_sprite = _ => SpriteTextureLoader.getSprite("actors/train/head/right/1");
    }

    protected override void PostInit(ActorAsset asset)
    {
        if (asset.avatar_prefab != string.Empty) asset.has_avatar_prefab = true;
        if (asset.get_override_sprite != null) asset.has_override_sprite = true;
        if (asset.get_override_avatar_frames != null) asset.has_override_avatar_frames = true;
        if (!string.IsNullOrEmpty(asset.architecture_id))
            asset.architecture_asset = AssetManager.architecture_library.get(asset.architecture_id);
        if (asset.spell_ids?.Count > 0)
        {
            asset.spells = new();
            asset.spells.mergeWith(asset.spell_ids);
        }
        if (asset.is_boat) AssetManager.actor_library.list_only_boat_assets.Add(asset);
        if (asset.color_hex != null) asset.color = new Color32?(Toolbox.makeColor(asset.color_hex));
        if (asset.check_flip == null) asset.check_flip = (_, _) => true;
        if (!asset.isTemplateAsset()) AssetManager.actor_library.loadTexturesAndSprites(asset);
        if (asset.shadow) asset.texture_asset?.loadShadow();
        // if (!asset.is_boat) asset.generateFmodPaths(asset.id);
        
        if (asset.action_dead_animation != null)
        {
            asset.special_dead_animation = true;
        }
        if (!string.IsNullOrEmpty(asset.base_asset_id))
        {
            asset.units = Get(asset.base_asset_id).units;
        }
        if (asset.is_humanoid && !asset.unit_zombie)
        {
            ((ActorAssetLibrary)cached_library)._humanoids_amount++;
        }
    }
}
