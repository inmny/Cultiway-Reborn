using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.KnightCombat;
using Cultiway.Core;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Components;
using Cultiway.UI.Components;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using static Cultiway.UI.UiJournal;
using static Cultiway.UI.Components.JournalInspection;

namespace Cultiway.UI.CreatureInfoPages;

/// <summary>人物所学、外物授予和已掌握的构造共用一册。仅选中条目持有演武。</summary>
public sealed class SkillPage : MonoBehaviour, IWorldBoundCreatureInfoPage, IJournalReading
{
    /// <summary>同一术式可能有不同授予来源，实体只保留到人物解绑。</summary>
    private sealed class Learned
    {
        internal Entity Skill;
        internal string Key, Title, Origin, Summary, Search, Construction;
        internal bool Technique, Created;
    }

    /// <summary>法术、战技按出手方式筛选，自创同时包含两类。</summary>
    private readonly List<Learned> entries = new();
    private readonly Tab[] filters = new Tab[4];
    private UiJournalCatalog<Learned> catalog;
    private Actor actor;
    private int category;
    private static JournalInspection Inspection => WindowNewCreatureInfo.Inspection;

    /// <summary>目录独占右页，省去仅含一个标签的章栏。</summary>
    public static void Setup(CreatureInfoPage page)
    {
        var view = page.gameObject.AddComponent<SkillPage>();
        var root = (RectTransform)page.transform;
        string[] names = { "All", "Spell", "Technique", "Created" };
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            view.filters[i] = new Tab(root, names[i], 10 + 60 * i, 1, 58, 25, null, () => view.Select(index));
        }
        view.catalog = new UiJournalCatalog<Learned>(root, "Learned", item => item.Key, Face, view.Filter,
            view.Preview, view.Preview, () => Inspection.Close(), learned: true);
    }

    /// <summary>从当前人物重新取数，保留手工构造的改造入口和授予说明。</summary>
    public static void Show(CreatureInfoPage page, Actor actor) => page.GetComponent<SkillPage>().Bind(actor);

    /// <summary>阅读位置只保存分类、查询和选中键。</summary>
    public Action Remember()
    {
        var previous = category;
        var point = catalog.Capture();
        return () =>
        {
            if (!isActiveAndEnabled) return;
            category = previous;
            catalog.Restore(point);
        };
    }

    private void Bind(Actor unit)
    {
        if (actor != unit) ClearWorldBinding();
        actor = unit;
        entries.Clear();
        var owner = unit.GetExtend();
        foreach (var skill in owner.GetLearnedSkillsInOrder()) Add(skill, null);
        foreach (var entry in ConstructionEditing.Access.List(owner))
        {
            string name = string.IsNullOrEmpty(entry.Name) ? "Cultiway.Construction.Unnamed".Localize() : LMTools.GetOrKey(entry.Name);
            entries.Add(new Learned
            {
                Title = name, Construction = entry.Id, Key = "build/" + entry.Id, Search = name, Created = true,
                Summary = string.Format("Cultiway.Construction.ActorDetail".Localize(), entry.Revision, entry.Forms)
            });
        }
        using var granted = new ListPool<SourceGrantedSkillPresentation>();
        SourceGrantedSkillService.Collect(owner, granted);
        foreach (var item in granted)
            Add(item.SkillContainer, string.IsNullOrEmpty(item.DetailLocaleKey) ? ActorOverview.T("Innate") : item.DetailLocaleKey.Localize());
        string focus = WindowNewCreatureInfo.SkillFocus;
        if (focus == null) Filter();
        else
        {
            category = 0;
            catalog.Restore(new UiJournalCatalog<Learned>.Position("", focus, 0, false));
        }
    }

    /// <summary>人物命名和术式原名都能检索，效果来自已编译的同一份设计。</summary>
    private void Add(Entity entity, string origin)
    {
        if (entity.IsNull || !entity.TryGetComponent(out SkillContainer skill)) return;
        bool technique = entity.TryGetComponent(out SpecializedActiveAbility special) && special.ProviderId == KnightTechniqueAbilityProvider.ProviderId;
        string id = technique ? special.EntryId : skill.SkillEntityAssetID;
        var version = SpellV4Creations.Find(id);
        string name = entity.HasName ? entity.Name.value : LMTools.GetOrKey(skill.Asset?.NamingBaseKey ?? id);
        string summary = origin;
        string search = name + " " + origin;
        if (technique)
        {
            var move = version?.Knight?.Technique;
            if (move != null || KnightTechniqueCatalog.TryGet(id, out move))
            {
                summary ??= $"{T("Vigor")} {version?.Knight?.Cost ?? move.VigorCost:0.##}";
                search += " " + move.ResolveName();
            }
        }
        else if (SpellV4Catalog.TryGet(id, out var spell))
        {
            var element = SpellV4Catalog.ResolveElement(SpellV4Catalog.RecipeFor(id)).GetName();
            search += " " + element + " " + LMTools.GetOrKey(spell.Label);
            summary ??= $"{element} · {T("Resource")} {spell.Cost:0.##}";
        }
        if (version != null)
        {
            var description = new SpellV4Summary(id);
            if (description.Affixes != null) search += " " + string.Join(" ", description.Affixes.Values);
            search += " " + description.Follow;
        }
        entries.Add(new Learned { Skill = entity, Origin = origin, Title = name, Key = entity.Id.ToString(),
            Summary = summary ?? T("Spell"), Search = search, Technique = technique, Created = version != null });
    }

    /// <summary>只为当前页读取图标和悬停提示。</summary>
    private static UiJournalCatalog<Learned>.Face Face(Learned item)
    {
        if (item.Construction != null) return new(UiResources.GetSprite(UiIcons.Edit), item.Title, item.Summary);
        var skill = item.Skill;
        return new(SkillTooltip.DisplayIcon(skill.GetComponent<SkillContainer>()), item.Title, item.Summary,
            item.Created ? T("SealMark") : null, UiTheme.Current.Ink.Gold,
            button => { if (!skill.IsNull) SkillTooltip.Show(button, skill); });
    }

    private void Select(int index)
    {
        category = index;
        catalog.Reset();
    }

    private void Filter()
    {
        for (int i = 0; i < filters.Length; i++)
        {
            filters[i].Text.text = T(filters[i].Button.name);
            filters[i].Select(category == i);
        }
        catalog.Bind(entries.Where(item => catalog.Matches(item.Search) && (category switch
        {
            1 => !item.Technique && item.Construction == null,
            2 => item.Technique,
            3 => item.Created,
            _ => true
        })), T("Search"), T("NoMatch"));
    }

    /// <summary>手工构造继续进入原编辑器，术式与战技在原地换演。</summary>
    private void Preview(Learned item)
    {
        Inspection.SelectSpell(item, () =>
        {
            if (item.Construction == null) Inspection.ShowSkill(item.Skill, item.Origin);
            else Inspection.ShowConstruction(item.Title, item.Summary, item.Construction, actor);
        });
    }

    /// <summary>换人或换世界后释放目录和提示所持有的实体。</summary>
    public void ClearWorldBinding()
    {
        actor = null;
        category = 0;
        catalog.Clear(true);
        entries.Clear();
    }
}
