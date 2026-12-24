using Lessons = Cultiway.Content.Skills.ActionLessons;
using Cultiway.Content.KnightCombat;
using Cultiway.Core.Skills.Wanfa;
using Cultiway.Content.Libraries;
using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using static Cultiway.UI.Components.JournalInspection;

namespace Cultiway.UI.Components;

/// <summary>万法阁按页复用固定数量的图标。只在进入目录时读取本世界的成品。</summary>
internal sealed class SpellIndex
{
    private readonly JournalInspection inspection;
    private readonly Tab[] navigation;
    private sealed class SpellEntry
    {
        public BasicSpellDefinition Spell;
        public KnightTechniqueAsset Technique;
        public CompiledSpellV4 Variant;
        public string Name, Search, Summary;
        public string Id;
    }

    private readonly List<SpellEntry> entries = new();
    private readonly UiJournalCatalog<SpellEntry> catalog;
    private readonly Text subtitle;
    /// <summary>本机收藏按原术标识索引，不保存演武临时副本。</summary>
    private static WanfaPavilionService Library => WanfaPavilionService.Instance;
    private string category = "Basis";

    internal SpellIndex(UiJournal layout, Action export)
    {
        inspection = Build(layout);
        Tab Link(int index, string key, string icon, Action click) =>
            layout.Link(index, key, icon, () =>
            {
                if (inspection.gameObject.activeSelf) inspection.Browse();
                click();
            });
        navigation = new[]
        {
            Link(0, "Basis", UiIcons.Spell, () => Browse("Basis")),
            Link(1, "Technique", UiIcons.Equipped, () => Browse("Technique")),
            Link(2, "Created", "cultiway/icons/iconCultivation", () => Browse("Created")),
            Link(3, "Marked", null, () => Browse("Marked")),
            Link(4, "Designs", "cultiway/icons/skills/knight/repulse", () => Browse("Designs")),
            Link(5, "Favorites", UiIcons.Spell, () => Browse("Favorites")),
            Link(6, "Record", UiIcons.Save, export)
        };
        UiTooltip.Set(navigation[6].Button.gameObject, "Cultiway.PixelFx.Record", "Cultiway.PixelFx.RecordHint");
        Art(layout.Stage, "Inscription", 45, 240, layout.Stage.rect.width - 90, 26, UiInk.Wash);
        subtitle = Label(layout.Stage, "Category", 45, 240, layout.Stage.rect.width - 90, 26,
            UiJournalStyle.Title, Style.Gold, TextAnchor.MiddleCenter);
        subtitle.color = Style.Ivory;
        layout.Remember(() =>
        {
            string section = category;
            var point = catalog.Capture();
            return () => { Browse(section, false); catalog.Restore(point); };
        });
        catalog = new UiJournalCatalog<SpellEntry>(layout.Details, "Spell", entry => entry.Id, Describe,
            Filter, Show, Show, inspection.Close, ledger: true);
    }

    internal void Open(string id, bool technique)
    {
        foreach (var tab in navigation) tab.Text.text = T(tab.Button.name);
        if (id == null) Browse(category, false);
        else
        {
            string section = SpellV4Creations.Find(id) != null ? "Created" : technique ? "Technique" : "Basis";
            Browse(section, false, id);
        }
    }

    private void Browse(string section, bool reset = true, string focus = null)
    {
        entries.Clear();
        category = section;
        if (section is "Created" or "Marked")
        {
            foreach (var composition in SpellV4Creations.Registered)
            {
                if (composition.Definition != null) Add(composition.Definition, true);
                else if (composition.Knight != null) AddTechnique(composition.Knight.Technique, composition);
            }
        }
        if (section is "Technique" or "Marked")
        {
            foreach (var technique in KnightTechniqueCatalog.All) AddTechnique(technique, null);
        }
        if (section is "Basis" or "Marked")
            foreach (var entry in SpellV4Catalog.Recipes) Add(entry.Definition, false);
        if (section is "Designs" or "Favorites" or "Marked")
            foreach (var id in Lessons.Lessons)
            {
                bool martial = Lessons.Martial(id);
                if (section != "Marked" && martial != (section == "Designs")) continue;
                string name = LMTools.GetOrKey(Lessons.LessonName(id));
                entries.Add(new SpellEntry { Id = id, Name = name, Search = name,
                    Summary = T(martial ? "Designs" : "Favorites") });
            }
        if (section == "Marked") entries.RemoveAll(entry => !Library.Marked(entry.Id));
        ShowSection(null);
        if (focus != null) catalog.Restore(new UiJournalCatalog<SpellEntry>.Position("", focus, 0, true));
        else if (reset) catalog.Reset();
        else Filter();
    }

    /// <summary>展开构造或收藏时更新左边的选中签和下方题字，收起后回到原术式目录。</summary>
    internal void ShowSection(string section)
    {
        foreach (var tab in navigation) tab.Select(tab.Button.name == (section ?? category));
        subtitle.text = section == null ? $"{T(category)}  ·  {entries.Count}" : T(section);
    }

    private void Add(BasicSpellDefinition spell, bool created)
    {
        string name = LMTools.GetOrKey(spell.Label);
        string element = SpellV4Catalog.ResolveElement(SpellV4Catalog.RecipeFor(spell.Id)).GetName();
        string terms = name + " " + element + " " + SkillReading.Spell(spell.Id).Search;
        if (created)
        {
            var summary = new SpellV4Summary(spell.Id);
            if (summary.Affixes != null) terms += " " + string.Join(" ", summary.Affixes.Values);
            terms += " " + summary.Follow;
            string variant = summary.Affixes?.Values.FirstOrDefault() ?? summary.Follow;
            if (!string.IsNullOrWhiteSpace(variant)) name += " · " + variant;
        }
        entries.Add(new SpellEntry { Id = spell.Id, Spell = spell, Name = name, Search = terms,
            Summary = $"{element} · {T("Resource")} {spell.Cost:0.##}" });
    }

    private void AddTechnique(KnightTechniqueAsset technique, CompiledSpellV4 variant)
    {
        string name = technique.ResolveName();
        string terms = name + " " + T("Technique") + " " + SkillReading.Technique(technique,null,variant).Search;
        if (variant?.Design.Follow is { } id && SpellV4Catalog.TryGet(id, out var follow))
        {
            string result = LMTools.GetOrKey(follow.Label);
            terms += " " + result;
            name += " · " + result;
        }
        entries.Add(new SpellEntry { Id = variant?.Id ?? technique.id, Technique = technique, Variant = variant, Name = name, Search = terms,
            Summary = $"{T("Vigor")} {variant?.Knight.Cost ?? technique.VigorCost:0.##} · {technique.Cooldown:0.#}s" });
    }

    private void Filter() => catalog.Bind(entries.Where(entry => catalog.Matches(entry.Search)), T("Search"),
        entries.Count == 0 ? T(category == "Marked" ? "NoMarks" : "NoCreations") : T("NoMatch"));

    private static UiJournalCatalog<SpellEntry>.Face Describe(SpellEntry entry) => new(
        SkillIcons.For(entry.Id) ?? entry.Technique?.ResolveIcon() ?? (entry.Spell == null ? Lessons.Icon(entry.Id) : UiResources.GetSprite("cultiway/icons/" + entry.Spell.Icon)) ?? UiResources.GetSprite(UiIcons.Spell),
        entry.Name, entry.Summary, Library.Marked(entry.Id) ? "★" : null);

    private void Show(SpellEntry entry)
    {
        inspection.SelectSpell(entry, () =>
        {
            if (entry.Technique != null) inspection.ShowTechnique(entry.Technique, entry.Variant);
            else if (entry.Spell != null) inspection.ShowSpell(entry.Spell);
            else inspection.ShowLesson(entry.Id);
            inspection.IndexControls(entry.Id, entry.Spell != null, () =>
            {
                Library.ToggleBookmark(entry.Id);
                if (category == "Marked")
                {
                    entries.Remove(entry);
                    ShowSection(null);
                }
                Filter();
            });
            string group = entry.Variant?.Design.WeaponGroup ?? entry.Technique?.WeaponGroup ?? entry.Technique?.Style.WeaponGroups.FirstOrDefault();
            if (entry.Spell != null || entry.Technique?.ActiveUse?.ConstructionFor(group)?.Body != null)
                inspection.OfferEdit(() => WindowSpellWorkshop.Open(entry.Id, group));
            var basis = SpellV4Creations.DesignOf(entry.Id)?.Basis;
            if (basis != null && SpellV4Catalog.TryGet(basis, out var root))
                inspection.Prepend(new[] { (T("Basis"), LMTools.GetOrKey(root.Label)) });
        });
    }

    internal void Clear(bool forget = false)
    {
        inspection.Close();
        catalog.Clear(forget);
        entries.Clear();
        if (forget) category = "Basis";
    }
}
