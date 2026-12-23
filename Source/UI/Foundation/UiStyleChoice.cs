using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cultiway.UI;

/// <summary>一层偏好只保存实际覆盖的项。空值继承，推荐值阻断上级覆盖。</summary>
internal sealed class UiStyleChoice
{
    internal const string Recommended = "Default";
    internal const string Global = "All";
    internal const string Preset = "Bookmark";
    private const string Prefix = "Cultiway.Appearance.1.";
    private const string Old = "Cultiway.Journal.";
    internal const string PortraitId = "Cultiway.UI.WindowNewCreatureInfo";
    private static readonly Dictionary<string, UiStyleChoice> saved = new();
    private readonly Dictionary<string, string> choices = new();

    /// <summary>保存和菜单使用同一个选项表。数字是百分数。</summary>
    internal static readonly Dictionary<string, string[]> Options = new()
    {
        ["Theme"] = UiPresentations.Choices.Select(p => p.Key).ToArray(),
        ["Controls"] = new[] { "Match" }.Concat(UiPresentations.Choices.Select(p => p.Key)).ToArray(),
        ["Scene"] = new[] { "Match", "Xian", "Valley", "Magic", "Knight", "Beast", "Native" },
        ["Motion"] = new[] { "Match", "Xian", "Magic", "Knight", "Beast", "Native" },
        ["Layout"] = new[] { "Wide", "Compact" },
        ["Speed"] = new[] { "50", "75", "100", "125", "150", "200" },
        ["Scale"] = new[] { "80", "90", "100", "110", "120" },
        ["Opacity"] = new[] { "70", "80", "90", "100" },
        ["Accent"] = new[] { "0", "25", "50", "75", "100" },
        ["Access"] = new[] { "Off", "Frame", "Basic", "Full", "Enhanced" }
    };

    internal static bool HasPreset => PlayerPrefs.HasKey(Prefix + Preset);
    internal static string Category(UiFamily family) => "Group." + family;
    internal static string Window(string id) => "Window." + id;
    internal static string Key(int index) => index < 0 ? "" : UiPresentations.Choices[index].Key;
    internal static UiPresentation Style(string key, UiPresentation fallback)
    {
        foreach (var option in UiPresentations.Choices)
            if (option.Key == key) return option.Style;
        return key == "Valley" ? UiPresentations.Valley : fallback;
    }

    internal string this[string field]
    {
        get => choices.TryGetValue(field, out var value) ? value : "";
        set
        {
            if (value == "") choices.Remove(field);
            else if (Options.TryGetValue(field, out var list) && (value == Recommended || list.Contains(value)))
                choices[field] = value;
        }
    }

    internal UiStyleChoice Copy()
    {
        var copy = new UiStyleChoice();
        copy.Merge(this);
        return copy;
    }

    private void Merge(UiStyleChoice source)
    {
        foreach (var pair in source.choices) choices[pair.Key] = pair.Value;
    }

    internal void Cycle(string field, int direction = 1)
    {
        var list = Options[field];
        var key = this[field];
        int position = key == Recommended ? 0 : Array.IndexOf(list, key) + 2;
        int count = list.Length + 2;
        int next = (position + direction + count) % count - 2;
        this[field] = next == -2 ? Recommended : next == -1 ? "" : list[next];
    }

    internal int Percent(string field) => int.TryParse(this[field], out int percent) ? percent : 100;

    /// <summary>只在首次读取时转换旧人物志和共享控件。已保存的空记录也代表玩家的选择。</summary>
    internal static UiStyleChoice Read(string scope)
    {
        if (saved.TryGetValue(scope, out var result)) return result;
        result = new UiStyleChoice();
        if (PlayerPrefs.HasKey(Prefix + scope))
        {
            foreach (string entry in PlayerPrefs.GetString(Prefix + scope).Split('|'))
            {
                string[] pair = entry.Split('=');
                if (pair.Length == 2) result[pair[0]] = pair[1];
            }
        }
        else
        {
            if (scope == Global) result["Controls"] = PlayerPrefs.GetString(Old + "SharedControls", "");
            if (scope == Window(PortraitId) && (PlayerPrefs.HasKey(Old + "Style") || PlayerPrefs.HasKey(Old + "Compact")))
            {
                result["Layout"] = PlayerPrefs.GetInt(Old + "Compact", 0) == 1 ? "Compact" : "Wide";
                result["Theme"] = PlayerPrefs.GetString(Old + "Style", "Xian");
                foreach (var field in new[] { "Controls", "Scene", "Motion" })
                {
                    string key = PlayerPrefs.GetString(Old + field, "");
                    result[field] = key == "" ? "Match" : key;
                }
            }
            if (result.choices.Count > 0) result.Store(scope);
        }
        saved[scope] = result;
        return result;
    }

    private void Store(string scope)
    {
        PlayerPrefs.SetString(Prefix + scope, string.Join("|", choices.Select(p => p.Key + "=" + p.Value)));
        PlayerPrefs.Save();
    }

    internal void Save(string scope)
    {
        saved[scope] = Copy();
        Store(scope);
        if (scope != Preset) UiStyleHost.Publish(scope);
    }

    internal static UiStyleChoice Resolve(UiFamily family, string id, Dictionary<string, UiStyleChoice> drafts = null)
    {
        var result = new UiStyleChoice();
        void Include(string scope) => result.Merge(drafts != null && drafts.TryGetValue(scope, out var value) ? value : Read(scope));
        Include(Global);
        Include(Category(family));
        if (!string.IsNullOrEmpty(id)) Include(Window(id));
        return result;
    }

    /// <summary>独立选择纸面、控件、画心和动画。指定推荐时回到宿主声明的该项。</summary>
    internal UiPresentation Compose(UiPresentation basis)
    {
        var theme = Style(this["Theme"], basis);
        UiPresentation Part(string field)
        {
            string key = this[field];
            return key == Recommended ? basis : Style(key, theme);
        }
        var motion = Part("Motion").Motion;
        float speed = Percent("Speed") / 100f;
        if (speed != 1 && motion != UiMotion.Still)
            motion = new UiMotion(motion.Opening / speed, motion.Unroll, motion.Offset, motion.Speed * speed,
                motion.Page / speed, motion.Stamp / speed);
        var widgets = Part("Controls").Theme;
        return new UiPresentation(basis.Layout, theme.Theme, Part("Scene").Scene, motion,
            widgets == theme.Theme ? null : widgets);
    }
}
