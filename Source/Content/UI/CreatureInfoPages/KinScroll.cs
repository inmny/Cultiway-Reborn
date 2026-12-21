using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.UI;
using Cultiway.UI.CreatureInfoPages;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using static Cultiway.UI.CreatureInfoPages.ActorOverview;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>一次只取当前人物的直接关系。同一人的不同身份合在一个节点，沿节点换中心时复用人物志历史。</summary>
internal sealed class KinScroll : JournalSpread
{
    /// <summary>身份与关联说明分开保存，名册人物只在明确访问时激活。</summary>
    private sealed class Node(long id, string name, string chapter = null, string icon = null)
    {
        internal readonly long Id = id;
        internal readonly string Name = name, Chapter = chapter, Icon = icon;
        internal readonly List<string> Roles = new();
        internal string Detail;
        internal Sprite Picture;
        internal Vector2 Position;
        internal string Key => Chapter ?? Id.ToString();
    }

    /// <summary>只为视口内的支线创建控件。铜线沿同一方向共用竖干。</summary>
    private sealed class Branch
    {
        internal readonly RectTransform Root;
        internal readonly Image Icon, Line, Background, Stud;
        internal readonly Text Name, Role;
        internal Node Item;

        internal Branch(RectTransform field)
        {
            Line = Block(field, "Branch", 0, 0, 1, 1, Ink.Divider);
            Stud = Art(field, "Joint", 0, 0, 9, 9, UiInk.Gem);
            Root = Block(field, "Person", 0, 0, 136, 46, Color.clear).rectTransform;
            Background = Art(Root, "Ink", 0, 0, 136, 46, UiInk.Row);
            Icon = Block(Root, "Portrait", 0, 0, 43, 43, Color.white);
            Icon.preserveAspect = true;
            Name = Label(Root, "Name", 0, 0, 84, 22, 13, Style.Ivory, TextAnchor.MiddleCenter);
            Name.supportRichText = false;
            Role = Label(Root, "Role", 0, 0, 84, 16, 10, Style.Jade, TextAnchor.MiddleCenter);
            foreach (var rect in new[] { Icon.rectTransform, Name.rectTransform, Role.rectTransform })
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        }

        internal void Bind(Node item, bool selected)
        {
            Item = item;
            bool left = item.Position.x < 0;
            float x = item.Position.x, y = item.Position.y;
            Root.anchoredPosition = new Vector2(x, y);
            Root.gameObject.SetActive(true);
            Line.enabled = Stud.enabled = true;
            Line.rectTransform.anchoredPosition = new Vector2(left ? -100 : 100, y);
            Line.rectTransform.sizeDelta = new Vector2(38, selected ? 2 : 1);
            Line.color = selected ? Ink.Gold : Ink.Divider;
            Stud.rectTransform.anchoredPosition = new Vector2(left ? -81 : 81, y);
            Icon.rectTransform.anchoredPosition = new Vector2(left ? -44 : 44, 0);
            Icon.sprite = item.Picture;
            Name.rectTransform.anchoredPosition = new Vector2(left ? 19 : -19, 8);
            Role.rectTransform.anchoredPosition = new Vector2(left ? 19 : -19, -11);
            Name.text = item.Name;
            Role.text = string.Join(" · ", item.Roles.Select(T));
            Background.enabled = selected;
            Name.color = selected ? Style.Ivory : Ink.Ivory;
            Role.color = selected ? Style.Gold : Ink.Jade;
        }

        internal void Clear()
        {
            Root.gameObject.SetActive(false);
            Icon.sprite = null;
            Line.enabled = Stud.enabled = false;
            Item = null;
        }
    }

    /// <summary>分组与当前观察的关系。切换人物时整批丢弃。</summary>
    private readonly List<Node> all = new(), left = new(), right = new();
    private readonly Dictionary<long, Node> people = new();
    private readonly List<Branch> visible = new();
    private readonly Tab[] filters = new Tab[4];
    private readonly Image[] trunks = new Image[4];
    private RectTransform graph, footer;
    private Image figure;
    /// <summary>图集由总览持有，关系图只借用站立帧。</summary>
    private RawImage drawing;
    private Text caption, selection, details, empty, zoom;
    private Tab inspect, follow, forces;
    private UiViewportInput input;
    private Node chosen;
    private bool confirmed;
    private long owner;
    private int filter;
    private Vector2 pan;
    private float scale = 1;
    private const float Step = 55;

    internal static void Setup(CreatureInfoPage page) => page.gameObject.AddComponent<KinScroll>().Build();

    /// <summary>卷内共用视口负责拖动、缩放和短按的区分，所有图形共用一个原点。</summary>
    private void Build()
    {
        BuildPaper();
        string[] names = { "AllKin", "Teaching", "Family", "Affiliation" };
        for (int i = 0; i < filters.Length; i++)
        {
            int index = i;
            filters[i] = new Tab(Paper, names[i], 241 + i * 64, 15, 62, 25, null, () => Filter(index));
        }
        forces = new Tab(Paper, "Forces", 502, 15, 76, 25, null, () => WindowNewCreatureInfo.VisitChapter(nameof(ForcePage)));
        var frame = Block(Paper, "KinView", 17, 52, 566, 174, Color.clear);
        frame.raycastTarget = true;
        frame.gameObject.AddComponent<RectMask2D>();
        input = frame.gameObject.AddComponent<UiViewportInput>();
        input.TransformView = TransformView;
        input.Pick = Pick;
        graph = Block(frame.transform, "Branches", 283, 87, 0, 0, Color.clear).rectTransform;
        graph.anchorMin = graph.anchorMax = new Vector2(.5f, .5f);
        for (int i = 0; i < trunks.Length; i++) trunks[i] = Block(graph, "Stem", 0, 0, 1, 1, Ink.Divider);
        Art(graph, "Foot", -45, 13, 90, 10, UiInk.Wash).color = new Color(1, 1, 1, .22f);
        figure = Block(graph, "Centre", -37, -48, 74, 74, Color.white);
        figure.preserveAspect = true;
        drawing = new GameObject("Painting", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        drawing.transform.SetParent(graph, false);
        drawing.raycastTarget = false;
        Place(drawing.rectTransform, -48, -58, 96, 84);
        Art(graph, "NameInk", -59, 22, 118, 25, UiInk.Wash);
        caption = Label(graph, "CentreName", -52, 22, 104, 25, 14, Style.Ivory, TextAnchor.MiddleCenter);
        caption.supportRichText = false;
        caption.color = Style.Ivory;
        empty = Label(graph, "NoLinks", -137, 51, 274, 24, 11, Style.Muted, TextAnchor.MiddleCenter);
        footer = Block(Paper, "Selection", 23, 234, 372, 39, Color.clear).rectTransform;
        selection = Label(footer, "Subject", 0, 0, 193, 21, 12, Style.Gold);
        selection.supportRichText = false;
        details = Label(footer, "Transmission", 0, 20, 193, 16, 10, Style.Muted);
        details.supportRichText = false;
        follow = new Tab(footer, "Refocus", 199, 6, 81, 26, null, () => Open(true));
        inspect = new Tab(footer, "VisitPerson", 284, 6, 82, 26, null, () => Open(false));
        new Tab(Paper, "ZoomOut", 415, 240, 30, 26, null, () => TransformView(.8f, Vector2.zero, Vector2.zero)).Text.text = "−";
        zoom = new Tab(Paper, "Recenter", 448, 240, 93, 26, null, Home).Text;
        new Tab(Paper, "ZoomIn", 544, 240, 31, 26, null, () => TransformView(1.25f, Vector2.zero, Vector2.zero)).Text.text = "+";
    }

    /// <summary>分组只影响可见边，不改变原人物的实体关系。</summary>
    private static int Group(string role) => role switch
    {
        "Teacher" or "Student" or "Successor" => 1,
        "Partner" or "Parent" or "Child" or "Clan" or "ClanChief" or "ClanSteward" or "ClanHeir" => 2,
        _ => 3
    };

    internal void Person(long id, string name, string role, string extra = null)
    {
        if (id <= 0 || id == owner) return;
        if (!people.TryGetValue(id, out var item))
        {
            people.Add(id, item = new Node(id, name));
            all.Add(item);
        }
        if (!item.Roles.Contains(role)) item.Roles.Add(role);
        item.Detail ??= extra;
    }

    internal void Organization(string name, string role, string icon, string chapter)
    {
        var item = new Node(0, name, chapter, icon);
        item.Roles.Add(role);
        all.Add(item);
    }

    internal static void Show(CreatureInfoPage page, Actor actor)
    {
        var view = page.GetComponent<KinScroll>();
        view.ClearWorldBinding();
        view.BindHeading(actor, "Relations");
        view.owner = actor.id;
        view.caption.text = actor.getName();
        view.drawing.texture = WindowNewCreatureInfo.PortraitPainting;
        view.drawing.enabled = view.drawing.texture != null;
        view.figure.enabled = !view.drawing.enabled;
        view.figure.sprite = view.figure.enabled ? Portrait(actor) : null;
        view.forces.Text.text = nameof(ForcePage).Localize();
        view.forces.Select(false, WindowNewCreatureInfo.HasChapter(nameof(ForcePage)));
        ActorJournal.Relations(view, actor);
        view.Filter(0);
    }

    private void Update()
    {
        if (drawing.enabled) drawing.uvRect = ActorPortraitStage.PoseFrame(Mathf.FloorToInt(Time.unscaledTime * 5) % 16);
    }

    private static Sprite Portrait(Actor unit) => ActorPortraitStage.Frame(unit) ?? unit.asset.getSpriteIcon();

    /// <summary>师长与父母在左，弟子和子女在右。并列身份按现有分支较少的一侧落位。</summary>
    private void Filter(int index)
    {
        filter = index;
        left.Clear();
        right.Clear();
        for (int i = 0; i < filters.Length; i++)
        {
            int group = i;
            filters[i].Text.text = T(filters[i].Button.name) + (i == 0 ? " · " + all.Count : "");
            filters[i].Select(i == index, i == 0 || all.Any(n => n.Roles.Any(r => Group(r) == group)));
        }
        foreach (var item in all)
        {
            string role = item.Roles.FirstOrDefault(r => index == 0 || Group(r) == index);
            if (role == null) continue;
            bool prior = role switch
            {
                "Parent" or "Teacher" or "SectHead" or "ClanChief" or "SpiritKeeper" => true,
                "Student" or "Successor" or "Child" or "SpiritCompanion" or "ClanHeir" => false,
                _ => left.Count <= right.Count
            };
            (prior ? left : right).Add(item);
        }
        Layout(left, -1, 0);
        Layout(right, 1, 2);
        empty.text = all.Count == 0 ? T("NoKin") : "";
        confirmed = false;
        chosen = left.FirstOrDefault() ?? right.FirstOrDefault();
        Home();
        ShowSelection();
        UiInkVolume.Turn((RectTransform)input.transform);
    }

    private void Layout(List<Node> nodes, int side, int stem)
    {
        int range = nodes.Count >= 3 ? 1 : 0;
        for (int i = 0; i < nodes.Count; i++)
            nodes[i].Position = new Vector2(side * 187, nodes.Count == 2 ? 28 - i * Step : (range - i) * Step);
        trunks[stem].enabled = nodes.Count > 0;
        trunks[stem + 1].enabled = nodes.Count > 1;
        if (nodes.Count == 0) return;
        trunks[stem].rectTransform.anchoredPosition = new Vector2(side * 55, 0);
        trunks[stem].rectTransform.sizeDelta = new Vector2(53, 1);
        float top = nodes[0].Position.y, end = nodes[nodes.Count - 1].Position.y;
        trunks[stem + 1].rectTransform.anchoredPosition = new Vector2(side * 81, (top + end) * .5f);
        trunks[stem + 1].rectTransform.sizeDelta = new Vector2(1, top - end);
    }

    /// <summary>指针锚点缩放，允许上下拖到最后一位亲属。</summary>
    private void TransformView(float factor, Vector2 anchor, Vector2 movement)
    {
        float next = Mathf.Clamp(scale * factor, .7f, 2f);
        pan = anchor + (pan - anchor) * (next / scale) + movement;
        scale = next;
        DrawView();
    }

    private void Home()
    {
        scale = 1;
        pan = Vector2.zero;
        DrawView();
    }

    private void DrawView()
    {
        float horizontal = Mathf.Max(0, 268 * scale - 283);
        float vertical = Mathf.Max(0, 85 * scale - 87);
        float end = Mathf.Max(85, (Math.Max(left.Count, right.Count) - 2) * Step + 30);
        pan.x = Mathf.Round(Mathf.Clamp(pan.x, -horizontal, horizontal));
        pan.y = Mathf.Round(Mathf.Clamp(pan.y, -vertical, Mathf.Max(vertical, end * scale - 87)));
        graph.anchoredPosition = pan;
        graph.localScale = Vector3.one * scale;
        zoom.text = T("Recenter") + " · " + Mathf.RoundToInt(100 * scale) + "%";
        int slots = 0;
        Draw(left);
        Draw(right);
        for (int i = slots; i < visible.Count; i++) visible[i].Clear();
        void Draw(List<Node> nodes)
        {
            if (nodes.Count == 0) return;
            float first = nodes[0].Position.y + pan.y / scale;
            float limit = 87 / scale + 24;
            int offset = Mathf.Max(0, Mathf.CeilToInt((first - limit) / Step));
            for (int i = offset; i < nodes.Count && first - i * Step >= -limit; i++)
            {
                var item = nodes[i];
                if (slots == visible.Count) visible.Add(new Branch(graph));
                if (item.Picture == null)
                {
                    var unit = item.Id == 0 ? null : World.world.units.get(item.Id);
                    item.Picture = unit != null && !unit.isRekt() ? Portrait(unit) :
                        UiResources.GetSprite("cultiway/icons/" + (item.Icon ?? "iconMasterApprentice"));
                }
                visible[slots++].Bind(item, item == chosen);
            }
        }
    }

    private void Pick(Vector2 point)
    {
        Vector2 local = (point - pan) / scale;
        foreach (var node in visible)
        {
            if (node.Item == null) continue;
            Vector2 delta = local - node.Item.Position;
            if (Mathf.Abs(delta.x) > 68 || Mathf.Abs(delta.y) > 23) continue;
            if (chosen == node.Item && confirmed) { Open(true); return; }
            confirmed = true;
            chosen = node.Item;
            ShowSelection();
            DrawView();
            UiInkVolume.Turn(footer);
            return;
        }
        if (Mathf.Abs(local.x) <= 48 && Mathf.Abs(local.y) < 47) WindowNewCreatureInfo.VisitChapter("Chronicle");
    }


    private void ShowSelection()
    {
        bool person = chosen?.Id > 0;
        selection.text = chosen == null ? caption.text : chosen.Name + " · " + string.Join(" · ", chosen.Roles.Select(T));
        details.text = chosen?.Detail ?? (chosen == null ? "" : string.Format(T("KinCount"), left.Count + right.Count));
        follow.Button.gameObject.SetActive(person);
        follow.Text.text = T("Refocus");
        inspect.Button.gameObject.SetActive(chosen != null);
        inspect.Text.text = T(person ? "VisitPerson" : "InspectGroup");
    }

    /// <summary>只在用户要求打开时解析当前实体，不能把失效编号跳转到另一个世界。</summary>
    private void Open(bool focus)
    {
        if (chosen == null || WindowNewCreatureInfo.ViewedActor?.id != owner) return;
        if (chosen.Chapter != null) { WindowNewCreatureInfo.VisitChapter(chosen.Chapter); return; }
        var target = World.world.units.get(chosen.Id) ?? Autonomy.People.Activate(chosen.Id);
        if (target == null || target.isRekt()) { details.text = T("UnavailablePerson"); return; }
        WindowNewCreatureInfo.Visit(target, focus ? CreatureInfoSection.Relations : CreatureInfoSection.Overview);
    }

    public override Action Remember()
    {
        var key = chosen?.Key;
        bool picked = confirmed;
        var position = pan;
        float ratio = scale;
        int group = filter;
        return () =>
        {
            if (!isActiveAndEnabled) return;
            Filter(group);
            confirmed = picked;
            chosen = left.Concat(right).FirstOrDefault(n => n.Key == key) ?? chosen;
            pan = position;
            scale = ratio;
            DrawView();
            ShowSelection();
        };
    }

    public override void ClearWorldBinding()
    {
        input.Cancel();
        foreach (var branch in visible) branch.Clear();
        chosen = null;
        figure.sprite = null;
        drawing.texture = null;
        owner = 0;
        people.Clear();
        all.Clear();
        left.Clear();
        right.Clear();
    }
}
