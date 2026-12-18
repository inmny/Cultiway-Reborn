using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.KingdomPolicies;
using Cultiway.Content.VillageMilitary;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.Content.UI.VillageDuties.WindowVillageDuties;

namespace Cultiway.Content.UI.VillageDuties;

/// <summary>国家军制中的阵图编辑器。保存、设为草稿和临时下令相互独立。</summary>
internal sealed class FormationEditor
{
    /// <summary>当前指针操作。</summary>
    private enum Tool { Paint, Select, Move, Copy }
    /// <summary>所属弹窗和用于选择模板的下一级菜单。</summary>
    private readonly UiModal modal;
    /// <summary>搜索本国阵图。</summary>
    private readonly UiOptionMenu library;
    /// <summary>选择阵图期间阻止鼠标穿透到画布。</summary>
    private readonly CanvasGroup editorGroup;
    /// <summary>将副本放入军制草稿的动作。</summary>
    private readonly Action<FormationTemplate> use;
    /// <summary>可交互阵图。</summary>
    private readonly FormationCanvas canvas;
    /// <summary>保存名称。</summary>
    private readonly InputField name;
    /// <summary>目标、每格含义、人数和操作反馈。</summary>
    private readonly Text title, legend, counts, hint;
    /// <summary>队、营和团的层级入口。</summary>
    private readonly Button[] tabs = new Button[3];
    /// <summary>当前层高亮。</summary>
    private readonly UiSegmentedTabs levels = new();
    /// <summary>列数、行数和间隔。</summary>
    private readonly Text[] measures = new Text[3];
    /// <summary>十种个人画笔。</summary>
    private readonly Button[] brushes = new Button[10];
    /// <summary>营团层的下级阵图画笔和两个面板。</summary>
    private readonly FormationTemplate[] units = new FormationTemplate[3];
    /// <summary>只在单兵层显示的两行画笔。</summary>
    private readonly GameObject[] soldierRows = new GameObject[2];
    /// <summary>上层通过搜索选择下级模板。</summary>
    private readonly Button choose, create, close;
    /// <summary>双击逐级进入时，保留上级图和落点。</summary>
    private readonly Stack<(FormationTemplate parent, int level, int slot, string name, int historyStart)> parents = new();
    /// <summary>切换框选和落笔。</summary>
    private readonly Button select, undo, save, deploy, draft;
    /// <summary>加载按钮显示选用的阵图。</summary>
    private readonly Button load;
    /// <summary>窗口绑定的村庄和国家。</summary>
    private long cityId, kingdomId;
    /// <summary>接管目标和当前编辑层。</summary>
    private int scope, unitId, level;
    /// <summary>正在编辑的独立阵图。</summary>
    private FormationTemplate template;
    /// <summary>每次撤销恢复对应层，连续拖动合并为一笔。</summary>
    private readonly List<(int level, FormationLayer layer)> history = new();
    /// <summary>当前操作。</summary>
    private Tool tool;
    /// <summary>框选起点和当前画笔。</summary>
    private int startX, startY, brush = 1;
    /// <summary>移动落点后的后续拖动不继续绘制。</summary>
    private bool placed;
    /// <summary>一笔首次改动时记录旧图。</summary>
    private FormationLayer before;
    /// <summary>当前编辑层。</summary>
    private FormationLayer Board => template.Layers[level];
    /// <summary>每次提交前重新检查村庄归属。</summary>
    private City City => World.world?.cities?.get(cityId) is { } c && c.isAlive() && c.kingdom?.id == kingdomId ? c : null;

    /// <summary>一次建立画布、编辑工具和底部操作区。</summary>
    internal FormationEditor(Transform parent, CanvasGroup owner, Transform scrollbar, Action<FormationTemplate> useDraft)
    {
        use = useDraft;
        var m = UiTheme.Current.Metrics;
        var frame = UiWindowFrame.CreateContentSize(parent, "FormationEditor", 544, 310, m.SpacingLg);
        editorGroup = frame.Content.gameObject.AddComponent<CanvasGroup>();
        library = new UiOptionMenu(parent, editorGroup, scrollbar, new UiOptionMenuConfig {
            PanelWidth = 332, SearchThreshold = 0, CloseText = T("Close"), CloseTooltipTitle = "Cultiway.Village.Close",
            CloseTooltipDescription = "Cultiway.Village.Close", SearchPlaceholder = T("Custom.Search"), EmptyText = T("None") });
        var body = UiLayout.Create(frame.Content, "Body", false, 544, 310, m.SpacingSm).transform;
        var header = UiLayout.Create(body, "Header", true, 544, m.ControlMedium, m.SpacingSm).transform;
        title = UiElements.CreateText(header, "Target", "", 144, m.ControlMedium, 8);
        name = UiElements.CreateInput(header, "Name", "", T("Custom.Name"), 124, m.ControlMedium);
        name.characterLimit = 24;
        name.lineType = InputField.LineType.SingleLine;
        name.textComponent.supportRichText = false;
        load = ActionButton(header, "Library", 124, OpenLibrary);
        save = ActionButton(header, "Save", 72, Save);
        create = ActionButton(header, "New", 64, () =>
        {
            if (parents.Count > 0) ReturnToParent(true);
            else Load(new FormationTemplate());
        });

        var middle = UiLayout.Create(body, "Workbench", true, 544, 254, m.SpacingMd).transform;
        var surface = new GameObject("Grid", typeof(RectTransform), typeof(CanvasRenderer), typeof(FormationCanvas));
        surface.transform.SetParent(middle, false);
        UiLayout.SetSize(surface.transform, 254, 254);
        canvas = surface.GetComponent<FormationCanvas>();
        canvas.Stroke = Stroke;
        canvas.OpenUnit = OpenUnit;
        var tools = UiLayout.Create(middle, "Tools", false, 284, 254, m.SpacingSm).transform;
        Transform Row(string key) => UiLayout.Create(tools, key, true, 284, m.ControlSmall, m.SpacingSm).transform;
        var levelRow = Row("Levels");
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            tabs[i] = ActionButton(levelRow, "Level" + i, 92, () => Switch(index));
            levels.Add(tabs[i]);
        }
        legend = UiElements.CreateText(tools, "Legend", "", 284, 16, 8);
        choose = ActionButton(tools, "Choose", 284, ChooseUnit);
        for (int row = 0; row < 2; row++)
        {
            var line = Row("Brushes" + row);
            soldierRows[row] = line.gameObject;
            for (int i = 1; i <= 5; i++)
            {
                int kind = row * 5 + i;
                var button = brushes[kind - 1] = ActionButton(line, "Brush", 53, () =>
                {
                    brush = kind;
                    Switch(0);
                });
                var label = button.GetComponentInChildren<Text>(true);
                label.text = VillageFormationPreview.KindName(kind);
                label.color = VillageFormationPreview.Colors[kind];
            }
        }
        var sizes = Row("Dimensions");
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            ActionButton(sizes, "Less", 20, () => Resize(index, -1));
            measures[i] = UiElements.CreateText(sizes, "Measure" + i, "", 44, m.ControlSmall, 7, TextAnchor.MiddleCenter);
            ActionButton(sizes, "More", 20, () => Resize(index, 1));
        }
        var edits = Row("Tools");
        select = ActionButton(edits, "Select", 53, () =>
        {
            bool paint = tool != Tool.Paint;
            Switch(level);
            if (!paint) { tool = Tool.Select; Redraw(); }
        });
        ActionButton(edits, "Move", 53, () => TransformSelection(FormationEdit.Move));
        ActionButton(edits, "Copy", 53, () => TransformSelection(FormationEdit.Copy));
        ActionButton(edits, "Mirror", 53, () => TransformSelection(FormationEdit.Mirror));
        ActionButton(edits, "Rotate", 53, () => TransformSelection(FormationEdit.Rotate));
        counts = UiElements.CreateText(tools, "Counts", "", 284, 54, 8, TextAnchor.UpperLeft);
        hint = UiElements.CreateText(tools, "Hint", "", 284, 36, 8, TextAnchor.UpperLeft);

        var footer = UiLayout.Create(body, "Actions", true, 544, m.ControlMedium, m.SpacingSm).transform;
        undo = ActionButton(footer, "Undo", 70, Undo);
        var clear = ActionButton(footer, "Clear", 76, ClearLayer);
        UiStateStyle.ApplyVisual(clear, UiControlState.Destructive);
        draft = ActionButton(footer, "Draft", 150, () => Submit(false));
        deploy = ActionButton(footer, "Deploy", 144, () => Submit(true));
        close = ActionButton(footer, "Close", 88, () =>
        {
            if (parents.Count > 0) ReturnToParent(false);
            else Hide();
        });
        modal = new UiModal(frame.Root.gameObject, owner);
    }

    /// <summary>工具按钮允许长名称自适应。</summary>
    private static Button ActionButton(Transform row, string key, float width, Action action)
    {
        var button = UiElements.CreateButton(row, key, key == "Brush" ? "" : T("Custom." + key), width,
            UiTheme.Current.Metrics.ControlSmall, action.Invoke);
        var text = button.GetComponentInChildren<Text>(true);
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 5;
        text.resizeTextMaxSize = 8;
        return button;
    }

    /// <summary>只在打开时绑定一次接管目标。</summary>
    internal void Show(City city, int selectedLevel, int selectedId, FormationTemplate source)
    {
        cityId = city.id;
        kingdomId = city.kingdom.id;
        scope = selectedLevel;
        unitId = selectedId;
        title.text = T("Custom.Editor") + " · " + T(scope == 0 ? "Squad" : scope == 1 ? "Battalion" : "Army")
            + (scope == 2 ? "" : " " + unitId);
        modal.Show();
        Load(source?.Copy() ?? new FormationTemplate());
    }

    /// <summary>解除两级模态锁，不保存未提交的编辑。</summary>
    internal void Hide()
    {
        if (!modal.Panel.activeSelf) return;
        library.Hide();
        modal.Hide();
        parents.Clear();
        Array.Clear(units, 0, units.Length);
        history.Clear();
        canvas.Layer = null;
        before = null;
        template = null;
    }

    /// <summary>独立编辑选中的模板。</summary>
    private void Load(FormationTemplate value)
    {
        template = value;
        history.Clear();
        name.SetTextWithoutNotify(value.Name);
        UiElements.SetButtonLabel(load, value.Name.Length > 0 ? F("Custom.Load", value.Name) : T("Custom.Library"));
        Switch(Math.Max(0, Math.Min(scope, value.Rank)));
    }

    /// <summary>按名称搜索保存的阵图。</summary>
    private void OpenLibrary()
    {
        if (City == null) return;
        library.Show(T("Custom.Library"), VillageMilitaryService.Templates(City.kingdom).Where(t => t.Rank <= scope).Select(t =>
            new UiOptionMenuOption { Label = T("Custom.Level" + t.Rank) + " · " + t.Name,
                Selected = t.Name == template.Name && t.Rank == template.Rank, Select = () => Load(t) }).ToList(), true);
    }

    /// <summary>只列出低一级的已保存阵图。通用格仍可用于自动排列。</summary>
    private void ChooseUnit()
    {
        if (City == null || level == 0) return;
        var choices = new List<UiOptionMenuOption> {
            new() { Label = T("Custom.Shared"), Selected = units[level] == null,
                Select = () => { units[level] = null; Switch(level); } }
        };
        foreach (var t in VillageMilitaryService.Templates(City.kingdom).Where(t => t.Rank == level - 1))
            choices.Add(new UiOptionMenuOption { Label = t.Name, Selected = t.Name == units[level]?.Name,
                Select = () => { units[level] = t; Switch(level); } });
        library.Show(T("Custom.Pick" + level), choices, true);
    }

    /// <summary>编辑选中的一份副本，不改动阵图库。</summary>
    private void OpenUnit(int x, int y)
    {
        if (level == 0 || tool != Tool.Paint || !editorGroup.interactable) return;
        int index = Board.Slots.FindIndex(s => s.X == x && s.Y == y);
        if (index < 0) return;
        var slot = Board.Slots[index];
        parents.Push((template, level, index, name.text, history.Count));
        template = slot.Unit?.Copy() ?? template.Below(level - 1, T("Custom.Default"));
        name.SetTextWithoutNotify(template.Name);
        Switch(level - 1);
    }

    /// <summary>把这次修改作为上层的一步操作，可整步撤销。</summary>
    private void ReturnToParent(bool keep)
    {
        var child = template;
        child.Name = name.text.Trim();
        if (keep && (!child.Valid() || child.Rank != level)) { Message("Incomplete", true); return; }
        var parent = parents.Pop();
        history.RemoveRange(parent.historyStart, history.Count - parent.historyStart);
        template = parent.parent;
        level = parent.level;
        name.SetTextWithoutNotify(parent.name);
        if (keep)
        {
            Remember(Board.Snapshot());
            var slot = Board.Slots[parent.slot];
            slot.Unit = child;
            Board.Slots[parent.slot] = slot;
        }
        Switch(level);
    }

    /// <summary>只更新阵图库。</summary>
    private void Save()
    {
        if (City == null) return;
        template.Name = name.text.Trim();
        if (!template.Valid()) { Message("Invalid", true); return; }
        VillageMilitaryService.SaveTemplate(City.kingdom, template);
        if (template.Rank < 2) units[template.Rank + 1] = template.Copy();
        UiElements.SetButtonLabel(load, F("Custom.Load", template.Name));
        Message("Saved");
    }

    /// <summary>临时下令不修改草稿，应用国家设置仍经过军制页确认。</summary>
    private void Submit(bool temporary)
    {
        var city = City;
        if (city == null) { Message("Unavailable", true); return; }
        var copy = template.Copy();
        copy.Name = string.IsNullOrWhiteSpace(name.text) ? T("Custom.Default") : name.text.Trim();
        if (!copy.Valid()) { Message("Invalid", true); return; }
        if (temporary)
        {
            if (!KingdomPolicyService.Has(city, KingdomPolicyCard.ArmyOrganization) ||
                !BattleDeployment.Select(VillageMilitaryService.Get(city), scope, unitId).Any())
            { Message("Unavailable", true); return; }
            Hide();
            BattleMapControl.Begin(city, scope, unitId, copy);
        }
        else { Hide(); use(copy); }
    }

    /// <summary>切层后回到画笔，取消尚未放置的选区。</summary>
    private void Switch(int index)
    {
        level = index;
        tool = Tool.Paint;
        canvas.Selection = default;
        levels.SetSelected(index);
        bool nested = parents.Count > 0;
        for (int i = 0; i < tabs.Length; i++) tabs[i].interactable = nested ? i == level : i <= scope;
        load.interactable = !nested;
        UiElements.SetButtonLabel(load, nested ? template.Name : template.Name.Length > 0 ? F("Custom.Load", template.Name) : T("Custom.Library"));
        UiElements.SetButtonLabel(create, T(nested ? "Custom.Back" : "Custom.New"));
        UiElements.SetButtonLabel(close, T(nested ? "Custom.Discard" : "Custom.Close"));
        foreach (var row in soldierRows) row.SetActive(level == 0);
        choose.gameObject.SetActive(level > 0);
        if (level > 0)
        {
            UiElements.SetButtonLabel(choose, T("Custom.Pick" + level) + " · " + (units[level]?.Name ?? T("Custom.Shared")));
            choose.GetComponentInChildren<Text>().color = VillageFormationPreview.Colors[units[level]?.ColorKind(level - 1) ?? FormationSlot.Group];
        }
        for (int i = 0; i < brushes.Length; i++)
        {
            brushes[i].interactable = level == 0;
            UiStateStyle.SetSelected(brushes[i], level == 0 && brush == i + 1);
        }
        Redraw();
    }

    /// <summary>每次只改变一个尺寸，不允许截断已画阵位。</summary>
    private void Resize(int index, int delta)
    {
        var next = Board.Snapshot();
        if (index == 0) next.Columns += delta;
        else if (index == 1) next.Rows += delta;
        else next.Gap += delta;
        if (!next.Valid(level)) { Message("Bounds", true); return; }
        Remember(Board);
        template.Layers[level] = next;
        Switch(level);
    }

    /// <summary>保留最近三十二次操作。</summary>
    private void Remember(FormationLayer snapshot)
    {
        int start = parents.Count == 0 ? 0 : parents.Peek().historyStart;
        if (history.Count - start == 32) history.RemoveAt(start);
        history.Add((level, snapshot));
    }

    /// <summary>恢复修改前的完整图层。</summary>
    private void Undo()
    {
        var item = history[history.Count - 1];
        history.RemoveAt(history.Count - 1);
        template.Layers[item.level] = item.layer;
        Switch(item.level);
    }

    /// <summary>清空当前层，可以撤销。</summary>
    private void ClearLayer()
    {
        if (Board.Slots.Count > 0) Remember(Board.Snapshot());
        Board.Slots.Clear();
        Switch(level);
    }

    /// <summary>右键总是擦除，左键按当前工具框选、落位或连续绘制。</summary>
    private void Stroke(int x, int y, bool erase, bool down)
    {
        if (!editorGroup.interactable) return;
        if (down)
        {
            placed = false;
            before = Board.Snapshot();
            startX = x;
            startY = y;
        }
        if (placed) return;
        if (erase && tool != Tool.Paint) Switch(level);
        if (tool == Tool.Select)
        {
            canvas.Selection = new RectInt(Math.Min(startX, x), Math.Min(startY, y),
                Math.Abs(startX - x) + 1, Math.Abs(startY - y) + 1);
            canvas.SetVerticesDirty();
            return;
        }
        if (tool != Tool.Paint)
        {
            placed = true;
            TransformSelection(tool == Tool.Move ? FormationEdit.Move : FormationEdit.Copy, x, y);
            return;
        }
        if (!erase && level > 0 && Board.Slots.Any(s => s.X == x && s.Y == y))
        {
            if (down) Message("Double");
            return;
        }
        if (!Board.Paint(level, x, y, erase ? 0 : level == 0 ? brush : FormationSlot.Group, units[level]))
        {
            if (down && !erase) Message("Collision", true);
            return;
        }
        if (before != null) Remember(before);
        before = null;
        Redraw();
    }

    /// <summary>复制和移动等待下一次点选落点，镜像和旋转原地执行。</summary>
    private void TransformSelection(FormationEdit edit, int x = -1, int y = -1)
    {
        var r = canvas.Selection;
        if (r.width == 0 || !Board.Slots.Any(s => s.Hits(r.x, r.y, r.width, r.height)))
        { Message("NeedSelection", true); return; }
        if (x < 0 && (edit == FormationEdit.Move || edit == FormationEdit.Copy))
        {
            tool = edit == FormationEdit.Move ? Tool.Move : Tool.Copy;
            Message("Place");
            return;
        }
        var previous = Board.Snapshot();
        if (!Board.Transform(level, edit, r.x, r.y, r.width, r.height, x, y))
        { Message("Collision", true); return; }
        Remember(previous);
        Switch(level);
    }

    /// <summary>按当前选择的真实军籍逐队统计，防止其他小队的余员掩盖本队缺口。</summary>
    internal void ShowCounts()
    {
        if (template == null) return;
        var city = City;
        if (city == null) { counts.text = T("InvalidCity"); return; }
        var data = VillageMilitaryService.Get(city);
        var teams = BattleDeployment.Select(data, scope, unitId).ToArray();
        if (parents.Count > 0)
        {
            foreach (var parent in parents.Reverse())
            {
                var layer = parent.parent.Layers[parent.level];
                var slot = layer.Slots[parent.slot];
                int ordinal = layer.Ordered().TakeWhile(s => s.X != slot.X || s.Y != slot.Y).Count();
                var match = parent.parent.Bind(data.Squads)
                    .Where(e => (parent.level == 2 ? e.b : e.s) == ordinal).Select(e => e.squad);
                teams = teams.Intersect(match).ToArray();
            }
        }
        if (level > 0)
        {
            var sizes = teams.GroupBy(s => s.BattalionId).Select(g => g.Count()).ToArray();
            if (level == 2) sizes = new[] { sizes.Length };
            if (sizes.Length == 0) sizes = new[] { 0 };
            counts.text = F("Custom.Groups", Board.Slots.Count * sizes.Length, sizes.Sum(),
                sizes.Sum(n => Math.Max(0, Board.Slots.Count - n)));
            var needs = template.Counts(level);
            counts.text += "\n" + F("Custom.Demand", needs.Sum(), string.Join("  ",
                Enumerable.Range(1, needs.Length - 1).Where(k => needs[k] > 0).Select(k => VillageFormationPreview.KindName(k) + " " + needs[k])));
            return;
        }
        int total = 0, missing = 0;
        var lines = new List<string>();
        foreach (var group in Board.Slots.GroupBy(s => s.Kind).OrderBy(g => g.Key))
        {
            int each = group.Count(), need = each * Math.Max(1, teams.Length);
            int shortage = need - teams.Sum(team => Math.Min(each, team.Members.Keys.Count(id =>
                data.Posts.TryGetValue(id, out var post) && FormationSlot.TypeOf(post) == group.Key)));
            total += need;
            missing += shortage;
            lines.Add(VillageFormationPreview.KindName(group.Key) + " " + need +
                (shortage > 0 ? " <color=#" + ColorUtility.ToHtmlStringRGB(UiTheme.Current.Palette.Warning) +
                    ">−" + shortage + "</color>" : ""));
        }
        counts.text = F("Custom.People", total, missing, teams.Length) + "\n" + string.Join("   ", lines);
    }

    /// <summary>绘制一次画布和数字，不重复创建控件。</summary>
    private void Redraw()
    {
        canvas.Layer = Board;
        canvas.SetVerticesDirty();
        UiStateStyle.SetSelected(select, tool != Tool.Paint);
        UiElements.SetButtonLabel(select, T(tool == Tool.Paint ? "Custom.Select" : "Custom.Paint"));
        legend.text = level == 0 ? F("Custom.Brush", VillageFormationPreview.KindName(brush),
            brush == FormationSlot.Horse ? "1×2" : brush == FormationSlot.Cart ? "2×2" : "1×1") :
            T("Custom.Group" + level);
        measures[0].text = F("Custom.Columns", Board.Columns);
        measures[1].text = F("Custom.Rows", Board.Rows);
        measures[2].text = F("Custom.Gap", Board.Gap);
        undo.interactable = history.Count > (parents.Count == 0 ? 0 : parents.Peek().historyStart);
        save.interactable = template.Rank >= 0;
        draft.interactable = deploy.interactable = parents.Count == 0 && save.interactable;
        ShowCounts();
        Message(tool == Tool.Select ? "Selecting" : parents.Count > 0 ? "Nested" : level > 0 ? "UnitsHelp" : "Help");
    }

    /// <summary>提示下一步操作或拒绝原因。</summary>
    private void Message(string key, bool warning = false)
    {
        hint.color = warning ? UiTheme.Current.Palette.Warning : UiTheme.Current.Palette.MutedText;
        hint.text = T("Custom." + key);
    }
}
