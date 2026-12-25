using System;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Crafting;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI.Components;

internal sealed partial class JournalInspection
{
    private RectTransform draftPane;
    private UiOptionMenu responses;

    /// <summary>与人物卷册共用滚动条、搜索和关闭行为。</summary>
    internal void BindResponseMenu(UiWindowContext context) => responses = journal.Menu(context, slot: details);
    private Action applyDraft, cancelDraft;

    private void ClearDraft()
    {
        if (responses?.IsVisible == true) responses.Clear();
        applyDraft = cancelDraft = null;
        if (draftPane == null) return;
        draftPane.gameObject.SetActive(false);
        Destroy(draftPane.gameObject);
        draftPane = null;
        picture.gameObject.SetActive(true);
        execute.interactable = true;
    }

    private static string ArrayName(DeviceWork job, ArrayPattern plan, InscribedDevice device) =>
        ArrayDesign.Identify(job, plan, device.Nodes.Length - 1, device.Material) is { } match
            ? T("Diagram." + match.Key) : T("FreeDiagram");

    /// <summary>阵图放在器物预览区，右页仍按卷册翻页。移动尺标只改草稿，确认时重新检查实物。</summary>
    private void EditArray(Entity item, Actor owner, InscribedDevice device, ArrayPattern draft, DeviceWork job,
        Func<bool> controlled, Action restore)
    {
        float width = stage.rect.width;
        int flags = device.Nodes.Length - 1;
        var jobs = InscribedDevices.Jobs(device, InscribedDevices.Spell(item)).ToArray();
        float limit = InscribedDevices.RadiusLimit(device, owner.GetExtend(), item);
        picture.gameObject.SetActive(false);
        foreach (var button in new[] { left, middle, right, fourth }) button.gameObject.SetActive(false);
        title.text = T("Customize");
        Caption(execute, T("ApplyPattern"));
        Caption(dismiss, T("Discard"));
        cancelDraft = restore;
        applyDraft = () =>
        {
            if (controlled() && InscribedDevices.SetPattern(owner.GetExtend(), item, device.Revision, job, draft,
                draft.Layout != ArrayLayout.Free)) restore();
            else WorldTip.showNow(T("DraftFailed"), false, "top", 3);
        };

        draftPane = Block(stage, "Draft", 0, 29, width, 220, Color.clear).rectTransform;
        var pane = draftPane;
        Art(pane, "PlanSheet", 4, 0, width - 8, 187, UiInk.Sheet).color = new Color(1, 1, 1, .85f);
        var paths = new RectTransform[flags + 1];
        var borders = new RectTransform[flags + 1];
        var pins = new Image[flags + 1];
        var ink = UiTheme.Current.Ink;
        for (int i = 1; i <= flags; i++)
        {
            paths[i] = Block(pane, "Path", 0, 0, 0, 0, ink.Jade).rectTransform;
            borders[i] = Block(pane, "Edge", 0, 0, 0, 0, ink.Gold).rectTransform;
        }
        for (int i = 0; i <= flags; i++)
        {
            pins[i] = Block(pane, "Node", 0, 0, 0, 0, ink.Ivory);
            pins[i].rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        }
        var hint = Label(pane, "Hint", 3, 148, width - 6, 17, UiJournalStyle.Caption, Style.Jade, TextAnchor.MiddleCenter);
        var measure = Label(pane, "Measure", 0, 165, width, 20, UiJournalStyle.Body, Style.Ivory, TextAnchor.MiddleCenter);
        var slider = UiElements.CreateNativeSlider(pane, "Scale", width - 76, 24, 2, limit, draft.Radius);
        Place((RectTransform)pane.Find("Scale"), 38, 190, width - 76, 24);
        float step = .1f;
        Caption(Command(pane, "Reduce", 1, 187, 34, () => slider.value -= step), "−");
        Caption(Command(pane, "Raise", width - 35, 187, 34, () => slider.value += step), "+");

        void Preview()
        {
            var test = InscribedDevices.Project(device, draft, job);
            var field = test.Field;
            float scale = 66 / Mathf.Max(field.Extent, 24);
            Vector2 Point(int i) => new Vector2(width * .5f, -74) + (field.Points[i] - field.Points[0]) * scale;
            void Line(RectTransform line, int from, int to, bool visible)
            {
                line.gameObject.SetActive(visible);
                if (!visible) return;
                var delta = Point(to) - Point(from);
                line.sizeDelta = new Vector2(delta.magnitude, 1);
                line.anchoredPosition = (Point(to) + Point(from)) * .5f;
                line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            }
            for (int i = 0; i <= flags; i++)
            {
                bool connected = (test.Connected & 1 << i) != 0;
                pins[i].rectTransform.anchoredPosition = Point(i);
                pins[i].rectTransform.sizeDelta = Vector2.one * (i == 0 ? 8 : 6);
                pins[i].color = !connected ? Color.red : i == 0 ? ink.Gold : ink.Ivory;
                if (i == 0) continue;
                Line(paths[i], i, test.Parents[i], connected);
                Line(borders[i], i, field.Next[i], field.Next[i] != 0 &&
                    draft.Zone is ArrayZone.Interior or ArrayZone.Border or ArrayZone.Exterior);
            }
            note.text = ArrayName(job, draft, device);
            subtitle.text = T("Work." + job) + " · " + T("ArrayRadius") + " " + field.Extent.ToString("0.##");
            bool overlap = test.Nodes.Select(p => p.Tile()).Distinct().Count() != test.Nodes.Length;
            string issue = overlap ? "DraftOverlap" : test.Connected != (1 << test.Nodes.Length) - 1 ? "DraftBroken" :
                draft.Zone is ArrayZone.Interior or ArrayZone.Border or ArrayZone.Exterior && field.Faces == 0 ? "DraftOpen" :
                draft.Spells?.Any(string.IsNullOrEmpty) == true ? "AssignSpell" :
                draft.Combines && !draft.Compatible(job, flags + 1) ? "DraftCycle" :
                draft.Signal == ArraySignal.Counter && !draft.Guard ? "DraftCounter" :
                draft.Responses?.Any(rule => !draft.Signals(job).Contains(rule.On)) == true ? "DraftTrigger" :
                !draft.Compatible(job, flags + 1) ? "DraftRules" : null;
            hint.text = issue == null ? T("LiveFaces") + " " + field.Faces + "  ·  " + T("RadiusLimit") + " " +
                limit.ToString("0.##") : T(issue);
            execute.interactable = issue == null;
        }

        // 连续半径保留拖动精度。时间以百分之一秒微调，能准确复现短促的起手和连发。
        void Tune(string label, float number, float min, float max, Action<float> change)
        {
            slider.onValueChanged.RemoveAllListeners();
            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(number);
            step = label == "ArrayRadius" ? .1f : .01f;
            void Readout(float n) => measure.text = T(label) + "   " + n.ToString("0.00");
            Readout(number);
            slider.onValueChanged.AddListener(n =>
            {
                float value = label == "ArrayRadius" ? n : (float)Math.Round(n, 2);
                change(value);
                Readout(value);
                Fill(start);
            });
        }
        void Radius() => Tune("ArrayRadius", draft.Radius, 2, limit, n => draft.Radius = n);
        void Bind(int index, int page)
        {
            lines.Clear();
            Add(T("Diagram"), T("BackToPlan"), () => Fill(page));
            foreach (var learned in InscribedDevices.Arsenal(owner.GetExtend()))
                Add(T("FlagSpell") + " " + (index + 1), learned.Label.Localize(), () =>
                {
                    draft.Spells[index] = learned.Id;
                    Fill(page);
                });
            ShowPage(0);
        }

        void PickResponse(int slot, int page)
        {
            var choices = new System.Collections.Generic.List<UiOptionMenuOption>();
            var list = draft.Responses?.ToList() ?? new();
            void Set(ArrayResponse? rule)
            {
                if (slot < list.Count) list.RemoveAt(slot);
                if (rule.HasValue) list.Insert(slot, rule.Value);
                draft.Responses = list.Count == 0 ? null : list.ToArray();
                Fill(page);
            }
            if (slot < list.Count)
                choices.Add(new UiOptionMenuOption { Label = T("DropResponse"), Select = () => Set(null) });
            var spells = InscribedDevices.Projectable(owner.GetExtend()).ToArray();
            foreach (var on in draft.Signals(job))
            foreach (var spell in spells)
            {
                var rule = new ArrayResponse { On = on, Spell = spell.Id };
                choices.Add(new UiOptionMenuOption
                {
                    Label = T("On." + on) + " · " + spell.Label.Localize(),
                    Selected = slot < list.Count && list[slot].Equals(rule),
                    Select = () => Set(rule)
                });
            }
            responses.Show(T("Response"), choices, true, "Cultiway.Inspect.NoResponse");
        }

        void Fill(int page)
        {
            lines.Clear();
            void Change(string label, string value, Action set) => Add(T(label), value, () =>
            {
                set();
                Fill(start);
            });
            void Choice<TValue>(string label, TValue value, Action<TValue> set) where TValue : struct, Enum
            {
                var options = (TValue[])Enum.GetValues(typeof(TValue));
                Change(label, T(label + "." + value), () => set(options[(Array.IndexOf(options, value) + 1) % options.Length]));
            }
            void Toggle(string label, bool value, Action<bool> set) =>
                Change(label, T(value ? "BranchOn" : "BranchOff"), () => set(!value));
            void Range(string label, float n, float max, Action<float> set) =>
                Add(T(label), n.ToString("0.00"), () => Tune(label, n, 0, max, set));
            Change("CurrentWork", T("Work." + job), () =>
            {
                job = jobs[(Array.IndexOf(jobs, job) + 1) % jobs.Length];
                draft = new ArrayPattern { Layout = draft.Layout, Links = draft.Links, Radius = draft.Radius,
                    Zone = draft.Zone, Order = draft.Order, Failure = draft.Failure };
                Radius();
            });
            Choice("Layout", draft.Layout, v => draft.Layout = v);
            Choice("Links", draft.Links, v => draft.Links = v);
            Choice("Zone", draft.Zone, v =>
            {
                draft.Zone = v;
                if (v != ArrayZone.Interior) draft.Mount = ArrayMount.Fixed;
            });
            Choice("Order", draft.Order, v => draft.Order = v);
            Choice("Failure", draft.Failure, v => draft.Failure = v);
            Add(T("ArrayRadius"), draft.Layout == ArrayLayout.Free ? T("Layout.Free") : draft.Radius.ToString("0.00"), Radius);
            if (job != DeviceWork.Gather) Toggle("BranchPool", draft.Pool, v =>
            {
                draft.Pool = v;
                if (!v) draft.Layers = 0;
            });
            if (job != DeviceWork.Ward) Toggle("BranchGuard", draft.Guard, v =>
            {
                draft.Guard = v;
                if (!v) draft.Height = 0;
            });
            bool pool = draft.Pool || job == DeviceWork.Gather;
            bool ward = draft.Guard || job == DeviceWork.Ward;
            if (pool || ward) Toggle("InParallel", draft.Parallel, v =>
            {
                draft.Parallel = v;
                if (!v) draft.Height = 0;
            });
            else draft.Parallel = false;
            if (pool) Change("PoolLayers", draft.Layers.ToString(), () => draft.Layers = (draft.Layers + 1) % 4);
            if (ward && draft.Parallel) Change("WallHeight", draft.Height.ToString("0.##"), () => draft.Height = (draft.Height + 1) % 13);
            bool casts = job is DeviceWork.Cast or DeviceWork.Cycle or DeviceWork.Lightning;
            if (casts || job is DeviceWork.Mist or DeviceWork.Seal)
                Choice("Signal", draft.Signal, v => draft.Signal = v);
            if (casts)
            {
                if (draft.Zone == ArrayZone.Interior) Choice("Mount", draft.Mount, v => draft.Mount = v);
                Range("Windup", draft.Prepare, 6, n => draft.Prepare = n);
                if (draft.Spells == null)
                {
                    Change("Waves", draft.Waves.ToString(), () =>
                    {
                        draft.Waves = draft.Waves % (flags + 1) + 1;
                        draft.Targets = Math.Min(draft.Targets, draft.Waves);
                    });
                    Range("WaveInterval", draft.Interval, 6, n => draft.Interval = n);
                    if (job == DeviceWork.Cast)
                        Change("AimCount", draft.Targets.ToString(), () => draft.Targets = (draft.Targets + 1) % (1 + Math.Min(flags / 2, draft.Waves)));
                }
                Toggle("BuildUp", draft.Steps > 0, v =>
                {
                    draft.Steps = v ? 1 : 0;
                    draft.BurstRadius = v ? 3 : 0;
                    draft.LinkHits = false;
                });
                if (draft.Steps > 0)
                {
                    if (draft.Spells != null)
                        Change("MergeMode", T(draft.LinkHits ? "LinkHits" : "Transmute"), () => draft.LinkHits = !draft.LinkHits);
                    draft.Steps = draft.Spells == null ? draft.Waves : draft.LinkHits ? flags : ArrayFocus.Cycle.Length;
                    Change("FinalRadius", draft.BurstRadius.ToString("0.##"), () => draft.BurstRadius = draft.BurstRadius % 10 + 1);
                }
            }
            if (job == DeviceWork.Cycle)
            {
                Change("FlagSpell", T(draft.Spells == null ? "AssignSpell" : "UseSeal"), () =>
                {
                    draft.Spells = draft.Spells == null ? new string[flags] : null;
                    draft.Order = ArrayOrder.Rotate;
                    draft.Waves = 1;
                    draft.Interval = 0;
                    draft.LinkHits = false;
                    Radius();
                });
                if (draft.Spells != null)
                    for (int i = 0; i < flags; i++)
                    {
                        int index = i;
                        Add(T("FlagSpell") + " " + (i + 1), draft.Spells[i] != null &&
                            SpellV4Catalog.TryGet(draft.Spells[i], out var member) ? member.Label.Localize() :
                            T("AssignSpell"), () => Bind(index, start));
                    }
            }
            if (responses != null)
            {
                int count = draft.Responses?.Length ?? 0;
                for (int n = 0; n < count; n++)
                {
                    int index = n;
                    var rule = draft.Responses[n];
                    Add(T("On." + rule.On), SpellV4Catalog.TryGet(rule.Spell, out var spell)
                        ? spell.Label.Localize() : T("AssignSpell"), () => PickResponse(index, start));
                }
                if (count < flags) Add(T("Response"), T("AddResponse"), () => PickResponse(count, start));
            }
            Preview();
            ShowPage(Math.Min(page, (lines.Count - 1) / keys.Length * keys.Length));
        }
        Radius();
        Fill(0);
    }
}
