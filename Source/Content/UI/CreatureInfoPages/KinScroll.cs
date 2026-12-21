using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.UI;
using Cultiway.UI.Prefab;
using Cultiway.UI.CreatureInfoPages;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using static Cultiway.UI.CreatureInfoPages.ActorOverview;
using Node = Cultiway.Content.UI.CreatureInfoPages.KinNetwork.Node;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>沿亲族、师承和交游逐支查阅。窗口只持有本次展开的视图，回程按编号重读。</summary>
internal sealed class KinScroll : JournalSpread
{
    /// <summary>只给当前尺度下能辨认的人物分配原版人物帧与题签。</summary>
    private sealed class Portrait
    {
        private readonly RectTransform root;
        private readonly Image icon, wash;
        private readonly Text name, role;
        private readonly Outline backing;
        private Node person;

        internal Portrait(RectTransform view)
        {
            root = Block(view, "Person", 0, 0, 0, 0, Color.clear).rectTransform;
            root.anchorMin = root.anchorMax = new Vector2(.5f, .5f);
            icon = Block(root, "Portrait", -13, -13, 26, 26, Color.white);
            icon.preserveAspect = true;
            wash = Art(root, "Caption", -36, 13, 72, 16, UiInk.Wash);
            name = Label(root, "Name", -34, 13, 68, 16, 11, Style.Ivory, TextAnchor.MiddleCenter);
            backing = name.gameObject.AddComponent<Outline>();
            backing.effectColor = new Color32(247, 232, 195, 238);
            backing.effectDistance = new Vector2(1, 1);
            role = Label(root, "Role", 19, -9, 37, 18, 9, Style.Jade, TextAnchor.MiddleCenter);
            name.supportRichText = role.supportRichText = false;
        }

        /// <summary>站立图借自总览，周围人物只用单帧。缩远时收起称谓。</summary>
        internal void Bind(Node item, Vector2 p, float size, bool selected, bool centre, bool labels, bool roles)
        {
            item.Describe();
            if (person != item)
            {
                person = item;
                icon.sprite = item.Picture;
                icon.color = item.Gone ? new Color(.78f,.74f,.68f,.83f) : Color.white;
                name.text = item.Gone ? T("LateMark") + " " + item.Name : item.Name;
                root.gameObject.SetActive(true);
            }
            root.anchoredPosition = p;
            bool distant = size < .42f;
            root.localScale = Vector3.one * (distant ? .82f : size);
            icon.enabled = !centre && !distant;
            name.enabled = labels;
            wash.enabled = labels && (centre || selected);
            backing.enabled = labels && !wash.enabled;
            name.color = wash.enabled ? Style.Ivory : Ink.Ivory;
            role.enabled = roles && !centre;
            if (role.enabled)
            {
                role.text = item.Role;
                role.color = item.Group == 2 ? Ink.Gold : Ink.Jade;
            }
            float y = distant ? -17 : centre ? -34 : -21;
            name.rectTransform.anchoredPosition = wash.rectTransform.anchoredPosition = new Vector2(0, y);
        }

        internal void Clear()
        {
            if (person == null) return;
            root.gameObject.SetActive(false);
            icon.sprite = null;
            person = null;
        }
    }

    /// <summary>画心与工具栏在切换分支时复用。</summary>
    private readonly List<Portrait> visible = new();
    private readonly Tab[] filters = new Tab[4];
    private readonly HashSet<Node> path = new();
    private RectTransform graph, footer;
    private KinDrawing ink;
    private Image figure;
    private RawImage drawing;
    private Text selection, details, empty, zoom;
    private Tab inspect, follow, forces, toggle, next, fold;
    private UiViewportInput input;
    private KinNetwork map;
    private bool historical;
    private Node chosen;
    private bool confirmed;
    private Vector2 pan;
    private float scale = 1;
    private const float MinScale = .035f;
    private int shownPercent;

    /// <summary>复用人物志页面实例。</summary>
    internal static void Setup(CreatureInfoPage page) => page.gameObject.AddComponent<KinScroll>().Build();

    /// <summary>接入卷内视口和返回签，按钮与地图输入分开。</summary>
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
        graph = frame.rectTransform;
        ink = KinDrawing.Create(graph);
        figure = Block(graph, "Centre", 0, 0, 39, 39, Color.white);
        figure.preserveAspect = true;
        drawing = new GameObject("Painting", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        drawing.transform.SetParent(graph, false);
        drawing.raycastTarget = false;
        Place(drawing.rectTransform, 0, 0, 57, 50);
        figure.rectTransform.anchorMin = figure.rectTransform.anchorMax = new Vector2(.5f, .5f);
        drawing.rectTransform.anchorMin = drawing.rectTransform.anchorMax = new Vector2(.5f, .5f);
        empty = Label(graph, "NoLinks", 120, 136, 326, 24, 11, Style.Muted, TextAnchor.MiddleCenter);
        footer = Block(Paper, "Selection", 22, 234, 558, 39, Color.clear).rectTransform;
        selection = Label(footer, "Subject", 0, 0, 151, 21, 12, Style.Gold);
        details = Label(footer, "Transmission", 0, 20, 151, 16, 10, Style.Muted);
        selection.supportRichText = details.supportRichText = false;
        toggle = new Tab(footer, "Branch", 155, 6, 48, 26, null, Toggle);
        follow = new Tab(footer, "Refocus", 206, 6, 62, 26, null, () => Open(true));
        inspect = new Tab(footer, "VisitPerson", 271, 6, 62, 26, null, () => Open(false));
        next = new Tab(footer, "NextKin", 343, 6, 54, 26, null, () => { map.Next(); Rebuild(); });
        fold = new Tab(footer, "FoldAllKin", 400, 6, 46, 26, null, () => Filter(map.Filter));
        new Tab(footer, "ZoomOut", 453, 6, 25, 26, null, () => TransformView(.8f, Vector2.zero, Vector2.zero)).Text.text = "−";
        zoom = new Tab(footer, "Recenter", 480, 6, 51, 26, null, Home).Text;
        new Tab(footer, "ZoomIn", 533, 6, 25, 26, null, () => TransformView(1.25f, Vector2.zero, Vector2.zero)).Text.text = "+";
    }

    /// <summary>每次换人重新取得所属世界的关系和绘图资料。</summary>
    internal static void Show(CreatureInfoPage page, Actor actor)
    {
        var view = page.GetComponent<KinScroll>();
        view.ClearWorldBinding();
        view.BindHeading(actor, "Relations");
        view.historical = false;
        view.forces.Button.gameObject.SetActive(true);
        view.map = new KinNetwork(actor.id);
        view.drawing.texture = WindowNewCreatureInfo.PortraitPainting;
        view.figure.sprite = view.map.Root.Picture;
        view.forces.Text.text = nameof(ForcePage).Localize();
        view.forces.Select(false, WindowNewCreatureInfo.HasChapter(nameof(ForcePage)));
        view.follow.Text.text = T("Refocus");
        view.next.Text.text = T("NextKin");
        view.fold.Text.text = T("FoldAllKin");
        view.Filter(0);
    }

    /// <summary>旧谱只取有凭据的年代，不能将今日的身份投射到过去。</summary>
    internal void Past(long id, int year)
    {
        ClearWorldBinding();
        historical = true;
        map = new KinNetwork(id,year);
        BindHeading(map.Root.Name, "Relations",false);
        figure.sprite = map.Root.Picture;
        forces.Button.gameObject.SetActive(false);
        follow.Text.text = T("Refocus");
        next.Text.text = T("NextKin");
        fold.Text.text = T("FoldAllKin");
        Filter(0);
    }

    /// <summary>静止时只有中心人物的站立帧在播放。</summary>
    private void Update()
    {
        if (drawing.enabled) drawing.uvRect = ActorPortraitStage.PoseFrame(Mathf.FloorToInt(Time.unscaledTime * 5) % 16);
    }

    /// <summary>切换关系类别，回到第一代。</summary>
    private void Filter(int index)
    {
        map.Filter = index;
        map.Expanded.Clear();
        chosen = null;
        confirmed = false;
        Rebuild();
    }

    /// <summary>整代展开适配全幅，单支展开尽量保留选中者原屏幕位置。</summary>
    private void Rebuild(bool anchor = false)
    {
        Vector2 pivot = chosen == null ? default : Project(chosen);
        map.Build();
        for (int i = 0; i < filters.Length; i++)
        {
            int group = i;
            filters[i].Text.text = T(filters[i].Button.name) + (i == 0 ? " · " + (map.Nodes.Count - 1) : "");
            filters[i].Select(i == map.Filter, i == 0 || map.Root.Links.Any(r => r.Group == group));
        }
        empty.text = map.Nodes.Count == 1 ? T("NoKin") : "";
        if (chosen == null || !map.Nodes.Contains(chosen)) chosen = map.Nodes.Skip(1).FirstOrDefault();
        next.Select(false, map.Nodes.Any(n => !map.Expanded.Contains(n.Id) && n.Branch));
        fold.Select(false, map.Expanded.Count > 1);
        ShowSelection();
        if (anchor && chosen != null)
        {
            scale = Mathf.Min(scale, Mathf.Max(.63f, FitScale()));
            pan = pivot - chosen.Position * scale;
            ClampPan();
            DrawView();
        }
        else Home();
        UiInkVolume.Turn(graph);
    }

    /// <summary>再次选择人物或点击展开签会收放这一支。</summary>
    private void Toggle()
    {
        if (chosen == null || !chosen.Branch) return;
        if (!map.Expanded.Remove(chosen.Id)) map.Expanded.Add(chosen.Id);
        Rebuild(true);
    }

    /// <summary>以鼠标所在处缩放。</summary>
    private void TransformView(float factor, Vector2 anchor, Vector2 movement)
    {
        float ratio = Mathf.Clamp(scale * factor, MinScale, 2f);
        pan = anchor + (pan - anchor) * (ratio / scale) + movement;
        scale = ratio;
        ClampPan();
        DrawView();
    }

    /// <summary>留少量余地，防止靠边的名字或玉扣被切掉。</summary>
    private void ClampPan()
    {
        var bounds = map.Bounds;
        var centre = -bounds.center * scale;
        float dx = Mathf.Max(0, bounds.width * scale / 2 - 270);
        float dy = Mathf.Max(0, bounds.height * scale / 2 - 79);
        pan.x = Mathf.Clamp(pan.x, centre.x - dx, centre.x + dx);
        pan.y = Mathf.Clamp(pan.y, centre.y - dy, centre.y + dy);
    }

    /// <summary>缩至画心可以容纳的尺度，人数少时保持原生像素尺寸。</summary>
    private float FitScale() => Mathf.Max(MinScale, Mathf.Min(1, Mathf.Min(550 / map.Bounds.width, 168 / map.Bounds.height)));

    private void Home()
    {
        scale = FitScale();
        pan = -map.Bounds.center * scale;
        DrawView();
    }

    private Vector2 Project(Node node)
    {
        var p = pan + node.Position * scale;
        return new Vector2(Mathf.Round(p.x), Mathf.Round(p.y));
    }

    /// <summary>先画普通连线，再描当前路径，最后盖上玉扣和人物。最远处只画节点。</summary>
    private void DrawView()
    {
        ink.Begin();
        int percent = Mathf.RoundToInt(100 * scale);
        if (percent != shownPercent)
        {
            shownPercent = percent;
            zoom.text = percent + "%";
        }
        foreach (var edge in map.Edges) DrawEdge(edge, false);
        foreach (var edge in map.Edges) DrawEdge(edge, true);
        int slot = 0;
        captions.Clear();
        float size = Mathf.Min(1.5f, scale);
        foreach (var node in map.Nodes)
        {
            var p = Project(node);
            if (Mathf.Abs(p.x) > 283 + 57 * size || Mathf.Abs(p.y) > 87 + 43 * size) continue;
            bool selected = node == chosen, centre = node == map.Root;
            float radius = Mathf.Max(1.5f, Mathf.Round((centre ? 24 : 15) * size));
            Color accent = selected ? Ink.Health : centre || map.Expanded.Contains(node.Id) ? Ink.Jade : Ink.Muted;
            ink.Mark(p, p, radius, accent);
            if (scale < .42f)
            {
                if (centre || selected || node.Rings > 0)
                {
                    ink.Mark(p, p, radius + 1, Style.Gold);
                    ink.Mark(p, p, radius, accent);
                }
                continue;
            }
            ink.Mark(p, p, radius - 1, Style.Gold);
            ink.Mark(p, p, radius - 2, centre ? Ink.Jade : new Color32(247, 232, 192, 255));
            if (node.Branch)
            {
                var sign = p + new Vector2(radius * .83f, radius * .7f);
                float r = Mathf.Max(4, 5 * size);
                ink.Mark(sign, sign, r, selected ? Ink.Health : Ink.Jade);
                var bar = Vector2.right * (r - 2);
                ink.Mark(sign - bar, sign + bar, 1.3f, Style.Ivory);
                if (!map.Expanded.Contains(node.Id))
                {
                    bar = Vector2.up * (r - 2);
                    ink.Mark(sign - bar, sign + bar, 1.3f, Style.Ivory);
                }
            }
            if (slot == visible.Count) visible.Add(new Portrait(graph));
            visible[slot++].Bind(node, p, size, selected, centre, scale >= .53f || selected || centre, scale >= .94f && map.Nodes.Count <= 8);
        }
        if (scale < .42f)
        {
            // 远景只标出中心、所选和各簇主干，优先保留所选人物的全名。
            if (chosen != null) Caption(chosen);
            Caption(map.Root);
            if (scale >= .18f)
                foreach (var node in map.Nodes)
                    if (node.Rings > 0 && node != chosen && node != map.Root) Caption(node);
        }
        for (int i = slot; i < visible.Count; i++) visible[i].Clear();
        var position = Project(map.Root);
        figure.rectTransform.anchoredPosition = drawing.rectTransform.anchoredPosition = position;
        figure.rectTransform.localScale = drawing.rectTransform.localScale = Vector3.one * size;
        drawing.enabled = scale >= .42f && drawing.texture != null;
        figure.enabled = scale >= .42f && !drawing.enabled;

        void Caption(Node node)
        {
            var p = Project(node);
            if (Mathf.Abs(p.x) > 260 || p.y < -67 || p.y > 85) return;
            foreach (var prior in captions)
                if (Mathf.Abs(p.x - prior.x) < 59 && Mathf.Abs(p.y - prior.y) < 15) return;
            captions.Add(p);
            if (slot == visible.Count) visible.Add(new Portrait(graph));
            visible[slot++].Bind(node, p, size, node == chosen, node == map.Root, true, false);
        }
    }

    /// <summary>远景题签避让使用的屏幕位置。</summary>
    private readonly List<Vector2> captions = new();

    /// <summary>朱线标明来路，师承取青，血亲取铜。双重身份与反向传承沿各自方向略错开。</summary>
    private void DrawEdge(KinNetwork.Edge edge, bool highlight)
    {
        bool direct = edge.Start.From == edge.End || edge.End.From == edge.Start;
        bool incident = edge.Start == chosen || edge.End == chosen;
        bool active = path.Contains(edge.Start) && path.Contains(edge.End) && direct || incident && confirmed;
        // 总览按支系显示主干；多师、双亲等跨支关系在选中任一端时完整显示。
        if (map.Nodes.Count > 60 && !direct && !incident) return;
        if (active != highlight) return;
        Vector2 a = Project(edge.Start), b = Project(edge.End);
        if (Mathf.Min(a.x, b.x) > 285 || Mathf.Max(a.x, b.x) < -285 ||
            Mathf.Min(a.y, b.y) > 89 || Mathf.Max(a.y, b.y) < -89) return;
        var along = (b - a).normalized;
        var normal = Vector2.Perpendicular(along);
        var offset = normal * (edge.Group == 2 ? -2 : 2) * scale;
        var tint = active ? Ink.Health : edge.Group == 1 ? Ink.Jade : edge.Group == 2 ? Ink.Divider : Ink.Muted;
        bool longLink = (a - b).sqrMagnitude > 180 * 180 * scale * scale;
        tint.a = active ? 1 : map.Nodes.Count > 30 && longLink ? .14f : scale >= .65f ? .76f : .47f;
        ink.Mark(a + offset, b + offset, active ? 1.6f : 1, tint);
        if (!edge.Directed || scale < .55f || !active && map.Nodes.Count > 30) return;
        var tip = Vector2.Lerp(a, b, .54f) + offset;
        var tail = tip - along * 4;
        ink.Mark(tip, tail + normal * 2.4f, 1.25f, tint);
        ink.Mark(tip, tail - normal * 2.4f, 1.25f, tint);
    }

    /// <summary>远景点选放大到人物，近景支持点按头像、姓名和右上角收放签。</summary>
    private void Pick(Vector2 point)
    {
        Node found = null;
        float best = float.MaxValue;
        float size = Mathf.Min(1.5f, scale);
        foreach (var node in map.Nodes)
        {
            var d = point - Project(node);
            float radius = Mathf.Max(5, (node == map.Root ? 25 : 20) * size);
            bool label = scale >= .59f && Mathf.Abs(d.x) <= 35 * size && d.y < -12 * size && d.y > -31 * size;
            if (d.sqrMagnitude >= best || d.sqrMagnitude > radius * radius && !label) continue;
            best = d.sqrMagnitude;
            found = node;
        }
        if (found == null) return;
        if (found == map.Root && scale >= .59f)
        {
            if (historical) WindowMemorial.Open(map.Root.Id,1);
            else WindowNewCreatureInfo.VisitChapter("Chronicle");
            return;
        }
        bool repeat = chosen == found && confirmed;
        chosen = found == map.Root ? null : found;
        confirmed = true;
        if (scale < .59f)
        {
            scale = 1;
            pan = -found.Position;
            ClampPan();
        }
        else if (found.Branch && (repeat || (point - Project(found) - new Vector2(12, 10)*size).sqrMagnitude <= 49 * size * size))
        {
            Toggle();
            return;
        }
        ShowSelection();
        DrawView();
        UiInkVolume.Turn(footer);
    }

    /// <summary>多代关系写明称谓相对谁，避免把徒孙标成卷主的弟子。</summary>
    private void ShowSelection()
    {
        path.Clear();
        for (var node = chosen; node != null; node = node.From) path.Add(node);
        bool person = chosen?.Id > 0;
        chosen?.Describe();
        chosen?.From.Describe();
        selection.text = chosen == null ? map.Root.Name : chosen.Name + " · " + chosen.Title();
        bool leaf = person && !chosen.Branch;
        details.text = chosen == null ? "" : chosen.Detail ?? (leaf ? T("NoMoreKin") : string.Format(T("KinCount"), map.Nodes.Count - 1));
        if (chosen?.Depth > 1)
        {
            var elders = map.Edges.Where(e => e.End == chosen && e.Directed && e.Group == chosen.Group)
                .Select(e => e.Start).Distinct().Take(2).ToArray();
            if (elders.Length > 1 && chosen.Group <= 2 && elders.Contains(chosen.From))
            {
                foreach (var elder in elders) elder.Describe();
                details.text = T(chosen.Group == 1 ? "Teacher" : "Parent") + "  " + string.Join(" · ", elders.Select(n => n.Name));
            }
            else details.text = string.Format(T("KinPath"), chosen.From.Name, chosen.Role);
        }
        toggle.Text.text = T(person && map.Expanded.Contains(chosen.Id) && !leaf ? "FoldKin" : "UnfoldKin");
        toggle.Select(false, person && !leaf);
        follow.Select(false, person);
        inspect.Select(false, chosen != null);
        inspect.Text.text = T(chosen?.Gone == true || historical ? "ViewRecord" : person ? "VisitPerson" : "InspectGroup");
    }

    /// <summary>只有明确访问人物时才允许唤醒城册实体。</summary>
    private void Open(bool focus)
    {
        if (chosen == null || !historical && WindowNewCreatureInfo.ViewedActor?.id != map.Root.Id) return;
        if (chosen.Gone || historical)
        {
            WindowMemorial.Open(chosen.Id, focus ? 2 : 0);
            return;
        }
        if (chosen.Chapter != null) { WindowNewCreatureInfo.VisitChapter(chosen.Chapter); return; }
        var target = World.world.units.get(chosen.Id) ?? Autonomy.People.Activate(chosen.Id);
        if (target == null || target.isRekt()) { details.text = T("UnavailablePerson"); return; }
        WindowNewCreatureInfo.Visit(target, focus ? CreatureInfoSection.Relations : CreatureInfoSection.Overview);
    }

    /// <summary>卷内历史只保留编号与镜头。返回后丢弃失去关联的分支。</summary>
    public override Action Remember()
    {
        long id = chosen?.Id ?? 0;
        bool picked = confirmed;
        var position = pan;
        float ratio = scale;
        int group = map.Filter;
        var branches = map.Expanded.ToArray();
        return () =>
        {
            if (!isActiveAndEnabled || map == null) return;
            map.Filter = group;
            map.Expanded.Clear();
            map.Expanded.UnionWith(branches);
            Rebuild();
            confirmed = picked;
            chosen = map.Nodes.Find(n => n.Id == id) ?? chosen;
            pan = position;
            scale = ratio;
            ClampPan();
            ShowSelection();
            DrawView();
        };
    }

    /// <summary>关卷释放图和当前世界的图片。</summary>
    public override void ClearWorldBinding()
    {
        input.Cancel();
        foreach (var item in visible) item.Clear();
        path.Clear();
        chosen = null;
        figure.sprite = null;
        drawing.texture = null;
        ink.Begin();
        map?.Release();
        map = null;
    }
}
