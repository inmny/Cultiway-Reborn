using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Abstract;
using Cultiway.Const;
using Cultiway.Core;
using Cultiway.UI.CreatureInfoPages;
using Cultiway.UI.Components;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using NeoModLoader.api;
using NeoModLoader.api.attributes;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>页面按需保存阅读状态，返回时在当前人物的有效资料上恢复。</summary>
internal interface IJournalReading
{
    Action Remember();
}

public interface IWorldBoundCreatureInfoPage
{
    void ClearWorldBinding();
}

/// <summary>人物志的详情分组。新页面在登记处选择归属，首屏独立于扩展页。</summary>
public enum CreatureInfoSection { Overview, Practice, Spells, Items, Combat, Relations, Life }

public partial class WindowNewCreatureInfo : AbstractWideWindow<WindowNewCreatureInfo>
{
    private static readonly List<PageRegistration> _page_registrations = new();
    private static WindowNewCreatureInfo _instance;
    internal static Transform PageScrollbarTemplate { get; private set; }

    /// <summary>仅为确实访问过的详情创建内容，关闭时解除人物绑定。</summary>
    private readonly Dictionary<string, CreatureInfoPage> pages = new();
    private readonly List<PageRegistration> available = new();
    private readonly List<UiJournal.Tab> sections = new();
    private UiJournalChapters chapters;
    private readonly List<PageRegistration> choices = new();
    internal static Func<Actor, ActorProfile> ReadProfile;
    internal static Func<Actor, string> RecentEvent;
    private Actor actor;
    private ActorOverview overview;
    private ActorPortraitStage portrait;
    internal static RectTransform PortraitStage => (RectTransform)_instance.portrait.transform;
    internal static JournalInspection Inspection => _instance.inspection;
    private JournalInspection inspection;
    private PolygonGraph _armor_graph, _master_graph;
    private CreatureInfoSection section;
    private int selectedIndex;

    /// <summary>每个分组只声明一次名称和图标。</summary>
    private static readonly (CreatureInfoSection Key, string Id, string Icon)[] groups =
    {
        (CreatureInfoSection.Overview, "Overview", "iconTab"),
        (CreatureInfoSection.Practice, "Practice", "iconCultivation"),
        (CreatureInfoSection.Spells, "SkillPage", "world_tools/iconWanfaPavilion"),
        (CreatureInfoSection.Items, "Items", "world_tools/iconBaibaoPavilion"),
        (CreatureInfoSection.Combat, "Combat", "iconKnight"),
        (CreatureInfoSection.Relations, "Relations", "iconMasterApprentice"),
        (CreatureInfoSection.Life, "Life", "cultilog/log_cat_book")
    };

    public static void Show() => ScrollWindow.showWindow(WindowId);

    /// <summary>随身物品复用背包的装备、服药和归属复核。只为本次打开指定起始页。</summary>
    private static Actor inventoryOwner;
    internal static void ShowControlledInventory(Actor unit)
    {
        if (unit == null || unit.isRekt() || !ControllableUnit.isControllingUnit(unit) || ControllableUnit.count() != 1) return;
        SelectedUnit.clear();
        SelectedUnit.select(unit);
        inventoryOwner = unit;
        Show();
    }

    protected override void Init()
    {
        _instance = this;
        var context = UiWindowContext.Bind(BackgroundTransform);
        PageScrollbarTemplate = context.ScrollbarTemplate;
        UiWideWindowFit.Attach(BackgroundTransform);
        var layout = new UiJournal(context, UiVolume.Portrait);
        layout.Remember(CaptureReading);
        portrait = layout.Stage.gameObject.AddComponent<ActorPortraitStage>();
        portrait.Setup();
        BuildLinks(layout);
        overview = new ActorOverview(layout.Details, () => SelectSection(CreatureInfoSection.Spells),
            page => VisitChapter(page));
        var nav = layout.Navigation;
        float step = (nav.rect.width - 24) / groups.Length;
        float x = 12;
        foreach (var group in groups)
        {
            sections.Add(new UiJournal.Tab(nav, group.Id, x, 7, step - 3, 30,
                "cultiway/icons/" + group.Icon, () => SelectNavigation(group.Key)));
            x += step;
        }
        chapters = new UiJournalChapters(layout.Details, SelectPage);
        inspection = JournalInspection.Build(layout);
        RegisterPage(CreatureInfoSection.Practice, nameof(ElementRootPage), a => a.GetExtend().HasElementRoot(), ElementRootPage.Setup,
            ElementRootPage.Show, ElementRootPage.GetTitle);
        RegisterPage(CreatureInfoSection.Combat, nameof(StatusEffectPage), a => a.GetExtend().GetStatuses().Count > 0, StatusEffectPage.Setup,
            StatusEffectPage.Show);
        RegisterPage(CreatureInfoSection.Items, nameof(InventoryPage), a => a.GetExtend().GetItems().Any(), InventoryPage.Setup, InventoryPage.Show);
        RegisterPage(CreatureInfoSection.Relations, nameof(ForcePage), a => a.isAlive(), ForcePage.Setup, ForcePage.Show);

        RegisterPage(CreatureInfoSection.Combat, "Attributes", a => true, SetupGraphs, (_, a) => DrawGraphs(a.stats),
            _ => ActorOverview.T("Attributes"));
    }

    /// <summary>保留原有八项精通、抗性图和各元素的说明。</summary>
    private void SetupGraphs(CreatureInfoPage page)
    {
        _armor_graph = PolygonGraph.Instantiate(page.transform, pName: "Armor Graph");
        _armor_graph.SetSize(new Vector2(100, 120));
        _armor_graph.transform.localPosition = new Vector3(61, 0);
        _armor_graph.Setup("Cultiway.UI.ArmorGraph", 8, 0, UiJournal.Style.Jade * new Color(1,1,1,.55f),
            SpriteTextureLoader.getSprite("cultiway/special/Polygon8Background"),
            WorldboxGame.BaseStats.ArmorStats
                .Select(id => AssetManager.base_stats_library.get(id))
                .Select(x => new Tuple<Sprite, TooltipData>(SpriteTextureLoader.getSprite(x.icon), new TooltipData()
                {
                    tip_name = x.translation_key
                })).ToList());

        _master_graph = PolygonGraph.Instantiate(page.transform, pName: "Master Graph");
        _master_graph.SetSize(new Vector2(100, 120));
        _master_graph.transform.localPosition = new Vector3(-61, 0);
        _master_graph.Setup("Cultiway.UI.MasterGraph", 8, 0, UiJournal.Style.Jade * new Color(1,1,1,.55f),
            SpriteTextureLoader.getSprite("cultiway/special/Polygon8Background"),
            WorldboxGame.BaseStats.MasterStats
                .Select(id => AssetManager.base_stats_library.get(id))
                .Select(x => new Tuple<Sprite, TooltipData>(SpriteTextureLoader.getSprite(x.icon), new TooltipData()
                {
                    tip_name = x.translation_key
                })).ToList());
    }

    public static void RegisterPage(string id, Func<Actor, bool> condition, Action<CreatureInfoPage> setup_action,
                                    Action<CreatureInfoPage, Actor> show_action, Func<ActorExtend, string> title_resolver = null)
        => RegisterPage(CreatureInfoSection.Relations, id, condition, setup_action, show_action, title_resolver);

    /// <summary>在玩法入口就近声明分组，旧扩展不指定时归入关系。</summary>
    public static void RegisterPage(CreatureInfoSection section, string id, Func<Actor, bool> condition,
        Action<CreatureInfoPage> setup_action, Action<CreatureInfoPage, Actor> show_action,
        Func<ActorExtend, string> title_resolver = null)
    {
        if (section == CreatureInfoSection.Overview) throw new ArgumentException(nameof(section));
        _page_registrations.Add(new PageRegistration
        {
            section = section,
            id = id,
            condition = condition,
            setup_action = setup_action,
            show_action = show_action,
            title_resolver = title_resolver
        });
    }

    public override void OnNormalDisable() => ClearWorldBinding();
    internal static void ClearWorldState()
    {
        inventoryOwner = null;
        _instance?.ClearWorldBinding();
    }

    /// <summary>释放页面、物品、法术和原版肖像持有的对象。</summary>
    private void ClearWorldBinding()
    {
        trail.Clear();
        UnbindActor();
    }

    private void UnbindActor()
    {
        inspection?.Close();
        actor = null;
        available.Clear();
        choices.Clear();
        portrait?.Clear();
        overview?.Clear();
        foreach (var page in pages.Values)
        {
            page.gameObject.SetActive(false);
            foreach (var binding in page.GetComponents<MonoBehaviour>().OfType<IWorldBoundCreatureInfoPage>())
                binding.ClearWorldBinding();
        }
    }

    [Hotfixable]
    public override void OnNormalEnable()
    {
        trail.Clear();
        BindActor(SelectedUnit.unit);
        bool bag = actor == inventoryOwner && ControllableUnit.isControllingUnit(actor) && HasChapter(nameof(InventoryPage));
        inventoryOwner = null;
        if (bag) SelectSection(CreatureInfoSection.Items, nameof(InventoryPage));
        else SelectSection(CreatureInfoSection.Overview);
    }

    private void BindActor(Actor unit)
    {
        UnbindActor();
        actor = unit;
        if (actor == null || actor.isRekt()) return;
        foreach (var entry in _page_registrations)
            if (entry.condition(actor)) available.Add(entry);
        for (int i = 0; i < groups.Length; i++) sections[i].Text.text = ActorOverview.T(groups[i].Id);
        portrait.Bind(actor);
    }

    /// <summary>切换分组时直接打开第一个有效详情。</summary>
    private void SelectSection(CreatureInfoSection key, string pageId = null)
    {
        if (actor == null || actor.isRekt()) return;
        inspection.Close();
        section = key;
        portrait.SetPractice(key == CreatureInfoSection.Practice);
        RefreshLinks();
        choices.Clear();
        foreach (var entry in available)
            if (entry.section == key) choices.Add(entry);
        for (int i = 0; i < groups.Length; i++)
        {
            var group = groups[i].Key;
            sections[i].Select(group == key, group == CreatureInfoSection.Overview || available.Any(e => e.section == group));
        }
        bool home = key == CreatureInfoSection.Overview;
        overview.Root.gameObject.SetActive(home);
        selectedIndex = pageId == null ? 0 : Mathf.Max(0, choices.FindIndex(entry => entry.id == pageId));
        UpdatePage();
    }

    /// <summary>换装或服药后重新判定有效页，最后一件卸下时切回背包。</summary>
    internal static void ShowInventoryAfterChange()
    {
        var window = _instance;
        Actor unit = window.actor;
        if (unit == null || unit.isRekt()) return;
        string current = window.choices[window.selectedIndex].id;
        window.available.Clear();
        foreach (var entry in _page_registrations)
            if (entry.condition(unit)) window.available.Add(entry);
        if (!window.available.Any(entry => entry.id == current)) current = nameof(InventoryPage);
        window.portrait.SetArtifacts(unit, ReadProfile(unit).Artifacts);
        window.SelectSection(window.available.Any(e => e.section == CreatureInfoSection.Items)
            ? CreatureInfoSection.Items : CreatureInfoSection.Overview, current);
    }

    /// <summary>重新读取本页，保留当前分组与页码。</summary>
    public void UpdatePage()
    {
        if (actor == null || actor.isRekt()) return;
        if (section != CreatureInfoSection.Overview)
        {
            SelectPage(selectedIndex);
            return;
        }
        chapters.Hide();
        foreach (var page in pages.Values) page.gameObject.SetActive(false);
        var profile = ReadProfile?.Invoke(actor) ?? new ActorProfile();
        portrait.SetArtifacts(actor, profile.Artifacts);
        overview.Bind(actor, profile);
        UiInkVolume.Turn(overview.Root);
    }

    /// <summary>切换同组详情，内容继续走原有注册回调。</summary>
    private void SelectPage(int index)
    {
        if (actor == null || actor.isRekt() || index < 0 || index >= choices.Count) return;
        selectedIndex = index;
        chapters.Show(index, choices.Count, i => choices[i].title_resolver?.Invoke(actor.GetExtend()) ?? choices[i].id.Localize());
        RectTransform pageHost = chapters.Content;
        var selected = choices[index];
        foreach (var page in pages.Values) page.gameObject.SetActive(false);
        if (!pages.TryGetValue(selected.id, out var target))
        {
            target = CreatureInfoPage.Instantiate(pageHost, pName: selected.id);
            selected.setup_action?.Invoke(target);
            pages.Add(selected.id, target);
        }
        target.gameObject.SetActive(true);
        LayoutRebuilder.ForceRebuildLayoutImmediate(pageHost);
        selected.show_action?.Invoke(target, actor);
        UiInkVolume.BindPage(target.transform);
        UiInkVolume.Turn(pageHost);
    }

    [Hotfixable]
    private void DrawGraphs(BaseStats stats)
    {
        var armor_values = WorldboxGame.BaseStats.ArmorStats.Select(id => stats[id]).ToList();
        for (var i = 0; i < armor_values.Count; i++)
            armor_values[i] = -Mathf.Log10(Mathf.Min(1,
                1 - armor_values[i] / (armor_values[i] + DamageCalcHyperParameters.ArmorEffectDecay)));

        _armor_graph.Draw(armor_values, Mathf.Max(armor_values.Max(), 5));

        var master_values = WorldboxGame.BaseStats.MasterStats.Select(id => stats[id]).ToList();
        for (var i = 0; i < master_values.Count; i++) master_values[i] = Mathf.Log10(Mathf.Max(1, master_values[i]));

        _master_graph.Draw(master_values, Mathf.Max(master_values.Max(), 5));
    }

    private struct PageRegistration
    {
        public CreatureInfoSection             section;
        public string                          id;
        public Func<Actor, bool>               condition;
        public Action<CreatureInfoPage>        setup_action;
        public Action<CreatureInfoPage, Actor> show_action;
        /// <summary>
        /// 动态标题解析器。返回最终显示文本（已本地化）。为 null 时用 id 作为固定 locale key。
        /// 用于需要按上下文（如修炼体系）切换标题的页面。
        /// </summary>
        public Func<ActorExtend, string>       title_resolver;
    }
}
