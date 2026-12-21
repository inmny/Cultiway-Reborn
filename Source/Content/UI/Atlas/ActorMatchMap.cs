using System.Collections.Generic;
using Cultiway.Core.ActorFiltering;
using Cultiway.Core.WorldTools;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.Content.UI.Atlas;

/// <summary>筛选结果独占一页。地图像素、人物标记和观察框共用世界坐标，不移动游戏相机。</summary>
internal sealed class ActorMatchMap : MonoBehaviour
{
    private const int Width = 366, Height = 266, Columns = 21, Rows = 15;
    private static readonly Color32 Outline = new(24, 21, 15, 255), Pin = new(255, 223, 83, 255);
    /// <summary>一次检索的活动点。缩放和拖拽只改投影，不创建原版对象。</summary>
    private readonly List<(Vector2 Point, System.Func<Actor> Open)> residents = new();
    private readonly List<Actor> matches = new(), nearby = new();
    private readonly Color32[] pixels = new Color32[Width * Height];
    private RectTransform page;
    private Transform settings;
    private CivicMap detail;
    private Texture2D image;
    private Text total, count, coordinates, subject, ratio;
    private Button previous, next, plus, minus;
    private Vector2 centre;
    private float scale, fit, maximum;
    private int selected = -1;
    private RectInt observed;
    private ActorFilterToken[] filter;
    private bool upgrade;
    private float refreshAt;

    private static string T(string key) => ("Cultiway.Power." + key).Localize();

    internal static ActorMatchMap Create(Transform settings)
    {
        var page = CivicArt.Panel(settings.parent, "Matches", 550, 304);
        page.localPosition = new Vector3(0, -8);
        page.gameObject.SetActive(false);
        var field = CivicArt.Panel(page, "WorldMap", Width, Height);
        Place(field, 0, 2, Width, Height);
        var map = field.gameObject.AddComponent<ActorMatchMap>();
        map.settings = settings;
        map.page = page;
        var scope = settings.parent.GetComponent<UiJournalScope>() ?? settings.parent.gameObject.AddComponent<UiJournalScope>();
        scope.Capture = map.Remember;
        map.image = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
        {
            name = "Cultiway.ActorMatches", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
        };
        field.gameObject.AddComponent<RawImage>().texture = map.image;
        var input = field.gameObject.AddComponent<UiViewportInput>();
        input.TransformView = map.TransformView;
        input.Pick = map.Pick;
        map.Build();
        return map;
    }

    private void Build()
    {
        Art(page, "Heading", 377, 0, 172, 28, UiResources.Inscription);
        var heading = Label(page, "Observation", 382, 0, 162, 28, 11, Style.Gold, TextAnchor.MiddleCenter);
        heading.text = T("Observation");
        heading.color = Style.Ivory;
        detail = CivicMap.Create(page, 379, 32, Columns * 8, Rows * 8);
        count = Label(page, "Nearby", 379, 155, 90, 21, 9, Style.Jade);
        coordinates = Label(page, "Coordinates", 467, 155, 80, 21, 9, Style.Muted, TextAnchor.MiddleRight);
        Rule(page, 377, 180, 172);
        Block(page, "GoldPin", 386, 193, 6, 6, Pin);
        Label(page, "Legend", 399, 185, 144, 22, 10, Style.Ivory).text = T("Matches");
        total = Label(page, "Count", 377, 207, 172, 23, 12, Style.Gold, TextAnchor.MiddleCenter);
        previous = Key("Previous", 379, 234, 29, "", () => Step(-1), UiIcons.Previous);
        next = Key("Next", 518, 234, 29, "", () => Step(1), UiIcons.Next);
        subject = Label(page, "Subject", 410, 234, 106, 26, 10, Style.Ivory, TextAnchor.MiddleCenter);
        var edit = new Tab(page, "Edit", 375, 273, 82, 28, null, Close);
        edit.Text.text = T("Change");
        var confirm = new Tab(page, "Confirm", 461, 273, 89, 28, null, () =>
        {
            var window = page.GetComponentInParent<ScrollWindow>();
            Close();
            window.clickHide();
        });
        confirm.Select(true);
        confirm.Text.text = T("Done");
        Label(page, "Gestures", 0, 274, 211, 26, 9, Style.Muted).text = T("MapGestures");
        minus = Key("ZoomOut", 212, 274, 28, "−", () => Zoom(-1, Vector2.zero));
        ratio = Label(page, "Zoom", 241, 274, 40, 26, 10, Style.Gold, TextAnchor.MiddleCenter);
        plus = Key("ZoomIn", 282, 274, 28, "+", () => Zoom(1, Vector2.zero));
        Key("Fit", 314, 274, 52, T("FitMap"), FitWorld);
    }

    private Button Key(string name, int x, int y, int width, string label, UnityAction click, string icon = null)
    {
        var key = Block(page, name, x, y, width, 26, Color.white);
        SetKeySurface(key, false);
        if (icon != null) Art(key.transform, "Arrow", (width - 14) / 2f, 6, 14, 14, icon).preserveAspect = true;
        else Label(key.transform, "Label", 0, 0, width, 26, 10, Style.Ivory, TextAnchor.MiddleCenter).text = label;
        return UiJournal.Action(key, click);
    }

    internal void Show(ActorFilterToken[] expression, bool forUpgrade)
    {
        filter = expression;
        upgrade = forUpgrade;
        settings.gameObject.SetActive(false);
        page.gameObject.SetActive(true);
        RefreshMatches();
        FitWorld();
    }

    /// <summary>保存筛选地图的视角。恢复时重新查询角色，避免编号对应的列表位置发生变化。</summary>
    private System.Action Remember()
    {
        if (!page.gameObject.activeInHierarchy || filter == null) return null;
        var expression = filter;
        bool forUpgrade = upgrade;
        var point = centre;
        float zoom = scale;
        long id = selected >= 0 && selected < matches.Count ? matches[selected].id : -1;
        return () =>
        {
            Show(expression, forUpgrade);
            scale = Mathf.Clamp(zoom, fit, maximum);
            MoveTo(point, matches.FindIndex(actor => actor.id == id));
        };
    }

    internal void Close()
    {
        if (!page.gameObject.activeSelf) return;
        page.gameObject.SetActive(false);
        settings.gameObject.SetActive(true);
    }

    private void OnDisable()
    {
        matches.Clear();
        residents.Clear();
        nearby.Clear();
        filter = null;
        observed = default;
    }

    private void OnDestroy()
    {
        if (image != null) Destroy(image);
    }

    private void Update()
    {
        if (filter == null) return;
        if (Config.worldLoading || !Config.game_loaded) { Close(); return; }
        if (Config.paused || Time.unscaledTime < refreshAt) return;
        RefreshMatches();
        Draw();
    }

    // 只在打开结果及世界运行时定期重算条件，平移和缩放只投影已匹配的人物。
    private void RefreshMatches()
    {
        refreshAt = Time.unscaledTime + 1;
        var current = selected >= 0 && selected < matches.Count ? matches[selected] : null;
        matches.Clear();
        residents.Clear();
        foreach (var actor in World.world.units.getSimpleList())
        {
            if (!actor.isAlive() || actor.current_tile == null) continue;
            bool eligible = upgrade
                ? UpgradeRainService.ResolveCultisysIds(actor.GetExtend(), filter).Length > 0
                : filter.Length == 0 || ActorFilterExpression.EvaluateActor(filter, actor);
            if (eligible) matches.Add(actor);
        }
        selected = current == null ? -1 : matches.IndexOf(current);
        previous.interactable = next.interactable = matches.Count > 0;
        long count = matches.Count;
        if (!upgrade)
        {
            foreach (City city in World.world.cities.list)
            foreach (var visitor in Autonomy.PopulationRegister.Visitors(city, true, filter))
            {
                count += visitor.Count;
                residents.Add((visitor.Point, visitor.Open));
            }
        }
        total.text = string.Format(T("MatchCount"), count);
        observed = default;
    }

    private void FitWorld()
    {
        fit = Mathf.Min((Width - 6f) / MapBox.width, (Height - 6f) / MapBox.height);
        maximum = Mathf.Max(fit, Mathf.Min(Width / (float)Columns, Height / (float)Rows) * .75f);
        scale = fit;
        MoveTo(new Vector2(MapBox.width, MapBox.height) * .5f);
    }

    private void MoveTo(Vector2 point, int match = -1)
    {
        centre = new Vector2(Mathf.Clamp(point.x, .5f, MapBox.width - .5f), Mathf.Clamp(point.y, .5f, MapBox.height - .5f));
        if (selected != match) observed = default;
        selected = match;
        Draw();
    }

    private void Step(int direction)
    {
        if (matches.Count == 0) return;
        int start = selected < 0 && direction < 0 ? 0 : selected;
        int index = (start + direction + matches.Count) % matches.Count;
        MoveTo(matches[index].current_position, index);
    }

    private void Zoom(float steps, Vector2 offset) => TransformView(Mathf.Pow(1.35f, steps), offset, Vector2.zero);

    /// <summary>让旧中心指向的地块随手势中心一起移动，触及地图边缘时由 MoveTo 限位。</summary>
    private void TransformView(float factor, Vector2 offset, Vector2 delta)
    {
        float before = scale;
        scale = Mathf.Clamp(scale * factor, fit, maximum);
        if (scale == fit) { FitWorld(); return; }
        MoveTo(centre + offset / before - (offset + delta) / scale,
            offset == Vector2.zero && delta == Vector2.zero ? selected : -1);
    }

    private void Pick(Vector2 offset)
    {
        Vector2 point = centre + offset / scale;
        float best = 25f;
        int found = -1;
        for (int i = 0; i < matches.Count; i++)
        {
            float distance = ((Vector2)matches[i].current_position - point).sqrMagnitude * scale * scale;
            if (distance >= best) continue;
            best = distance;
            found = i;
        }
        if (found < 0 && World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) == null) return;
        System.Func<Actor> open = null;
        foreach (var resident in residents)
        {
            float distance = (resident.Point - point).sqrMagnitude * scale * scale;
            if (distance >= best) continue;
            best = distance;
            open = resident.Open;
        }
        if (open?.Invoke() is { } chosen)
        {
            RefreshMatches();
            found = matches.IndexOf(chosen);
            if (found < 0) { found = matches.Count; matches.Add(chosen); }
        }
        MoveTo(found < 0 ? point : (Vector2)matches[found].current_position, found);
    }

    private void Draw()
    {
        var origin = centre - new Vector2(Width, Height) * (.5f / scale);
        var focus = Vector2Int.FloorToInt(centre);
        var area = new RectInt(focus.x - Columns / 2, focus.y - Rows / 2, Columns, Rows);
        bool moved = !area.Equals(observed);
        if (moved) nearby.Clear();
        DrawLand(origin);
        foreach (var visitor in residents)
        {
            var spot = Vector2Int.FloorToInt((visitor.Point - origin) * scale);
            Mark(spot.x, spot.y, scale >= 2 ? 2 : 1);
        }
        for (int i = 0; i < matches.Count; i++)
        {
            var actor = matches[i];
            Vector2 point = actor.current_position;
            if (moved && area.Contains(Vector2Int.FloorToInt(point))) nearby.Add(actor);
            var pixel = Vector2Int.FloorToInt((point - origin) * scale);
            Mark(pixel.x, pixel.y, scale >= 2 ? 3 : 2);
        }
        Actor chosen = selected >= 0 ? matches[selected] : null;
        if (chosen != null)
        {
            var pin = Vector2Int.FloorToInt(((Vector2)chosen.current_position - origin) * scale);
            Mark(pin.x, pin.y, 4);
            Put(pin.x, pin.y, Color.white);
        }
        DrawFrame(area, origin);
        image.SetPixels32(pixels);
        image.Apply(false);
        if (moved)
        {
            observed = area;
            nearby.Sort(static (a, b) => b.current_position.y.CompareTo(a.current_position.y));
            detail.Observe(area, nearby, chosen, upgrade ? null : filter);
            count.text = string.Format(T("NearMatches"), nearby.Count);
            coordinates.text = $"{focus.x} · {focus.y}";
        }
        subject.text = chosen != null ? chosen.getName() : T(matches.Count == 0 ? "None" : "FindMatch");
        ratio.text = $"{scale / fit:0.#}×";
        minus.interactable = scale > fit;
        plus.interactable = scale < maximum;
    }

    // 采样量由窗口决定，世界再大也只用一张固定大小的图。不依赖原版远景贴图是否已刷新。
    private void DrawLand(Vector2 origin)
    {
        Color32 outside = new(8, 27, 34, 236);
        for (int y = 0; y < Height; y++)
        {
            int row = Mathf.FloorToInt(origin.y + (y + .5f) / scale);
            for (int x = 0; x < Width; x++)
            {
                int col = Mathf.FloorToInt(origin.x + (x + .5f) / scale);
                var tile = World.world.GetTile(col, row);
                if (tile == null) { pixels[y * Width + x] = outside; continue; }
                var color = tile.getColor();
                pixels[y * Width + x] = new Color32((byte)(color.r * .65f), (byte)(color.g * .77f), (byte)(color.b * .82f), 255);
            }
        }
    }

    private void Mark(int x, int y, int radius)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height) return;
        for (int j = -radius; j <= radius; j++)
        for (int i = -radius; i <= radius; i++)
        {
            int d = Mathf.Abs(i) + Mathf.Abs(j);
            if (d <= radius) Put(x + i, y + j, d == radius ? Outline : Pin);
        }
    }

    private void DrawFrame(RectInt area, Vector2 origin)
    {
        var low = Vector2Int.FloorToInt(((Vector2)area.min - origin) * scale);
        var high = Vector2Int.CeilToInt(((Vector2)area.max - origin) * scale);
        int length = Mathf.Clamp((high.y - low.y) / 2, 1, 8);
        for (int corner = 0; corner < 4; corner++)
        {
            int dx = corner % 2 == 0 ? 1 : -1, dy = corner < 2 ? 1 : -1;
            int x = dx > 0 ? low.x : high.x, y = dy > 0 ? low.y : high.y;
            for (int i = 0; i < length; i++)
            {
                Put(x + dx * i, y - dy, Outline);
                Put(x - dx, y + dy * i, Outline);
                Put(x + dx * i, y, Style.Jade);
                Put(x, y + dy * i, Style.Jade);
            }
        }
    }

    private void Put(int x, int y, Color32 color)
    {
        if ((uint)x < Width && (uint)y < Height) pixels[y * Width + x] = color;
    }
}
