using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using Object = UnityEngine.Object;

namespace Cultiway.UI;

/// <summary>共用一份草稿、撤销栈和组件图鉴。局部试排只重绘来源窗口，确认后才发布。</summary>
internal sealed class UiPalettePanel
{
    private static UiPalettePanel current;
    private readonly UiStyleHost host;
    private readonly GameObject layer;
    private readonly RectTransform paper;
    private readonly Tab view, undo, saved, recall, resume;
    private readonly Text heading, hint;
    private readonly UiStyleDesk desk;
    private readonly Dictionary<string, Tab> scopes = new();
    private readonly Dictionary<string, Tab> fields = new();
    private readonly Dictionary<string, UiStyleChoice> edits = new();
    private readonly Stack<(string Scope, UiStyleChoice Old)> history = new();
    private string scope;
    private UiStyleChoice Draft => edits[scope];
    private readonly UiInkVolume preview;
    private readonly Image samplePaper;
    private readonly RectTransform sampleKeys;
    private readonly UiResourceMeter meter;
    private readonly GameObject previousFocus;
    private readonly Text sampleTitle;
    private readonly bool global;

    internal static string T(string key) => ("Cultiway.Style." + key).Localize();

    internal static void Open(UiStyleHost host, bool global, RectTransform parent = null)
    {
        Close();
        current = new UiPalettePanel(host, global, parent);
    }

    internal static void Close()
    {
        var panel = current;
        if (panel == null) return;
        current = null;
        panel.layer.SetActive(false);
        Object.Destroy(panel.layer);
        if (panel.host != null && !panel.host.IsApplied && panel.host.isActiveAndEnabled) panel.host.Refresh();
        if (panel.previousFocus != null && panel.previousFocus.activeInHierarchy)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(panel.previousFocus);
    }

    private UiPalettePanel(UiStyleHost owner, bool fromBar, RectTransform parent)
    {
        host = owner;
        global = fromBar;
        previousFocus = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject;
        var canvas = parent != null ? parent : (RectTransform)CanvasMain.instance.transformWindows;
        var shade = Block(canvas, "PaletteLayer", 0, 0, 0, 0, global ? Color.clear : new Color(.03f, .05f, .08f, .65f));
        UiLayout.Stretch(shade.rectTransform);
        shade.raycastTarget = true;
        layer = shade.gameObject;
        var ink = UiPresentations.Mountain;
        UiInkVolume.Scope(shade.rectTransform, ink);
        paper = Art(shade.transform, "Studio", 0, 0, 600, 324, UiInk.Folder + "actor_paper").rectTransform;
        paper.anchorMin = paper.anchorMax = Vector2.one * .5f;
        paper.anchoredPosition = Vector2.zero;
        if (!global)
        {
            shade.rectTransform.sizeDelta = new Vector2(4000, 4000);
            paper.gameObject.AddComponent<UiPreviewFit>();
        }
        UiInkVolume.Axis(paper, false, ink.Theme.Axis);
        UiInkVolume.Axis(paper, true, ink.Theme.Axis);
        Label(paper, "Title", 23, 10, 104, 26, 17, Style.Gold).text = T("Studio");
        heading = Label(paper, "Scope", 137, 11, 278, 25, 12, Style.Jade);
        Key("Desk", 464, 11, 112, () => desk.Open(Draft));
        Rule(paper, 21, 40, 556);
        int line = 0;
        void Scope(string id, string label)
        {
            var tab = new Tab(paper, "Scope." + id, 23, 46 + line++ * 18, 99, 18, null, () => Select(id));
            tab.Text.text = T(label);
            scopes.Add(id, tab);
        }
        if (!global) Scope(UiStyleChoice.Window(host.Id), "Current");
        Scope(UiStyleChoice.Global, "Global");
        foreach (UiFamily family in Enum.GetValues(typeof(UiFamily))) Scope(UiStyleChoice.Category(family), "Family." + family);

        samplePaper = Block(paper, "SamplePaper", 134, 48, 249, 177, Color.white);
        var stage = samplePaper.rectTransform;
        preview = UiInkVolume.Scope(stage, ink);
        sampleTitle = Label(stage, "Subject", 11, 4, 227, 20, 11, Style.Gold, TextAnchor.MiddleCenter);
        meter = UiResourceMeter.Create(stage, 15, 148, 219);
        sampleKeys = Block(stage, "SampleKeys", 15, 41, 219, 96, Color.clear).rectTransform;
        for (int i = 0; i < 2; i++)
        {
            var sample = new Tab(sampleKeys, "SampleTab", 111 * i, 0, 106, 26,
                i == 0 ? UiIcons.World : UiIcons.Options, null);
            sample.Text.text = T(i == 0 ? "Family.World" : "Settings");
            sample.Select(i == 0);
        }
        var slider = UiElements.CreateNativeSlider(sampleKeys, "Measure", 219, 24, 0, 100, 60);
        Place((RectTransform)slider.transform.parent, 0, 40, 219, 24);
        Rule(sampleKeys, 0, 81, 219);
        hint = Label(paper, "Hint", 135, 225, 248, 23, 9, Style.Muted, TextAnchor.MiddleCenter);
        saved = Key("SavePreset", 134, 251, 76, () =>
        {
            Draft.Save(UiStyleChoice.Preset);
            saved.Text.text = T("Saved");
            recall.Select(false);
        });
        recall = Key("LoadPreset", 215, 251, 76, () => Change(UiStyleChoice.Read(UiStyleChoice.Preset).Copy()));
        view = Key("View", 296, 251, 87, () => Inspect(true));
        resume = new Tab(shade.transform, "Resume", 0, 0, 96, 26, null, () => Inspect(false));
        resume.Text.text = T("Return");
        var position = resume.Button.image.rectTransform;
        position.anchorMin = position.anchorMax = new Vector2(.5f, .5f);
        position.anchoredPosition = new Vector2(0, 24 - Screen.height / (2 * canvas.lossyScale.y));
        resume.Button.gameObject.SetActive(false);

        line = 0;
        foreach (string field in UiStyleChoice.Options.Keys)
        {
            int top = 47 + line++ * 23;
            Label(paper, field, 394, top, 65, 21, 10, Style.Muted).text = T(field);
            var tab = new Tab(paper, "Set" + field, 462, top, 114, 21, null, () => Cycle(field, 1));
            tab.Button.gameObject.AddComponent<UiStyleReset>().Restore = () => Cycle(field, -1);
            fields.Add(field, tab);
        }
        Rule(paper, 21, 282, 556);
        Key("Revert", 23, 288, 86, () => Change(new UiStyleChoice()));
        Key("Reset", 114, 288, 86, () =>
        {
            var choice = new UiStyleChoice();
            foreach (var field in fields.Keys) choice[field] = UiStyleChoice.Recommended;
            Change(choice);
        });
        undo = Key("Undo", 205, 288, 67, Undo);
        Key("Cancel", 406, 288, 80, Exit);
        Key("Apply", 491, 288, 85, Commit).Select(true);
        desk = new UiStyleDesk(paper, () => host?.Subject?.Invoke(), Change);
        Select(global ? UiStyleChoice.Global : UiStyleChoice.Window(host.Id));
        UiInkVolume.Turn(paper);
    }

    private Tab Key(string id, int x, int y, int width, UnityEngine.Events.UnityAction run)
    {
        var tab = new Tab(paper, "Studio" + id, x, y, width, 24, null, run);
        tab.Text.text = T(id);
        return tab;
    }

    private void Inspect(bool show)
    {
        layer.GetComponent<Image>().color = show ? Color.clear : new Color(.03f, .05f, .08f, .65f);
        paper.gameObject.SetActive(!show);
        resume.Button.gameObject.SetActive(show);
        if (!show) UiInkVolume.Turn(paper);
    }

    private void Select(string id)
    {
        scope = id;
        if (!edits.ContainsKey(scope)) edits.Add(scope, UiStyleChoice.Read(scope).Copy());
        Draw();
    }

    private void Cycle(string field, int direction)
    {
        var next = Draft.Copy();
        next.Cycle(field, direction);
        Change(next);
    }

    private void Change(UiStyleChoice next)
    {
        history.Push((scope, Draft));
        edits[scope] = next;
        Draw();
    }

    private void Undo()
    {
        if (history.Count == 0) return;
        (scope, var choice) = history.Pop();
        edits[scope] = choice;
        Draw();
    }

    private void Commit()
    {
        foreach (string key in history.Select(p => p.Scope).Distinct()) edits[key].Save(key);
        Exit();
    }

    private void Exit()
    {
        Close();
        if (global && ScrollWindow.isCurrentWindow(WindowPalette.Id)) ScrollWindow.getCurrentWindow().clickHide();
    }

    private static string Caption(string field, string key)
    {
        if (int.TryParse(key, out int value)) return value + "%";
        if (key is "Wide" or "Compact") return ("Cultiway.Profile." + key).Localize();
        if (field == "Access" && key != "") return T(key);
        if (field == "Scene" && key == "Native") return T("None");
        if (field == "Motion" && key != "" && key != "Default" && key != "Match")
            return T("Motion" + Array.FindIndex(UiPresentations.Choices, choice => choice.Key == key));
        return UiStyleDesk.StyleName(key);
    }

    private void Draw()
    {
        foreach (var pair in scopes) pair.Value.Select(pair.Key == scope);
        bool group = scope.StartsWith("Group.", StringComparison.Ordinal);
        bool local = !global && scope == UiStyleChoice.Window(host.Id);
        var family = group ? (UiFamily)Enum.Parse(typeof(UiFamily), scope.Substring(6)) : host?.Family ?? UiFamily.Portrait;
        bool native = family == UiFamily.Native;
        bool all = scope == UiStyleChoice.Global;
        var basis = !global && host.Family == family ? host.Recommendation : UiStyleHost.Typical(family);
        var plan = UiStyleChoice.Resolve(family, local ? host.Id : null, drafts: edits);
        if (native && UiStyleHost.Level(plan) > 0) basis = UiPresentations.Mountain;
        var chosen = plan.Compose(basis);
        heading.text = scopes[scope].Text.text;
        foreach (var pair in fields)
        {
            var key = pair.Key;
            var tab = pair.Value;
            bool enabled = key switch
            {
                "Access" => all || native,
                "Layout" => all || (local ? host.SupportsLayout : family == UiFamily.Portrait),
                "Scene" or "Accent" => all || (!native && (local ? basis.Layout.Landscape.HasValue : family is
                    UiFamily.Portrait or UiFamily.Catalog or UiFamily.Workshop or UiFamily.Magic or UiFamily.Knight)),
                "Speed" or "Motion" => all || !native && family != UiFamily.Hud,
                "Opacity" or "Scale" => all || family is not (UiFamily.Map or UiFamily.Hud),
                _ => true
            };
            tab.Select(Draft[key] != "", enabled);
            tab.Text.text = enabled ? Caption(key, Draft[key]) : "—";
        }
        saved.Text.text = T("SavePreset");
        recall.Select(false, UiStyleChoice.HasPreset);
        undo.Select(false, history.Count > 0);
        view.Select(false, !global && (all || family == host.Family));
        if (host != null && history.Count > 0 && (local || all || family == host.Family)) host.Preview(edits);
        else if (host != null && !host.IsApplied) host.Refresh();
        samplePaper.sprite = UiResources.GetSprite(chosen.Theme.Paper);
        samplePaper.type = Image.Type.Sliced;
        samplePaper.color = new Color(1, 1, 1, plan.Percent("Opacity") / 100f);
        preview.Intensity = plan.Percent("Accent") / 100f;
        preview.Apply(new UiPresentation(new UiPageLayout(landscape: new Rect(6, 25, 237, 115), crop: 88),
            chosen.Theme, chosen.Scene, chosen.Motion, chosen.Widgets));
        sampleKeys.gameObject.SetActive(chosen.Scene.Sky == null);
        sampleTitle.text = T("Sample");
        meter.Set(T("Life"), 72, 100, Style.Health);
        hint.text = native && UiStyleHost.Level(plan) == 0 ? T("NativeHelp") : string.Join("  ·  ",
            new[] { "Theme", "Controls", "Motion" }.Select(k => Caption(k, plan[k] == "" ? "Default" : plan[k])));
    }
}

/// <summary>从窄窗口调出全尺寸图鉴时按画布可用空间缩放。</summary>
internal sealed class UiPreviewFit : MonoBehaviour
{
    private void LateUpdate()
    {
        float unit = transform.parent.lossyScale.x;
        float scale = Mathf.Min(1, (Screen.width - 32) / (624 * unit), (Screen.height - 24) / (350 * unit));
        transform.localScale = Vector3.one * scale;
    }
}
