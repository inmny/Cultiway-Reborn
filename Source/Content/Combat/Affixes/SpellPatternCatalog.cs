using System;
using System.Collections.Generic;
using System.IO;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.BasicSpells.EmberStar;
using Cultiway.Content.Combat.BasicSpells.Fireball;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Cultiway.Content.Combat.Affixes;

/// <summary>读取配方，按基础术支持的范围校验，并登记实际施放的入口。</summary>
internal static class SpellPatternCatalog
{
    internal const string Rain = "fireball.rain", WindStep = "basic.wind_step";
    private static readonly Dictionary<string, SpellPattern> Recipes = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Carrier> Carriers = new(StringComparer.Ordinal)
    {
        [Rain] = new(24f, 4.8f, "element_root/fire", "#ed7549", scale: true, power: true, groundContact: true),
        [StoneSkinCast.AbilityId] = new(StoneSkinCast.TransferRange, StoneSkinCast.Cost, "element_root/earth", "#d0ae78",
            power: true, once: true, release: 0f, effect: StoneSkinCast.GatherTime,
            groundContact: true, standalonePattern: StoneSkinCast.Affixes),
        [DistrictSpellCast.Fireball] = new(48f, 12f, "element_root/fire", "#ff8a37", scale: true, power: true,
            radius: 2f, groundContact: true, district: true),
        [DistrictSpellCast.Lightning] = new(42f, 13f, "artifact_atoms/thunder_pattern", "#b4c5ff",
            scale: true, power: true, once: true, radius: 2.25f, groundContact: true, district: true, aimAtEnemies: true),
        [CopperHookCast.AbilityId] = new(34f, 9f, "element_root/iron", "#d78f49", once: true, district: true),
        [FirePillarCast.AbilityId] = new(46f, 9f, "element_root/fire", "#ff8138",
            scale: true, power: true, effect: FirePillarCast.WarningTime + FirePillarCast.RiseTime,
            radius: FirePillarCast.Radius, district: true),
        [DuneFanCast.AbilityId] = new(38f, 39f, "element_root/earth", "#e2b47a",
            scale: true, power: true, once: true, radius: 26f, district: true),
        [FlameRingCast.AbilityId] = new(38f, 42f, "element_root/fire", "#ff8748",
            scale: true, power: true, once: true, radius: 25f, district: true),
        [DistrictWaterCast.Water] = new(42f, 12f, "element_root/water", "#66c8cb", scale: true,
            radius: 7f, district: true),
        [DistrictWaterCast.Freeze] = new(42f, 8f, "skill_modifiers/freeze", "#b9efff", scale: true,
            radius: 3.35f, district: true),
        [DistrictWaterCast.Thaw] = new(42f, 8f, "element_root/pos", "#88d3cb", scale: true,
            radius: 3.35f, district: true),
    };

    static SpellPatternCatalog()
    {
        foreach (BasicSpellDefinition spell in BasicSpellCatalog.Entries.Values)
        {
            if (spell.Pattern != null) AddCarrier(spell);
        }
        AddCarrier(StoneWallCast.SeriesRegistration);
        AddCarrier(LobStoneCast.PatternRegistration);
        AddCarrier(EmberStarSkills.PatternRegistration);
    }

    /// <summary>从原术的资料和词条声明建立该术的编排入口。</summary>
    private static void AddCarrier(BasicSpellDefinition spell)
    {
        var pattern = spell.Pattern;
        Carriers.Add(spell.Id, new Carrier(spell.Range, spell.Cost, spell.Icon, pattern.Color, pattern.Scale,
            pattern.Power, pattern.Once, pattern.Jump, release: pattern.Release, effect: pattern.Effect, radius: spell.Radius,
            groundContact: pattern.GroundContact, distinctTiles: pattern.DistinctTiles, definition: spell));
    }

    internal static IEnumerable<SpellPattern> All => Recipes.Values;

    /// <summary>加载自带配方，也允许创法和验证在会话中登记同样的资料。</summary>
    internal static void Load()
    {
        string directory = Path.Combine(ModClass.I.GetDeclaration().FolderPath, "Content");
        var settings = new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error };
        settings.Converters.Add(new StringEnumConverter { AllowIntegerValues = false });
        LoadFile(Path.Combine(directory, "SpellPatterns.json"), settings);
        string batches = Path.Combine(directory, "SpellPatternBatches");
        if (Directory.Exists(batches))
        {
            string[] batchFiles = Directory.GetFiles(batches, "*.json");
            Array.Sort(batchFiles, StringComparer.Ordinal);
            foreach (string path in batchFiles) LoadFile(path, settings);
        }
        LoadSeries(Path.Combine(directory, "SpellSeries"), settings);
    }

    /// <summary>每招的系列按独立文件制作。先登记后续，再登记引用它的组合。</summary>
    private static void LoadSeries(string directory, JsonSerializerSettings settings)
    {
        if (!Directory.Exists(directory)) return;
        string[] files = Directory.GetFiles(directory, "*.json");
        Array.Sort(files, StringComparer.Ordinal);
        var serializer = JsonSerializer.Create(settings);
        var pending = new List<SpellPattern>();
        foreach (string path in files)
        {
            try
            {
                JObject series = JObject.Parse(File.ReadAllText(path));
                var recipes = new List<SpellPattern>();
                foreach (JToken support in series["support"] as JArray ?? new JArray())
                    recipes.Add(support.ToObject<SpellPattern>(serializer));
                foreach (JToken branch in series["branches"] as JArray ?? new JArray())
                    if (branch is JObject item && item["recipe"] is { } recipe)
                        recipes.Add(recipe.ToObject<SpellPattern>(serializer));
                pending.AddRange(recipes);
            }
            catch (Exception error) when (error is IOException or JsonException)
            {
                UnityEngine.Debug.LogWarning($"Cultiway 读取法术系列「{Path.GetFileName(path)}」失败：{error.Message}");
            }
        }

        while (pending.Count > 0)
        {
            bool added = false;
            for (int index = 0; index < pending.Count;)
            {
                SpellPattern recipe = pending[index];
                if (recipe?.Triggers != null &&
                    Array.Exists(recipe.Triggers, trigger => trigger?.Recipe is { } id && !Recipes.ContainsKey(id)))
                {
                    index++;
                    continue;
                }
                pending.RemoveAt(index);
                if (TryRegister(recipe, out string error)) added = true;
                else UnityEngine.Debug.LogWarning($"Cultiway 法术系列配方「{recipe?.Id}」：{error}");
            }
            if (added) continue;
            foreach (SpellPattern recipe in pending)
                UnityEngine.Debug.LogWarning($"Cultiway 法术系列配方「{recipe?.Id}」找不到已登记的后续。");
            break;
        }
    }

    /// <summary>正式配方先登记引用到的后招，再登记同一文件内的前招。</summary>
    private static void LoadFile(string path, JsonSerializerSettings settings)
    {
        SpellPattern[] recipes;
        try { recipes = JsonConvert.DeserializeObject<SpellPattern[]>(File.ReadAllText(path), settings) ?? []; }
        catch (Exception error) when (error is IOException or JsonException)
        {
            UnityEngine.Debug.LogWarning($"Cultiway 读取法术词条配方「{Path.GetFileName(path)}」失败：{error.Message}");
            return;
        }
        foreach (SpellPattern recipe in recipes)
            if (!TryRegister(recipe, out string error))
                UnityEngine.Debug.LogWarning($"Cultiway 法术词条「{recipe?.Id}」：{error}");
    }

    /// <summary>按基础术真实提供的能力检查配方，相同编号只登记一次。</summary>
    internal static bool TryRegister(SpellPattern recipe, out string reason)
    {
        reason = Validate(recipe);
        if (reason != null) return false;
        if (Recipes.ContainsKey(recipe.Id))
        {
            reason = "已有同名编号。";
            return false;
        }

        SpellPattern copy = recipe.Copy();
        PixelWorldCast.Algorithms.Register(Key(copy.Id), input =>
            input.Options is SpellPatternPlan plan && ReferenceEquals(plan.Recipe, copy)
                ? (copy.Triggers is { Length: > 0 } ? new SpellChainCast(plan) : CreateCast(plan))
                : null);
        Recipes.Add(copy.Id, copy);
        return true;
    }

    internal static string Validate(SpellPattern recipe)
    {
        if (recipe?.HasValidParameters() != true) return "配方名称、数量、间距、时序或主位超出范围。";
        if (recipe.Spell == null || !Carriers.TryGetValue(recipe.Spell, out Carrier carrier))
            return "基础术尚未提供可编排的作用。";
        if (carrier.District != (recipe.Delivery == SpellPatternDelivery.District))
            return "这项基础术需要使用它对应的施放方式。";
        BasicSpellPattern pattern = carrier.Pattern;
        if (pattern != null && recipe.Count > pattern.MaxParts)
            return "这项基础术最多支持 " + pattern.MaxParts + " 个阵位。";
        if ((recipe.VisualScale > 1f || recipe.PrimaryVisualScale > 1f || recipe.VisualGrowth > 0f) &&
            pattern?.VisualScale != true && (!carrier.District || recipe.Spell is not
                (DistrictSpellCast.Fireball or DistrictSpellCast.Lightning or CopperHookCast.AbilityId or DuneFanCast.AbilityId or
                    FirePillarCast.AbilityId or FlameRingCast.AbilityId)))
            return "这项基础术没有能放大的特效形体。";
        if (recipe.VisualGrowth > 0f && pattern is { VisualGrowth: false })
            return "这项基础术的特效无法连续放大。";
        if (recipe.Spell == DistrictSpellCast.Fireball &&
            (recipe.VisualGrowth > 0f || recipe.VisualScale * recipe.PrimaryVisualScale > 3f))
            return "连续或超过三倍的巨相目前由炎柱和砂展承接。";
        if (!carrier.District &&
            (recipe.Origin != SpellPatternOrigin.Caster || recipe.Front != SpellPatternFront.None || recipe.Conduct))
            return "分途发端、地面前沿和水路词条用于能承接它们的城区形态。";
        if (carrier.District && DistrictSpellCast.Validate(recipe) is { } districtError) return districtError;
        bool skin = recipe.Spell == StoneSkinCast.AbilityId;
        bool seeks = recipe.Transfer || carrier.SelectsActors(recipe);
        if (recipe.Transfer && !skin && pattern?.CanTransfer == null ||
            recipe.Status != SpellPatternStatus.Keep && !skin)
            return "转施或延长护甲需要能施加护甲的基础术。";
        if (skin && !recipe.Transfer &&
            (recipe.Layout != SpellPatternLayout.Line || recipe.Count > 1 && recipe.Status != SpellPatternStatus.Extend))
            return "石肤对自己重复施放需要选延长护甲，多位置施放需要转施。";
        if (skin && !recipe.Transfer && recipe.Count > 1 &&
            (recipe.Order is not (SpellPatternOrder.Forward or SpellPatternOrder.Reverse) || recipe.Interval < .02f ||
             recipe.Overlap != SpellPatternOverlap.Independent ||
             recipe.Primary?.Length > 0 && recipe.PrimaryPower != 1f))
            return "自身续甲需要逐拍、各自结算，且每拍护甲强度相同。";
        if (recipe.AcrossSpacing.HasValue && recipe.Layout != SpellPatternLayout.Grid)
            return "横向独立间距用于格阵。";
        if (recipe.Rings != 1 && (recipe.Layout != SpellPatternLayout.Ring || recipe.Count < recipe.Rings * 3))
            return "多圈环阵每圈至少需要三个位置。";
        if (recipe.Layout == SpellPatternLayout.Ring && recipe.Rings == 1 &&
            recipe.Order is SpellPatternOrder.Inward or SpellPatternOrder.Outward)
            return "向内或向外逐圈发动需要至少两圈。";
        if (!carrier.Scale && (recipe.Scale != 1f || recipe.PrimaryScale != 1f))
            return "这个基础术没有可扩大的作用形体。";
        if (!carrier.Power && recipe.PrimaryPower != 1f) return "这个基础术没有可改变的单份作用量。";
        bool requiresRoute = recipe.Spell == WindStep || pattern?.CanTraverse != null;
        if (recipe.Delivery == SpellPatternDelivery.Route ? !requiresRoute && pattern?.CanTraversePart == null :
            requiresRoute || pattern?.CanTraversePart != null && recipe.Count > 1)
            return "路线需要用同一人逐段移动的基础术。";
        if (recipe.Delivery == SpellPatternDelivery.Route &&
            (recipe.Order != SpellPatternOrder.Forward ||
             recipe.Layout is not (SpellPatternLayout.Line or SpellPatternLayout.Arc or SpellPatternLayout.Zigzag)))
            return "路线须逐段向前，支持直行、弧线和折线。";
        if (!recipe.Transfer && pattern?.RepeatSelf == true && (recipe.Layout != SpellPatternLayout.Line || recipe.Count > 1 &&
            (recipe.Order != SpellPatternOrder.Forward || recipe.Interval < .02f)))
            return "自身术需要在同一位置按顺序逐拍施放。";
        if (!recipe.Transfer && carrier.Definition?.TargetMode == ActiveAbilityTargetMode.Self &&
            pattern?.RepeatSelf != true && recipe.Count > 1)
            return "这项自身术只能保留一个正在生效的作用。";
        if (!carrier.District && recipe.Spell != Rain && recipe.Phase is { } phase && !carrier.Anchor(phase).HasValue)
            return "这个基础术届时才能确定该阶段，请选择明确的出手阶段。";
        if (!seeks && (recipe.TargetRadius > 0f || recipe.Selection != SpellPatternSelection.Distinct))
            return "这个配方没有按阵位搜索人物的步骤。";
        if (recipe.Overlap == SpellPatternOverlap.Once && !carrier.Once)
            return "这个基础术没有可合并的人物结算。";
        if (recipe.Overlap == SpellPatternOverlap.Merge &&
            (recipe.Spell != LightningLinkCast.AbilityId || recipe.Selection != SpellPatternSelection.Focus))
            return "聚成一击需要可集火的牵雷。";
        if (recipe.GroundHazard != null && !carrier.GroundContact)
            return "燃烧接续需要确定的落地接触。";
        if (recipe.ScorchOnHit && recipe.Spell != FirePillarCast.AbilityId)
            return "附身灼烧目前由能确认实际扣血的炎柱承接。";
        if (recipe.Followup == SpellPatternFollowup.Jump && !carrier.Jump)
            return "跳击接续需要能确认实际扣血的基础术。";
        if (recipe.Followup == SpellPatternFollowup.WindTrace && recipe.Spell != WindStep)
            return "风痕接续需要按段抵达的路线。";
        return SpellTrigger.Validate(recipe);
    }

    /// <summary>后续和预览使用已冻结的配方。</summary>
    internal static bool TryGetRecipe(string id, out SpellPattern recipe) => Recipes.TryGetValue(id, out recipe);
    internal static SpellPattern GetRecipe(string id) => Recipes[id];

    internal static string Key(string id) => "affix." + id;

    internal static Carrier GetCarrier(string spell) => Carriers[spell];

    /// <summary>接续和直接施放共用同一套原术创建方式。</summary>
    internal static PixelWorldCast CreateCast(SpellPatternPlan plan) => plan.Recipe.Delivery == SpellPatternDelivery.District
        ? DistrictSpellCast.Create(plan)
        : plan.Recipe.Spell == Rain ? FireballSkills.CreatePatternRain(plan) : new SpellPatternCast(plan);

    /// <summary>基础术的触达、消耗、表现和能接受的倍率。</summary>
    internal sealed class Carrier(float reach, float cost, string icon, string color, bool scale = false, bool power = false,
        bool once = false, bool jump = false, float? release = null, float? effect = null, float radius = 0f,
        bool groundContact = false, bool distinctTiles = false, Func<Actor, ActiveAbilityTarget, bool> canPlace = null,
        Func<PixelWorldCastInput, ActiveAbilityTarget, PixelWorldCast> create = null, bool district = false,
        BasicSpellDefinition definition = null, BasicSpellPattern standalonePattern = null, bool aimAtEnemies = false)
    {
        internal readonly float Reach = reach, Cost = cost, Radius = radius;
        internal readonly string Icon = icon, Color = color;
        internal readonly bool Scale = scale, Power = power, Once = once, Jump = jump, DistinctTiles = distinctTiles;
        internal readonly bool District = district;
        internal readonly bool GroundContact = groundContact;
        internal readonly Func<Actor, ActiveAbilityTarget, bool> CanPlace = canPlace;
        internal readonly Func<PixelWorldCastInput, ActiveAbilityTarget, PixelWorldCast> Create = create;
        internal readonly BasicSpellDefinition Definition = definition;
        internal BasicSpellPattern Pattern => Definition?.Pattern ?? standalonePattern;
        internal bool SelectsActors(SpellPattern recipe) => Definition?.TargetMode == ActiveAbilityTargetMode.Object ||
            (aimAtEnemies || Pattern?.AimAtEnemies == true) &&
            (recipe.TargetRadius > 0f || recipe.Selection == SpellPatternSelection.Focus);
        internal bool PaysOnEffect => Pattern?.PayOnEffect == true || Definition?.PayOnEffect == true;

        /// <summary>可预测的正式出手和生效时点，空值表示受目标或场地影响。</summary>
        internal float? Anchor(SpellPatternPhase phase) => phase == SpellPatternPhase.Release ? release : effect;
    }
}
