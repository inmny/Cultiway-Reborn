using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Content.Const;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content;

internal sealed class RealmVisualManager : ICanInit, ICanReload
{
    private const string ConfigRelativePath = "Content/RealmVisual/realm_visual_config.json";

    private readonly List<RealmVisualDefinition> _sortedDefinitions = new();

    public static RealmVisualManager Instance { get; private set; }

    public bool VisualEnabled => ModClass.I.GetConfig()["RealmVisualSettings"]["REALM_VISUAL_ENABLED"].BoolVal;
    public bool AuraEnabled => VisualEnabled && ModClass.I.GetConfig()["RealmVisualSettings"]["AURA_ENABLED"].BoolVal;
    public bool ParticleEnabled => VisualEnabled && ModClass.I.GetConfig()["RealmVisualSettings"]["PARTICLE_ENABLED"].BoolVal;
    public bool IndicatorEnabled => VisualEnabled && ModClass.I.GetConfig()["RealmVisualSettings"]["INDICATOR_ENABLED"].BoolVal;

    public void Init()
    {
        Instance = this;
        LoadConfig();
    }

    public void OnReload()
    {
        LoadConfig();
    }

    private void LoadConfig()
    {
        try
        {
            var fullPath = Path.Combine(ModClass.I.GetDeclaration().FolderPath, ConfigRelativePath);
            if (!File.Exists(fullPath))
            {
                ModClass.LogWarning($"[RealmVisual] 配置文件缺失: {fullPath}");
                _sortedDefinitions.Clear();
                return;
            }

            var json = File.ReadAllText(fullPath);
            var dto = JsonConvert.DeserializeObject<RealmVisualConfigDto>(json) ?? new RealmVisualConfigDto();

            _sortedDefinitions.Clear();

            if (dto.realm_visuals != null && dto.realm_visuals.Count > 0)
            {
                var ordered = dto.realm_visuals
                    .Where(v => v != null)
                    .OrderBy(v => v.realm_level)
                    .ToList();

                foreach (var entry in ordered)
                {
                    var def = new RealmVisualDefinition(
                        entry.realm_level,
                        entry.aura_color,
                        entry.alpha_range,
                        entry.scale_multiplier,
                        entry.base_particle_count,
                        entry.breath_speed,
                        entry.breath_amplitude);
                    _sortedDefinitions.Add(def);
                }
            }

        }
        catch (Exception ex)
        {
            ModClass.LogError($"[RealmVisual] 配置读取失败: {ex.Message}");
            _sortedDefinitions.Clear();
        }
    }

    public RealmVisualDefinition GetDefinitionForLevel(int level)
    {
        RealmVisualDefinition result = null;
        foreach (var definition in _sortedDefinitions)
        {
            if (level < definition.RealmLevel)
            {
                break;
            }

            result = definition;
        }

        return result;
    }

    private sealed class RealmVisualConfigDto
    {
        [JsonProperty("realm_visuals")]
        public List<RealmVisualEntryDto> realm_visuals { get; set; } = new();

    }

    private sealed class RealmVisualEntryDto
    {
        [JsonProperty("id")]
        public string id { get; set; }

        [JsonProperty("realm_level")]
        public int realm_level { get; set; }

        [JsonProperty("aura_color")]
        public string aura_color { get; set; }

        [JsonProperty("alpha_range")]
        public List<float> alpha_range { get; set; }

        [JsonProperty("scale_multiplier")]
        public float scale_multiplier { get; set; } = 1f;

        [JsonProperty("base_particle_count")]
        public int base_particle_count { get; set; }

        [JsonProperty("breath_speed")]
        public float breath_speed { get; set; } = 0.5f;

        [JsonProperty("breath_amplitude")]
        public float breath_amplitude { get; set; } = 0.05f;
    }

}

internal sealed class RealmVisualDefinition
{
    public RealmVisualDefinition(
        int realmLevel,
        string colorHex,
        IList<float> alphaRange,
        float scaleMultiplier,
        int baseParticleCount,
        float breathSpeed,
        float breathAmplitude)
        : this(realmLevel, ParseColor(colorHex), alphaRange?.ElementAtOrDefault(0) ?? 0f,
            alphaRange?.Count > 1 ? alphaRange[1] : alphaRange?.ElementAtOrDefault(0) ?? 0f,
            scaleMultiplier, baseParticleCount, breathSpeed, breathAmplitude)
    {
    }

    /// <summary>为共用画面直接提供最终色彩和呼吸幅度。</summary>
    internal RealmVisualDefinition(int realmLevel, Color color, float alphaMin, float alphaMax,
        float scaleMultiplier, int baseParticleCount, float breathSpeed, float breathAmplitude)
    {
        RealmLevel = realmLevel;
        AuraColor = color;
        AlphaMin = alphaMin;
        AlphaMax = alphaMax;
        ScaleMultiplier = Mathf.Max(scaleMultiplier, 0f);
        BaseParticleCount = Mathf.Max(0, baseParticleCount);
        BreathSpeed = Mathf.Max(breathSpeed, 0.01f);
        BreathAmplitude = Mathf.Clamp(breathAmplitude, 0f, 1f);
    }

    public int RealmLevel { get; }
    public Color AuraColor { get; }
    public float AlphaMin { get; }
    public float AlphaMax { get; }
    public float ScaleMultiplier { get; }
    public int BaseParticleCount { get; }
    public float BreathSpeed { get; }
    public float BreathAmplitude { get; }

    private static Color ParseColor(string value)
    {
        if (!string.IsNullOrWhiteSpace(value) &&
            ColorUtility.TryParseHtmlString(value, out var color))
        {
            return color;
        }

        return RealmColors.QiRefining;
    }
}

