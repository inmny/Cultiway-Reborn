using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using NeoModLoader.api;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>直接编辑当前世界的作用许可。窗口只保存控件，不跨地图绑定设置对象。</summary>
public sealed class WindowWorldImpact : AbstractWideWindow<WindowWorldImpact>
{
    public const string Id = "Cultiway.UI.WorldImpact";
    private readonly List<Action> refresh = new();

    protected override void Init()
    {
        UiMapSheet.Management(UiWindowContext.Bind(BackgroundTransform));
        var root = UiLayout.Create(BackgroundTransform, "Impact", false, 520, 300, 5);
        root.transform.localPosition = new Vector3(0, -8);
        Transform Row(string name) => UiLayout.Create(root.transform, name, true, 520, 29, 5).transform;
        var modes = Row("Presets");
        for (int i = 0; i < 4; i++)
        {
            int mode = i;
            UiElements.CreateButton(modes, "Preset" + i, $"{Id}.Mode{i}".Localize(), 125, 26,
                () => { WorldInfluence.Select(mode); Refresh(); });
        }
        var switches = (WorldImpact[])Enum.GetValues(typeof(WorldImpact));
        Transform line = null;
        for (int i = 0; i < switches.Length - 1; i++)
        {
            if (i % 5 == 0) line = Row("Rules" + i);
            WorldImpact flag = switches[i + 1];
            string text = $"{Id}.Switch{i}".Localize();
            var button = UiElements.CreateButton(line, flag.ToString(), text, 99, 26,
                () => { WorldInfluence.Rules.Allowed ^= flag; Refresh(); });
            var label = button.GetComponentInChildren<Text>(true);
            refresh.Add(() =>
            {
                bool enabled = WorldInfluence.Allows(flag);
                UiJournal.Slice(button.image, enabled ? UiInk.Pine : UiInk.Inset);
                label.color = enabled ? UiJournal.Style.Ivory : UiTheme.Current.Ink.Muted;
                label.text = (enabled ? "◆ " : "◇ ") + text;
            });
        }
        var parameters = Row("Strength");
        void Number(int index, float min, float max, float step, Func<WorldImpactRules, float> read,
            Action<WorldImpactRules, float> set)
        {
            string text = $"{Id}.Param{index}".Localize();
            var button = UiElements.CreateButton(parameters, "Param" + index, text, 99, 26, () =>
            {
                var rules = WorldInfluence.Rules;
                float next = read(rules) + step;
                set(rules, next > max + .001f ? min : next);
                Refresh();
            });
            var label = button.GetComponentInChildren<Text>(true);
            refresh.Add(() => label.text = $"{text}  {read(WorldInfluence.Rules):0.##}");
        }
        Number(0, .25f, 3, .25f, r => r.Strength, (r, v) => r.Strength = v);
        Number(1, 4, 32, 4, r => r.Radius, (r, v) => r.Radius = v);
        Number(2, 1, 3, 1, r => r.Levels, (r, v) => r.Levels = (int)v);
        Number(3, .65f, 3, .25f, r => r.Threshold, (r, v) => r.Threshold = v);
        Number(4, .5f, 4, .5f, r => r.Recovery, (r, v) => r.Recovery = v);
        UiElements.CreateText(root.transform, "Note", $"{Id}.Note".Localize(), 520, 19, 9, TextAnchor.MiddleCenter);
        Refresh();
    }

    public override void OnNormalEnable() => Refresh();
    private void Refresh()
    {
        foreach (var update in refresh) update();
    }
}
