using System;
using System.Collections.Generic;
using System.IO;
using Cultiway.Abstract;
using Cultiway.Content.Const;
using Cultiway.Content.Visuals;
using Cultiway.Core.Libraries;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>
///     负责突破异象的可配置参数读取与查询。
/// </summary>
internal sealed class BreakthroughVisualManager : ICanInit, ICanReload
{
    private const string ConfigRelativePath = "Content/RealmVisual/breakthrough_config.json";

    private readonly Dictionary<byte, BreakthroughVisualDefinition> _definitions = new();

    public static BreakthroughVisualManager Instance { get; private set; }

    public bool Enabled => RealmVisualManager.Instance != null 
                           && RealmVisualManager.Instance.VisualEnabled 
                           && ModClass.I.GetConfig()["RealmVisualSettings"]["BREAKTHROUGH_VISUAL_ENABLED"].BoolVal;

    public void Init()
    {
        Instance = this;
        LoadConfig();
    }

    public void OnReload()
    {
        LoadConfig();
    }

    /// <summary>仙道沿用逐境界的专属时长，其余体系随当前实际境界逐步加长。</summary>
    internal float GetDuration(BaseCultisysAsset system, int level)
    {
        var definition = GetXianDefinition(system, level);
        return definition?.Duration ?? 2.3f + CultivationVisualProfile.Tier(system, level) * .34f;
    }

    /// <summary>只在仙道上使用现有的逐境短印配置。</summary>
    internal BreakthroughVisualDefinition GetXianDefinition(BaseCultisysAsset system, int toLevel) =>
        system == Cultisyses.Xian && toLevel >= 0 && toLevel <= byte.MaxValue &&
        _definitions.TryGetValue((byte)toLevel, out var def) ? def : null;

    private void LoadConfig()
    {
        _definitions.Clear();
        try
        {
            var fullPath = Path.Combine(ModClass.I.GetDeclaration().FolderPath, ConfigRelativePath);
            if (File.Exists(fullPath))
            {
                var json = File.ReadAllText(fullPath);
                var dto = JsonConvert.DeserializeObject<BreakthroughVisualConfigDto>(json) ?? new BreakthroughVisualConfigDto();
                if (dto.effects != null)
                {
                    foreach (var effect in dto.effects)
                    {
                        if (effect == null) continue;
                        var def = BuildDefinition(effect);
                        _definitions[def.ToLevel] = def;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ModClass.LogError($"[BreakthroughVisual] 配置读取失败: {ex.Message}");
        }

        if (_definitions.Count == 0)
        {
            LoadFallbackDefinitions();
        }
    }

    /// <summary>配置只描述随身短印的时长、大小和色彩。云雷由真实天气负责。</summary>
    private static BreakthroughVisualDefinition BuildDefinition(BreakthroughVisualEntryDto entry) =>
        new((byte)Mathf.Clamp(entry.to, 0, byte.MaxValue), Mathf.Max(.5f, entry.duration),
            Mathf.Clamp(entry.radius, .1f, 8f), ParseColor(entry.primary_color, RealmColors.QiRefining),
            ParseColor(entry.secondary_color, RealmColors.Foundation));

    private void LoadFallbackDefinitions()
    {
        for (byte i = 1; i <= 4; i++)
            _definitions[i] = new BreakthroughVisualDefinition(i, 3 + i, 2.8f + i * .8f,
                RealmColors.QiRefining, RealmColors.Foundation);
    }

    private static Color ParseColor(string value, Color fallback)
    {
        if (!string.IsNullOrWhiteSpace(value) && ColorUtility.TryParseHtmlString(value, out var c))
        {
            return c;
        }

        return fallback;
    }

    private sealed class BreakthroughVisualConfigDto
    {
        [JsonProperty("effects")]
        public List<BreakthroughVisualEntryDto> effects { get; set; } = new();
    }

    private sealed class BreakthroughVisualEntryDto
    {
        public int to { get; set; }
        public float duration { get; set; } = 4f;
        public float radius { get; set; } = 4f;
        public string primary_color { get; set; }
        public string secondary_color { get; set; }
    }
}

/// <summary>人物短印的配色、大小与当地持续时间。</summary>
internal sealed class BreakthroughVisualDefinition(byte level, float duration, float radius, Color primary, Color secondary)
{
    internal readonly byte ToLevel = level;
    internal readonly float Duration = duration, Radius = radius;
    internal readonly Color PrimaryColor = primary, SecondaryColor = secondary;
}
