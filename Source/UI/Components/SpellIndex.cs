using Cultiway.Content.KnightCombat;
using Cultiway.Content.Libraries;
using System;
using System.Collections.Generic;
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
    private readonly List<(BasicSpellDefinition Spell, KnightTechniqueAsset Technique, CompiledSpellV4 Variant, string Name, string Search)> entries = new();
    private readonly List<int> matches = new();
    private readonly Image[] icons = new Image[12];
    private readonly Text[] names = new Text[12];
    private readonly InputField search;
    private readonly Text page, subtitle, empty;
    private readonly Button previous, next;
    private int offset;

    internal SpellIndex(UiJournal layout, Action designs, Action library, Action export)
    {
        inspection = Build(layout);
        Tab Link(int index, string key, string icon, Action click) =>
            new(layout.Navigation, key, 5, 42 + index * UiJournalStyle.NavigationStep, 84, 30, icon,
                () =>
                {
                    inspection.Close();
                    click();
                });
        navigation = new[]
        {
            Link(0, "Basis", UiIcons.Spell, () => Browse(false)),
            Link(1, "Created", "cultiway/icons/iconCultivation", () => Browse(true)),
            Link(2, "Designs", UiIcons.Edit, designs),
            Link(3, "Favorites", UiIcons.Favorite, library),
            Link(4, "Record", UiIcons.Save, export)
        };
        UiTooltip.Set(navigation[4].Button.gameObject, "Cultiway.PixelFx.Record", "Cultiway.PixelFx.RecordHint");
        Art(layout.Stage, "Inscription", 0, 212, layout.Stage.rect.width, 29, UiResources.Inscription);
        subtitle = Label(layout.Stage, "Category", 45, 212, layout.Stage.rect.width - 90, 29,
            UiJournalStyle.Title, Style.Gold, TextAnchor.MiddleCenter);
        var host = layout.Details;
        search = UiSearchField.Create(host, "Search", "", "", 230, 23).Input;
        StyleSearch(search);
        Place((RectTransform)search.transform, 15, 10, 230, 23);
        search.onValueChanged.AddListener(Filter);
        Rule(host, 15, 40, 230);
        empty = Label(host, "Empty", 10, 87, 240, 50, UiJournalStyle.Body, Style.Muted, TextAnchor.MiddleCenter);
        for (int i = 0; i < icons.Length; i++)
        {
            int slot = i;
            var cell = Block(host, "Spell" + i, 10 + (i % 4) * 60, 47 + (i / 4) * 56, 60, 55, Color.clear);
            Action(cell, () =>
            {
                var entry = entries[matches[offset + slot]];
                if (entry.Technique != null) inspection.ShowTechnique(entry.Technique, entry.Variant);
                else inspection.ShowSpell(entry.Spell);
            });
            Art(cell.transform, "Socket", 12, 0, 36, 36, UiResources.Socket);
            icons[i] = Block(cell.transform, "Icon", 17, 5, 26, 26, Color.white);
            icons[i].preserveAspect = true;
            names[i] = Label(cell.transform, "Name", 0, 36, 60, 18, UiJournalStyle.Caption, Style.Ivory, TextAnchor.MiddleCenter);
        }
        previous = new Tab(host, "Previous", 15, 219, 56, 30, null, () => Render(offset - icons.Length)).Button;
        next = new Tab(host, "Next", 189, 219, 56, 30, null, () => Render(offset + icons.Length)).Button;
        previous.GetComponentInChildren<Text>(true).text = "<";
        next.GetComponentInChildren<Text>(true).text = ">";
        page = Label(host, "Page", 74, 219, 112, 30, UiJournalStyle.Body, Style.Gold, TextAnchor.MiddleCenter);
    }

    internal void Open()
    {
        ((Text)search.placeholder).text = T("Search");
        foreach (var tab in navigation) tab.Text.text = T(tab.Button.name);
        Browse(false);
    }

    private void Browse(bool created)
    {
        entries.Clear();
        if (created)
        {
            foreach (var composition in SpellV4Creations.Registered)
            {
                if (composition.Definition != null) Add(composition.Definition, true);
                else if (composition.Knight != null) AddTechnique(composition.Knight.Technique, composition);
            }
        }
        else
        {
            foreach (var entry in SpellV4Catalog.Recipes) Add(entry.Definition, false);
            foreach (var technique in KnightTechniqueCatalog.All) AddTechnique(technique, null);
        }
        category = created ? "Created" : "Basis";
        ShowSection(null);
        search.SetTextWithoutNotify("");
        Filter("");
    }

    private string category;

    /// <summary>展开构造或收藏时更新左边的选中签和下方题字，收起后回到原术式目录。</summary>
    internal void ShowSection(string section)
    {
        if (category == null) return;
        foreach (var tab in navigation) tab.Select(tab.Button.name == (section ?? category));
        subtitle.text = section == null ? $"{T(category)}  ·  {entries.Count}" : T(section);
    }

    private void Add(BasicSpellDefinition spell, bool created)
    {
        string name = LMTools.GetOrKey(spell.Label);
        string terms = name + " " + SpellV4Catalog.ResolveElement(SpellV4Catalog.RecipeFor(spell.Id)).GetName();
        if (created)
        {
            var summary = new SpellV4Summary(spell.Id);
            if (summary.Affixes != null) terms += " " + string.Join(" ", summary.Affixes.Values);
            terms += " " + summary.Follow;
        }
        entries.Add((spell, null, null, name, terms));
    }

    private void AddTechnique(KnightTechniqueAsset technique, CompiledSpellV4 variant)
    {
        string name = technique.ResolveName();
        string terms = name + " " + T("Technique");
        if (variant?.Design.Follow is { } id && SpellV4Catalog.TryGet(id, out var follow))
            terms += " " + LMTools.GetOrKey(follow.Label);
        entries.Add((null, technique, variant, name, terms));
    }

    private void Filter(string query)
    {
        string term = query.Trim();
        matches.Clear();
        for (int i = 0; i < entries.Count; i++)
            if (entries[i].Search.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) matches.Add(i);
        Render(0);
    }

    private void Render(int first)
    {
        offset = first;
        for (int i = 0; i < icons.Length; i++)
        {
            bool shown = first + i < matches.Count;
            var cell = icons[i].transform.parent.gameObject;
            cell.SetActive(shown);
            UiTooltip.Clear(cell);
            if (!shown) continue;
            var entry = entries[matches[first + i]];
            icons[i].sprite = entry.Technique != null ? entry.Technique.ResolveIcon() : UiResources.GetSprite("cultiway/icons/" + entry.Spell.Icon) ?? UiResources.GetSprite(UiIcons.Spell);
            names[i].text = entry.Name;
            UiTooltip.Set(cell, entry.Name, entry.Search);
            cell.GetComponent<TipButton>().showOnClick = false;
        }
        previous.interactable = offset > 0;
        next.interactable = offset + icons.Length < matches.Count;
        page.text = matches.Count == 0 ? "" : $"{1 + offset / icons.Length} / {(matches.Count + icons.Length - 1) / icons.Length}";
        empty.text = matches.Count == 0 ? T("NoMatch") : "";
    }

    internal void Clear()
    {
        inspection.Close();
        matches.Clear();
        entries.Clear();
        foreach (var icon in icons) UiTooltip.Clear(icon.transform.parent.gameObject);
    }
}
