using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Libraries;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using Cultiway.UI.Components;
using Cultiway.Utils.Extension;
using NeoModLoader.api;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using static Cultiway.UI.UiJournalEditor;

namespace Cultiway.UI;

/// <summary>从万法阁当前术式派生一个新版本。草稿只交给编译器与演武，确认时才登记世界成品。</summary>
public sealed class WindowSpellWorkshop : AbstractWideWindow<WindowSpellWorkshop>
{
    public const string Id = "Cultiway.UI.WindowSpellWorkshop";
    private static WindowSpellWorkshop instance;
    private static SpellV4Design pending;
    private SpellV4Design initial, draft;
    private CompiledSpellV4 saved, compiled;
    private readonly Stack<SpellV4Design> undo = new(), redo = new();
    private readonly string[] fields = { "Opening", "Traits", "Pattern", "Cadence", "Follow", "Trigger" };
    private readonly Tab[] tabs = new Tab[6];
    private readonly Text[] values = new Text[6];
    private Button prior, next, compare, save, reset;
    private Text status, metrics;
    private UiOptionMenu menu;
    private UiModal confirm;
    private UiModal followMenu;
    private RectTransform fieldsPanel;
    private UiJournalCatalog<string> followCatalog;
    private readonly List<string> candidates = new();
    private SpellEventKind selectedResult;
    private JournalInspection inspection;
    private bool showingOriginal, resuming;
    private int focus;
    private KnightTechniqueAsset technique;
    private AbilityDefinition motion;
    private bool Changed => draft != null && draft.Identity() != initial.Identity();
    private static string Detail(string key) => LMTools.GetOrKey(SpellV4Summary.Prefix + key);
    private static string Trait(string key) => LMTools.GetOrKey("Cultiway.SkillV4.Interaction." + key);

    /// <summary>编辑器保留自身参数区宽度，独立于万法阁的绘卷尺寸。</summary>
    internal static readonly Vector2 WindowSize = UiInk.Size(UiVolume.Catalog);

    internal static void Open(string id, string group)
    {
        pending = SpellV4Creations.DesignOf(id)?.CopyForEdit() ?? new SpellV4Design
        {
            Basis = id, Rules = group == null ? 3 : 4, WeaponGroup = group
        };
        ScrollWindow.showWindow(Id);
    }

    protected override void Init()
    {
        instance = this;
        var context = UiWindowContext.Bind(BackgroundTransform);
        UiWideWindowFit.Attach(BackgroundTransform);
        var journal = new UiJournal(context, UiVolume.Catalog, family: UiFamily.Workshop);
        inspection = JournalInspection.Build(journal);
        menu = journal.Menu(context);
        var host = fieldsPanel = journal.Details;
        var choices = Block(BackgroundTransform, "FollowOptions", 0, 0, host.rect.width, host.rect.height, Color.clear).rectTransform;
        choices.anchoredPosition = host.anchoredPosition;
        followMenu = new UiModal(choices.gameObject, journal.Canvas);
        followCatalog = new UiJournalCatalog<string>(choices, "Follow", id => id, FollowFace,
            FilterFollow, id => { CloseFollow(); Attach(id, selectedResult); }, cancel: CloseFollow);
        metrics = Label(host, "Metrics", 8, 6, 244, 24, UiJournalStyle.Body, Style.Gold, TextAnchor.MiddleCenter);
        Rule(host, 9, 32, 242);
        for (int i = 0; i < fields.Length; i++)
        {
            int index = i;
            float y = 36 + i * 26;
            tabs[i] = new Tab(host, fields[i], 6, y, 81, 26, null, () => Choose(index));
            var row = Art(host, fields[i] + "Choice", 88, y + 2, 165, 22, UiResources.Choice);
            Action(row, () => Choose(index));
            values[i] = Label(row.transform, "Value", 5, 0, 145, 22, UiJournalStyle.Body, Style.Ivory, TextAnchor.MiddleRight);
        }
        Rule(host, 9, 196, 242);
        status = Label(host, "Status", 8, 202, 150, 43, UiJournalStyle.Caption, Style.Jade, TextAnchor.MiddleCenter);
        Button Link(int index, string id, string icon, UnityEngine.Events.UnityAction click)
        {
            var tab = journal.Link(index, id, icon, click);
            tab.Text.text = TextOf(id);
            return tab.Button;
        }
        compare = Link(0, "Compare", UiIcons.Play, () =>
        {
            showingOriginal = !showingOriginal;
            Refresh();
        });
        prior = Link(1, "Undo", UiIcons.Undo, () => Restore(undo, redo));
        next = Link(2, "Redo", UiIcons.Copy, () => Restore(redo, undo));
        reset = Link(3, "Reset", UiIcons.Reset, () =>
        {
            undo.Push(draft);
            draft = initial;
            compiled = saved;
            redo.Clear();
            showingOriginal = false;
            Refresh();
        });
        var record = new Tab(host, "Save", 164, 207, 84, 32, UiIcons.Save, Save);
        record.Select(true);
        record.Text.text = TextOf("Record");
        save = record.Button;
        confirm = Confirm(BackgroundTransform, journal.Canvas, TextOf("Unsaved"),
            ("Discard", TextOf("Discard"), () => { Release(); GetComponent<ScrollWindow>().clickHide(); }),
            ("Continue", TextOf("Continue"), () => confirm.Hide()));
    }

    public override void OnNormalEnable()
    {
        if (resuming)
        {
            resuming = false;
            Refresh();
            confirm.Show();
            return;
        }
        if (pending == null) return;
        initial = draft = pending;
        pending = null;
        saved = compiled = SpellV4Creations.Find(initial.Identity());
        if (initial.IsKnight && KnightTechniqueCatalog.TryGet(initial.Basis, out technique))
            motion = technique.ActiveUse.ConstructionFor(initial.WeaponGroup);
        focus = -1;
        for (int i = 0; i < fields.Length; i++) tabs[i].Text.text = TextOf(fields[i]);
        Refresh();
    }

    public override void OnNormalDisable()
    {
        CloseFollow();
        menu.Clear();
        inspection.Close();
        confirm.Hide();
        if (!Changed) { Release(); return; }
        resuming = true;
        World.world.StartCoroutine(AskBeforeDiscard());
    }

    private IEnumerator AskBeforeDiscard()
    {
        yield return new WaitForEndOfFrame();
        if (resuming) ScrollWindow.showWindow(Id, true, false);
    }

    private void Release()
    {
        undo.Clear();
        redo.Clear();
        showingOriginal = resuming = false;
        initial = draft = null;
        saved = compiled = null;
        technique = null;
        motion = null;
        CloseFollow();
        inspection.Close();
        menu.Clear();
        confirm.Hide();
    }

    internal static void ClearWorldState()
    {
        pending = null;
        if (instance == null) return;
        instance.Release();
        if (instance.gameObject.activeInHierarchy) instance.GetComponent<ScrollWindow>().clickHide();
    }

    /// <summary>不带词条的原术直接读取基础目录，其余组合通过正式编译决定是否合法。</summary>
    private static CompiledSpellV4 Compile(SpellV4Design design) =>
        design.Swarm == null && design.Stages == null && design.Affixes.Length == 0 && design.Cadence == null && design.Arrangement == null && design.Follow == null
            ? null : SpellV4Catalog.CompileDesign(design);

    private void Change(Action<SpellV4Design> edit)
    {
        var candidate = draft.CopyForEdit();
        edit(candidate);
        if (candidate.Identity() == draft.Identity()) return;
        try { compiled = Compile(candidate); }
        catch (Exception error) when (error is ArgumentException or InvalidDataException)
        {
            Warn(TextOf(fields[focus]) + " · " + error.Message);
            return;
        }
        undo.Push(draft);
        redo.Clear();
        draft = candidate;
        showingOriginal = false;
        Refresh();
    }

    private void Restore(Stack<SpellV4Design> from, Stack<SpellV4Design> to)
    {
        if (from.Count == 0) return;
        to.Push(draft);
        draft = from.Pop();
        compiled = Compile(draft);
        showingOriginal = false;
        Refresh();
    }

    private void Warn(string text)
    {
        status.text = text;
        status.color = UiTheme.Current.Ink.Health;
        UiTooltip.Set(status.gameObject, TextOf("Edit"), text);
    }

    private void Save()
    {
        if (!Changed || compiled == null || showingOriginal) return;
        var result = SpellV4Catalog.CompileDesign(draft);
        if (!SpellV4Creations.TryRegister(result, out bool added)) { Warn(TextOf("Limit")); return; }
        initial = draft;
        saved = compiled = SpellV4Creations.Find(result.Id);
        undo.Clear();
        redo.Clear();
        Refresh();
        status.text = TextOf(added ? "Added" : "Exists");
    }

    private void Refresh()
    {
        var design = showingOriginal ? initial : draft;
        var plan = showingOriginal ? saved : compiled;
        inspection.ShowDraft(design, plan, showingOriginal);
        SkillReading Describe(CompiledSpellV4 item) => technique != null
            ? SkillReading.Technique(technique, design.WeaponGroup, item)
            : SkillReading.Spell(item?.Id ?? design.Basis, item);
        var reading = Describe(plan);
        UiTooltip.Set(metrics.gameObject, reading.Name, showingOriginal || !Changed
            ? reading.Body : reading.Difference(Describe(saved)));
        var recipe = plan?.Recipe ?? SpellV4Catalog.RecipeFor(design.Basis);
        float cost = technique != null ? plan?.Knight.Cost ?? technique.VigorCost :
            plan?.Definition.Cost ?? (SpellV4Catalog.TryGet(design.Basis, out var basis) ? basis.Cost : 0f);
        int count = design.Cadence?.Count ?? (technique == null ? recipe?.Count ?? 1 : technique.AiAttackSegments);
        metrics.text = string.Format(TextOf("Summary"), cost, count);
        string Traits(bool opening) => string.Join(" · ", design.Affixes.Where(id => SpellV4Catalog.IsOpening(id) == opening).Select(Trait));
        values[0].text = Traits(true);
        values[1].text = Traits(false);
        values[2].text = design.Cadence is { } pattern ? PatternLabel(pattern) :
            design.Arrangement != null ? Detail("layout." + design.Arrangement.Mode) : "";
        values[3].text = design.Cadence is not { } beat ? "" : beat.Layout == SpellV4Layout.Tempo ? $"−{beat.Extent} ms" :
            (beat.Together ? Detail("together") + " · " : "") + $"{beat.Interval} / {beat.Duration} ms";
        values[4].text = design.Follow == null ? "" : SpellName(design.Follow);
        values[5].text = design.Follow == null ? "" : Trigger(design);
        for (int i = 0; i < fields.Length; i++)
        {
            if (values[i].text.Length == 0) values[i].text = TextOf("Default");
            values[i].color = i == focus ? UiTheme.Current.Ink.Jade : UiTheme.Current.Ink.Ivory;
            tabs[i].Select(i == focus, !showingOriginal && (i != 0 || !design.IsKnight));
        }
        prior.interactable = undo.Count > 0;
        next.interactable = redo.Count > 0;
        reset.interactable = compare.interactable = Changed;
        UiElements.SetButtonLabel(compare, TextOf(showingOriginal ? "After" : "Before"));
        save.interactable = Changed && !showingOriginal && compiled != null;
        status.color = showingOriginal ? UiTheme.Current.Ink.Gold : UiTheme.Current.Ink.Jade;
        UiTooltip.Clear(status.gameObject);
        status.text = TextOf(showingOriginal ? "Comparing" : Changed ? "Pending" : "Start");
    }

    private static string PatternLabel(SpellV4Cadence pattern)
    {
        string name = Detail("layout." + pattern.Layout);
        if (pattern.Extent == 0 || pattern.Layout == SpellV4Layout.Tempo) return name;
        if (pattern.Layout == SpellV4Layout.Route) return name + (pattern.Extent > 0 ? " ↗" : " ↘");
        return pattern.Layout == SpellV4Layout.Fan ? $"{name} · ±{pattern.Extent}°" :
            name + " · " + string.Format(JournalInspection.T("Tiles"), pattern.Extent * .25f);
    }

    private static string SpellName(string id) => SpellV4Catalog.TryGet(id, out var spell) ? LMTools.GetOrKey(spell.Label) : "";
    private static string Trigger(SpellV4Design design) => design.Imprint != ImprintTiming.Default ? Detail("imprint." + design.Imprint) :
        design.DamageFrequency == SpellDamageFrequency.Legacy ? Detail("on." + design.On) : TextOf(design.DamageFrequency.ToString());
    private static UiOptionMenuOption Option(string label, Action choose, bool selected = false) =>
        new() { Label = label, Select = choose, Selected = selected };

    private void Choose(int index)
    {
        if (showingOriginal || draft == null) return;
        if (inspection.gameObject.activeSelf) inspection.Browse();
        focus = index;
        for (int i = 0; i < fields.Length; i++)
        {
            tabs[i].Select(i == index, i != 0 || !draft.IsKnight);
            values[i].color = i == index ? UiTheme.Current.Ink.Jade : UiTheme.Current.Ink.Ivory;
        }
        var options = new List<UiOptionMenuOption>();
        switch (index)
        {
            case 0: case 1: Affixes(options, index == 0); break;
            case 2: Patterns(options); break;
            case 3: Cadence(options); break;
            case 4: Follow(options); break;
            case 5: Timing(options); break;
        }
        if (options.Count == 0) Warn(TextOf(index == 3 ? "PickPattern" : index == 5 ? "PickFollow" : "Unavailable"));
        else menu.Show(TextOf(fields[index]), options, options.Count > 8);
    }

    private void Affixes(List<UiOptionMenuOption> options, bool opening)
    {
        string[] available = technique == null ? SpellV4Catalog.AffixOptions(draft.Basis) :
            KnightSpellV4.CanConduct(technique, motion) ? [SpellMaterialEffects.ConductionId] : [];
        foreach (string key in available.Union(draft.Affixes).Where(id => SpellV4Catalog.IsOpening(id) == opening))
        {
            bool active = draft.Affixes.Contains(key);
            options.Add(Option(Trait(key), () => Change(copy =>
            {
                var remaining = copy.Affixes.Where(id => id != key);
                if (!active && opening) remaining = remaining.Where(id => !SpellV4Catalog.IsOpening(id));
                if (!active && SpellV4Catalog.IsFlight(key)) remaining = remaining.Where(id => !SpellV4Catalog.IsFlight(id));
                copy.Affixes = (active ? remaining : remaining.Append(key)).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            }), active));
        }
    }

    private void Patterns(List<UiOptionMenuOption> options)
    {
        if (draft.Cadence.HasValue || draft.Arrangement != null)
            options.Add(Option(TextOf("Remove"), () => SetCadence(null)));
        var patterns = technique == null ? SpellV4Catalog.ArrangementOptions(draft.Basis) : KnightSpellV4.Cadences(technique, motion, null);
        foreach (var pattern in patterns)
        {
            string label = Detail("layout." + pattern.Layout);
            if (pattern.Layout == SpellV4Layout.Route) label += pattern.Extent > 0 ? " ↗" : " ↘";
            options.Add(Option(label, () => SetCadence(pattern), draft.Cadence?.Layout == pattern.Layout));
        }
    }

    private void SetCadence(SpellV4Cadence? value) => Change(copy =>
    {
        copy.Arrangement = null;
        copy.Cadence = value;
        if (!copy.IsKnight) copy.Rules = 3;
    });

    private void Cadence(List<UiOptionMenuOption> options)
    {
        if (draft.Cadence is not { } beat) return;
        void Adjust(string key, int step)
        {
            var nextBeat = beat;
            if (key == "Interval") nextBeat.Interval += step;
            else if (key == "Duration") nextBeat.Duration += step;
            else nextBeat.Extent += step;
            options.Add(Option(TextOf(key) + $" {step:+0;-0}", () => SetCadence(nextBeat)));
        }
        if (beat.Layout != SpellV4Layout.Tempo)
        {
            Adjust("Interval", -40); Adjust("Interval", 40);
            Adjust("Duration", -160); Adjust("Duration", 160);
            if (technique == null && beat.Mode is SpellArrangementMode.Spread or SpellArrangementMode.Ring)
                options.Add(Option(TextOf(beat.Together ? "Sequence" : "Together"), () =>
                {
                    beat.Together = !beat.Together;
                    SetCadence(beat);
                }));
        }
        if (beat.Extent != 0)
        {
            int step = beat.Layout == SpellV4Layout.Tempo ? 10 : 1;
            Adjust("Extent", -step); Adjust("Extent", step);
        }
    }

    private void Follow(List<UiOptionMenuOption> options)
    {
        if (draft.Follow != null) options.Add(Option(TextOf("Remove"), () => Attach(null, SpellEventKind.None)));
        var events = technique != null ? KnightSpellV4.Results(technique, motion) :
            RecipeComposer.AvailableEvents(compiled?.Recipe ?? SpellV4Catalog.RecipeFor(draft.Basis));
        foreach (var result in SpellV4Catalog.IndividualResults(events))
            options.Add(Option(Detail("on." + result), () => PickFollow(result), draft.On == result));
    }

    private void PickFollow(SpellEventKind result)
    {
        selectedResult = result;
        candidates.Clear();
        var ids = SpellV4Catalog.Recipes.Select(pair => pair.Definition.Id)
            .Concat(SpellV4Creations.Registered.Where(item => item.Knight == null).Select(item => item.Id));
        foreach (string id in ids)
        {
            var rule = SpellV4Catalog.ResultFollow(id, result);
            if (rule == null || technique != null && rule.RequireDirection && !KnightSpellV4.HasDirection(result)) continue;
            candidates.Add(id);
        }
        fieldsPanel.gameObject.SetActive(false);
        followMenu.Show();
        followCatalog.Reset();
    }

    private void CloseFollow()
    {
        if (!followMenu.Panel.activeSelf) return;
        followMenu.Hide();
        fieldsPanel.gameObject.SetActive(true);
        followCatalog.Clear(true);
        candidates.Clear();
    }

    private static string Variant(string id)
    {
        if (SpellV4Creations.Find(id) == null) return "";
        var info = new SpellV4Summary(id);
        string label = info.Affixes == null ? "" : string.Join(" · ", info.Affixes.Values);
        return info.Follow == null ? label : label + " → " + info.Follow;
    }

    private UiJournalCatalog<string>.Face FollowFace(string id)
    {
        SpellV4Catalog.TryGet(id, out var spell);
        string variant = Variant(id);
        return new(SkillIcons.For(id,followCatalog.IconSize) ?? UiResources.GetSprite("cultiway/icons/" + spell.Icon) ?? UiResources.GetSprite(UiIcons.Spell),
            SpellName(id), variant.Length > 0 ? variant : $"{JournalInspection.T("Resource")} {spell.Cost:0.##}",
            draft.Follow == id ? "+" : null);
    }

    private void FilterFollow() => followCatalog.Bind(candidates.Where(id => followCatalog.Query.Length == 0 ||
        followCatalog.Matches(SpellName(id)) || followCatalog.Matches(Variant(id))),
        Detail("on." + selectedResult) + " · " + TextOf("Follow"), JournalInspection.T("NoMatch"));

    private void Attach(string id, SpellEventKind result) => Change(copy =>
    {
        copy.Follow = id;
        copy.On = result;
        copy.AutoFollow = id != null;
        copy.DirectionalFollow = false;
        copy.DamageFrequency = result == SpellEventKind.Damage ? SpellDamageFrequency.First : SpellDamageFrequency.Legacy;
        copy.Imprint = ImprintTiming.Default;
    });

    private void Timing(List<UiOptionMenuOption> options)
    {
        if (draft.On == SpellEventKind.Damage)
        {
            foreach (var frequency in new[] { SpellDamageFrequency.First, SpellDamageFrequency.FirstPerTarget, SpellDamageFrequency.Every })
                options.Add(Option(TextOf(frequency.ToString()), () => Change(copy => copy.DamageFrequency = frequency),
                    frequency == draft.DamageFrequency));
        }
        else if (draft.On == SpellEventKind.StatusApplied && draft.AutoFollow && !draft.IsKnight &&
                 SpellV4Catalog.RecipeFor(draft.Follow)?.Source?.Kind == SpellSourceKind.Imprint)
        {
            foreach (ImprintTiming timing in Enum.GetValues(typeof(ImprintTiming)))
                options.Add(Option(timing == ImprintTiming.Default ? TextOf("Default") : Detail("imprint." + timing),
                    () => Change(copy => copy.Imprint = timing), timing == draft.Imprint));
        }
    }
}
