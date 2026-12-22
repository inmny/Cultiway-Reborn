using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.UI.CreatureInfoPages;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI;

/// <summary>人物页可在原有小章、带独立展示的目录和全幅纸面之间选择。</summary>
public enum CreaturePageLayout { Chapter, Catalog, Spread }

/// <summary>总目录中的四列，列内的分组与章节按登记顺序显示。</summary>
public enum CreatureShelf { Self, Training, Belongings, Society }

public partial class WindowNewCreatureInfo
{
    /// <summary>底签按稳定名称记录，运行时分组号只在当前进程内使用。</summary>
    private sealed class Group(CreatureInfoSection key, string id, string icon, CreatureShelf shelf, int order)
    {
        internal readonly CreatureInfoSection Key = key;
        internal readonly string Id = id, Icon = icon;
        internal readonly CreatureShelf Shelf = shelf;
        internal readonly int Order = order;
    }
    /// <summary>首页和出厂书签。增加分组不改变玩家排好的位置。</summary>
    private static readonly List<Group> groups = new()
    {
        new(CreatureInfoSection.Overview, "Overview", "iconTab", CreatureShelf.Self, 0),
        new(CreatureInfoSection.Practice, "Practice", "iconCultivation", CreatureShelf.Training, 10),
        new(CreatureInfoSection.Spells, "SkillPage", "world_tools/iconWanfaPavilion", CreatureShelf.Training, 20),
        new(CreatureInfoSection.Items, "Items", "world_tools/iconBaibaoPavilion", CreatureShelf.Belongings, 10),
        new(CreatureInfoSection.Combat, "Combat", "iconKnight", CreatureShelf.Self, 10),
        new(CreatureInfoSection.Relations, "Relations", "iconMasterApprentice", CreatureShelf.Society, 10),
        new(CreatureInfoSection.Life, "Life", "cultilog/log_cat_book", CreatureShelf.Society, 20)
    };

    /// <summary>返回供 RegisterPage 使用的分组。名称使用 Cultiway.Profile 下的本地化键，图标相对 cultiway/icons。</summary>
    public static CreatureInfoSection RegisterSection(string id, string icon, CreatureShelf shelf, int order = 100)
    {
        if (string.IsNullOrWhiteSpace(id) || groups.Exists(g => g.Id == id)) throw new ArgumentException(nameof(id));
        var key = (CreatureInfoSection)groups.Count;
        groups.Add(new Group(key, id, icon, shelf, order));
        return key;
    }

    /// <summary>总览常驻，其余六位可以换成某个分组或其中一页。</summary>
    private const int Slots = 7, Rows = 7;
    private const string PinKey = "Cultiway.Journal.Pin.";
    /// <summary>本机常用签、目录和目录里待放到底栏的一签。</summary>
    private readonly (Group Group, string Chapter)[] pinned = new (Group, string)[Slots];
    private (Group Group, string Chapter) pendingPin;
    private Tab contents, editPins, resetPins;
    private InputField findPage;
    private UiJournal journal;
    private RectTransform directory;
    private Text directoryHeading;
    private bool editingPins;
    /// <summary>只记同一世界中上次阅读的人物和章节编号。</summary>
    private long lastPerson;
    private string lastChapter;
    /// <summary>每列单独翻页。某一列增长不挤动其他列。</summary>
    private sealed class Column
    {
        internal readonly List<(Group Group, string Chapter, string Label)> Entries = new();
        internal readonly Tab[] Buttons = new Tab[Rows];
        internal Text Heading;
        internal Tab Previous, Next;
        internal int Offset;
    }
    private readonly Column[] columns = new Column[Enum.GetValues(typeof(CreatureShelf)).Length];

    /// <summary>页面与全目录统一取名。</summary>
    private string ChapterTitle(PageRegistration entry) => entry.title_resolver?.Invoke(actor.GetExtend()) ?? entry.id.Localize();

    /// <summary>留出单独的目录签。底栏按槽位绑定，换人后保留位置。</summary>
    private void BuildNavigation(UiJournal layout)
    {
        for (int i = 0; i < Slots; i++)
        {
            int slot = i;
            sections.Add(new Tab(layout.Navigation, groups[i].Id, 10 + 70 * i, 7, 68, 30,
                "cultiway/icons/" + groups[i].Icon, () => ChooseSlot(slot)));
        }
        contents = new Tab(layout.Navigation, "Directory", 501, 7, 69, 30, "cultiway/icons/iconCraftMagicScroll", OpenDirectory);
    }

    /// <summary>章节下架时恢复对应的默认组，不把运行时人物写进偏好。</summary>
    private void LoadPins()
    {
        for (int i = 0; i < Slots; i++)
        {
            var name = PlayerPrefs.GetString(PinKey + i, "");
            var page = _page_registrations.Find(p => "page/" + p.id == name);
            var group = page.id != null ? groups.Find(g => g.Key == page.section) : groups.Find(g => "group/" + g.Id == name);
            pinned[i] = (group ?? groups[i], page.id);
        }
    }

    /// <summary>当前阅读页优先点亮精确书签，未固定的组在目录签上显示。</summary>
    private void RefreshNavigation()
    {
        var current = groups.Find(g => g.Key == section);
        string chapter = choices.Count > 0 ? choices[selectedIndex].id : null;
        int active = Array.IndexOf(pinned, (current, chapter));
        if (active < 0) active = Array.IndexOf(pinned, (current, (string)null));
        bool open = directory.gameObject.activeSelf;
        for (int i = 0; i < Slots; i++)
        {
            var (group, id) = pinned[i];
            var tab = sections[i];
            var page = available.Find(e => e.section == group.Key && (id == null || e.id == id));
            bool choosing = open && pendingPin.Group != null;
            tab.Button.name = id == null ? group.Id : "Pin_" + id;
            tab.SetIcon("cultiway/icons/" + group.Icon);
            tab.Text.text = id != null && page.id != null ? ChapterTitle(page) : ActorOverview.T(group.Id);
            tab.Select(!open && active == i, choosing ? i > 0 : i == 0 || page.id != null);
        }
        contents.SetIcon("cultiway/icons/" + (open || active >= 0 ? "iconCraftMagicScroll" : current.Icon));
        contents.Text.text = ActorOverview.T(open ? "Back" : active < 0 ? current.Id : "Directory");
        contents.Select(open || active < 0);
        for (int i = 0; i <= Slots; i++)
        {
            var tab = i == Slots ? contents : sections[i];
            if (compact)
            {
                UiTooltip.Set(tab.Button.gameObject, tab.Text.text, "");
                tab.Button.GetComponent<TipButton>().showOnClick = false;
            }
            else UiTooltip.Clear(tab.Button.gameObject);
        }
    }

    /// <summary>换签时交换已占用的位置，普通点按直接跳转。</summary>
    private void ChooseSlot(int slot)
    {
        if (pendingPin.Group == null)
        {
            var (group, page) = pinned[slot];
            SelectNavigation(group.Key, page);
            return;
        }
        if (slot == 0) return;
        int original = Array.IndexOf(pinned, pendingPin);
        if (original > 0) pinned[original] = pinned[slot];
        pinned[slot] = pendingPin;
        for (int i = 1; i < Slots; i++)
        {
            var (group, page) = pinned[i];
            PlayerPrefs.SetString(PinKey + i, page == null ? "group/" + group.Id : "page/" + page);
        }
        PlayerPrefs.Save();
        pendingPin = default;
        PopulateDirectory();
    }

    /// <summary>复用原尺寸宣纸和水墨笔触，遮挡底下的交互但保留当前阅读进度。</summary>
    private void BuildDirectory(UiJournal layout)
    {
        directory = Block(layout.Stage.parent, "Contents", 0, 0, 600, 277, Color.clear).rectTransform;
        directory.gameObject.AddComponent<RectMask2D>();
        Art(directory, "Paper", 0, 0, 600, 324, UiInk.Folder + "actor_paper").raycastTarget = true;
        Art(directory, "Mountains", 6, 7, 338, 270, UiInk.Sky).color = new Color(1, 1, 1, .13f);
        directoryHeading = Label(directory, "Heading", 26, 15, 202, 28, UiJournalStyle.Title, Style.Gold);
        editPins = new Tab(directory, "EditPins", 492, 16, 83, 26, null, () =>
        {
            editingPins = !editingPins;
            pendingPin = default;
            PopulateDirectory();
        });
        resetPins = new Tab(directory, "ResetPins", 412, 16, 76, 26, null, () =>
        {
            for (int i = 1; i < Slots; i++) PlayerPrefs.DeleteKey(PinKey + i);
            PlayerPrefs.Save();
            LoadPins();
            pendingPin = default;
            PopulateDirectory();
        });
        findPage = UiSearchField.Create(directory, "FindPage", "", "", 169, 25).Input;
        StyleSearch(findPage);
        Place((RectTransform)findPage.transform, 238, 16, 169, 25);
        findPage.onValueChanged.AddListener(_ =>
        {
            foreach (var column in columns) column.Offset = 0;
            PopulateDirectory();
        });
        Rule(directory, 22, 49, 556);
        for (int i = 0; i < columns.Length; i++)
        {
            var column = columns[i] = new Column();
            float x = 22 + i * 141;
            Art(directory, "HeadingInk", x, 56, 132, 23, UiInk.Wash);
            column.Heading = Label(directory, "Shelf", x + 23, 56, 86, 23, UiJournalStyle.Body, Style.Gold, TextAnchor.MiddleCenter);
            column.Heading.color = Style.Ivory;
            column.Previous = new Tab(directory, "Earlier", x, 56, 22, 23, null, () => TurnColumn(column, -Rows));
            column.Next = new Tab(directory, "Later", x + 110, 56, 22, 23, null, () => TurnColumn(column, Rows));
            column.Previous.Text.text = "<";
            column.Next.Text.text = ">";
            for (int row = 0; row < Rows; row++)
            {
                int index = row;
                var tab = column.Buttons[row] = new Tab(directory, "Entry", x, 81 + row * 27, 132, 26,
                    "cultiway/icons/iconTab", () => ChooseEntry(column.Entries[column.Offset + index]));
                tab.Button.gameObject.AddComponent<UiBoundPress>();
            }
        }
        directory.gameObject.SetActive(false);
    }

    /// <summary>打开目录时才解析章节名，翻页不会建立业务页。</summary>
    private void OpenDirectory()
    {
        if (directory.gameObject.activeSelf)
        {
            HideDirectory();
            RefreshNavigation();
            return;
        }
        Tooltip.hideTooltipNow();
        findPage.SetTextWithoutNotify("");
        foreach (var column in columns) column.Offset = 0;
        directory.gameObject.SetActive(true);
        inspection.Suspend(true);
        PopulateDirectory();
        UiInkVolume.Turn(directory);
    }

    /// <summary>恢复原有预览的暂停和倍速状态。</summary>
    private void HideDirectory()
    {
        if (directory == null || !directory.gameObject.activeSelf) return;
        directory.gameObject.SetActive(false);
        inspection.Suspend(false);
        editingPins = false;
        pendingPin = default;
        foreach (var column in columns) column.Entries.Clear();
    }

    /// <summary>按分类和显式顺序列出有效页，单页分组避免重复同一标题。</summary>
    private void PopulateDirectory()
    {
        directoryHeading.text = pendingPin.Group != null ? ActorOverview.T("ChoosePin") : actor.getName() + "  ·  " + ActorOverview.T("Directory");
        editPins.Text.text = ActorOverview.T(editingPins ? "FinishPins" : "EditPins");
        editPins.Select(editingPins);
        resetPins.Text.text = ActorOverview.T("ResetPins");
        resetPins.Button.gameObject.SetActive(editingPins);
        ((Text)findPage.placeholder).text = ActorOverview.T("FindPage");
        Place((RectTransform)findPage.transform, 238, 16, editingPins ? 169 : 249, 25);
        string query = findPage.text.Trim();
        for (int i = 0; i < columns.Length; i++)
        {
            columns[i].Entries.Clear();
            columns[i].Heading.text = ActorOverview.T("Shelf." + (CreatureShelf)i);
        }
        foreach (var group in groups.OrderBy(g => g.Order))
        {
            var list = columns[(int)group.Shelf].Entries;
            var pagesInGroup = available.FindAll(e => e.section == group.Key);
            if (group.Key != CreatureInfoSection.Overview && pagesInGroup.Count == 0) continue;
            string title = ActorOverview.T(group.Id);
            bool match = title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            if (match) list.Add((group, null, title));
            foreach (var page in pagesInGroup)
            {
                string name = ChapterTitle(page);
                if (name != title && (match || name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                    list.Add((group, page.id, name));
            }
        }
        if (columns.All(column => column.Entries.Count == 0)) directoryHeading.text = ActorOverview.T("NoPages");
        foreach (var column in columns) TurnColumn(column, 0);
        RefreshNavigation();
    }

    /// <summary>使用章名作为按下和松开时的身份，避免翻页误触。</summary>
    private void TurnColumn(Column column, int step)
    {
        column.Offset = Mathf.Clamp(column.Offset + step, 0, Math.Max(0, (column.Entries.Count - 1) / Rows * Rows));
        column.Previous.Button.gameObject.SetActive(column.Offset > 0);
        column.Next.Button.gameObject.SetActive(column.Offset + Rows < column.Entries.Count);
        for (int i = 0; i < Rows; i++)
        {
            var tab = column.Buttons[i];
            bool shown = column.Offset + i < column.Entries.Count;
            tab.Button.gameObject.SetActive(shown);
            if (!shown) continue;
            var (group, id, label) = column.Entries[column.Offset + i];
            bool selected = editingPins ? pendingPin == (group, id) : section == group.Key &&
                (id == null ? choices.Count == 0 || choices[selectedIndex].id == group.Id : choices[selectedIndex].id == id);
            tab.Button.name = "Open_" + (id ?? group.Id);
            tab.Button.GetComponent<UiBoundPress>().Bind(tab.Button.name);
            tab.Select(selected, !editingPins || group.Key != CreatureInfoSection.Overview);
            Slice(tab.Button.image, UiInk.Row);
            if (!selected) tab.Button.image.color = Color.clear;
            tab.Text.text = label;
            tab.SetIcon(id == null ? "cultiway/icons/" + group.Icon : UiInk.Gem, id == null ? 17 : 9);
            tab.Text.color = selected ? Style.Ivory : id == null ? UiTheme.Current.Ink.Gold : UiTheme.Current.Ink.Ivory;
            if (editingPins && Array.IndexOf(pinned, (group, id)) > 0) tab.Text.text += "  ★";
        }
    }

    /// <summary>编签时只改变偏好，平时用原有分组入口跳到具体章节。</summary>
    private void ChooseEntry((Group Group, string Chapter, string Label) item)
    {
        if (editingPins)
        {
            pendingPin = (item.Group, item.Chapter);
            PopulateDirectory();
        }
        else SelectNavigation(item.Group.Key, item.Chapter);
    }
}
