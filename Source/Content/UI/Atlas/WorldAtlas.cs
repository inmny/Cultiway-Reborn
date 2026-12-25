using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.Content.UI.Atlas;

/// <summary>六类经营对象共用实际地图和一册侧栏。地图定位与打开经营窗口各自独立。</summary>
internal sealed partial class WorldAtlas : MonoBehaviour
{
    internal enum Layer { Sect, Kingdom, Village, Railway, Region, Realm, Wakan }
    // 第一个宗门或地貌可能恰好拥有零号。手绘地区使用负号，与天然地区隔开。
    private const long DirectoryId = long.MinValue;
    private const int Capacity = 4;
    private InputField search;
    private Text mapTitle;
    private readonly (Image icon, Text amount)[] facts = new (Image, Text)[3];
    private long[] priorUnits;
    private long primary;
    private static WorldAtlas instance;
    private RectTransform root, sheet;
    private AtlasOverlay overlay;
    private Image emblem, landmark;
    private Text title, description, count, empty;
    private Tab previous, next, directory, locate, inspect;
    private readonly Tab[] layers = new Tab[7], chapters = new Tab[3];
    private readonly EntryView[] visible = new EntryView[Capacity];
    private readonly List<Entry> entries = new();
    private readonly Stack<(Layer layer, long id, int chapter, int page, string query, View view)> history = new();
    private Layer layer;
    private long id;
    private int chapter, page;
    private View original, suspended;
    private bool behindWindow;
    private float refreshAt;
    private Vector2? anchor;
    private long? mapRealm;
    private readonly HashSet<(Layer layer, long key)> editors = new();

    /// <summary>草稿留在原窗口，卷册只记录从哪一份编辑中暂时切来。</summary>
    internal static void FromEditor(Layer layer, long key)
    {
        Open(layer, key);
        if (instance != null && instance.isActiveAndEnabled) instance.editors.Add((layer, key));
    }

    internal static bool ReturnToEditor(Layer layer, long key) =>
        instance != null && instance.editors.Remove((layer, key));
    private Action openDetail;
    private string[] topics;
    private static string T(string key) => ("Cultiway.Atlas." + key).Localize();
    private static string F(string key, params object[] values) => string.Format(T(key), values);
    private static Sprite Icon(string path) => UiResources.GetSprite(path) ?? UiResources.GetSprite(UiIcons.World);
    private static Vector2 Centre(WorldTile tile) => new(tile.x + .5f, tile.y + .5f);

    /// <summary>本次浏览的相机位置、缩放与所属世界。地图图层放在独立画布上。</summary>
    private readonly struct View
    {
        private readonly Vector3 position;
        private readonly float zoom;
        private readonly long? following;
        private readonly long? world;
        internal View(Transform camera)
        {
            position = camera.position;
            zoom = World.world.camera.orthographicSize;
            world = ModClass.I.SubWorldManager.FocusedInstanceId;
            following = MoveCamera.getFocusUnit()?.id;
        }
        internal void Restore()
        {
            var worlds = ModClass.I.SubWorldManager;
            var prior = world;
            if (prior != null && !worlds.Worlds.Any(w => w.InstanceId == prior))
            {
                worlds.FocusMainWorld();
                return;
            }
            if (worlds.FocusedInstanceId != world)
            {
                if (world.HasValue) worlds.Focus(world.Value);
                else worlds.FocusMainWorld();
            }
            MoveCamera.instance.transform.position = position;
            MoveCamera.instance.forceZoom(zoom);
            var unit = following.HasValue ? World.world.units.get(following.Value) : null;
            MoveCamera.setFocusUnit(unit != null && unit.isAlive() ? unit : null);
        }
    }

    private static View Capture() => new(MoveCamera.instance.transform);

    internal static void Toggle()
    {
        if (instance != null && instance.isActiveAndEnabled) { instance.Close(); return; }
        if (ModClass.I.SubWorldManager.FocusedInstanceId is long focused) Open(Layer.Realm, focused);
        else Open(Layer.Sect);
    }

    /// <summary>世界工具、经营窗口和原版查勘均经此处进入。只记录首次进入时的视野。</summary>
    internal static void Open(Layer target, long key = DirectoryId)
    {
        if (!Config.game_loaded || Config.worldLoading) return;
        if (instance == null)
        {
            var host = new GameObject("WorldAtlas", typeof(RectTransform));
            host.transform.SetParent(CanvasMain.instance.canvas_ui.transform, false);
            UiLayout.Stretch((RectTransform)host.transform);
            instance = host.AddComponent<WorldAtlas>();
            instance.Build();
            host.SetActive(false);
        }
        if (!instance.gameObject.activeSelf)
        {
            instance.original = Capture();
            instance.id = DirectoryId;
            instance.gameObject.SetActive(true);
        }
        if (ScrollWindow.isWindowActive()) ScrollWindow.hideAllEvent(false);
        instance.RestoreUnits();
        instance.behindWindow = false;
        instance.sheet.gameObject.SetActive(true);
        if (instance.layer == target && instance.id == key && key != DirectoryId)
        {
            instance.Refresh();
            return;
        }
        instance.history.Clear();
        instance.Select(target, key, false);
    }

    /// <summary>世界销毁时释放所有指向旧对象的回调，不再尝试恢复旧地图。</summary>
    internal static void ClearWorldState()
    {
        if (instance == null) return;
        instance.gameObject.SetActive(false);
        Destroy(instance.gameObject);
        instance = null;
    }

    private void Build()
    {
        root = (RectTransform)transform;
        // 底栏和世界消息始终在描边、图钉之上。
        root.SetAsFirstSibling();
        var ink = new GameObject("Paths", typeof(RectTransform), typeof(CanvasRenderer), typeof(AtlasOverlay));
        ink.transform.SetParent(root, false);
        overlay = ink.GetComponent<AtlasOverlay>();
        UiLayout.Stretch(overlay.rectTransform);
        overlay.raycastTarget = false;
        sheet = Block(root, "Sheet", 0, 0, 244, 334, new Color32(3, 21, 29, 250)).rectTransform;
        sheet.GetComponent<Image>().raycastTarget = true;
        sheet.gameObject.AddComponent<UiJournalScope>();
        sheet.anchorMin = sheet.anchorMax = sheet.pivot = Vector2.one;
        sheet.anchoredPosition = new Vector2(-7, -8);
        sheet.GetComponent<Image>().color = Color.clear;
        UiMapSheet.Bind(sheet);
        Art(sheet, "Title", 31, 7, 182, 23, UiInk.Wash);
        var heading = Label(sheet, "AtlasName", 60, 7, 124, 22, 12, Style.Gold, TextAnchor.MiddleCenter);
        heading.color = Style.Ivory;
        heading.text = T("Title");
        Action(Art(sheet, "Close", 213, 7, 21, 21, UiResources.Dismiss), Close);
        Action(Art(sheet, "Back", 10, 7, 21, 21, UiResources.Back), Back);
        for (int i = 0; i < layers.Length; i++)
        {
            var choice = (Layer)i;
            layers[i] = new Tab(sheet, choice.ToString(), 11 + i % 4 * 55, 30 + i / 4 * 22, 55, 22, null,
                () => Select(choice, DirectoryId));
        }
        Rule(sheet, 12, 76, 220);
        Art(sheet, "Seal", 12, 81, 39, 39, UiResources.Socket);
        emblem = Block(sheet, "Emblem", 17, 86, 29, 29, Color.white);
        emblem.preserveAspect = true;
        title = Label(sheet, "Name", 56, 79, 175, 18, 12, Style.Gold);
        description = Label(sheet, "Summary", 56, 97, 175, 28, 9, Style.Ivory, TextAnchor.UpperLeft);
        for (int i = 0; i < facts.Length; i++)
        {
            var symbol = Block(sheet, "Metric" + i, 55 + i * 59, 101, 17, 17, Color.white);
            symbol.preserveAspect = true;
            symbol.raycastTarget = true;
            facts[i] = (symbol, Label(sheet, "Value" + i, 74 + i * 59, 100, 40, 20, 10, Style.Ivory));
        }
        for (int i = 0; i < chapters.Length; i++)
        {
            int index = i;
            chapters[i] = new Tab(sheet, "Topic" + i, 11 + i * 74, 126, 74, 22, null, () =>
            {
                chapter = index;
                page = 0;
                Refresh();
            });
        }
        search = UiSearchField.Create(sheet, "Search", "", T("Search"), 222, 22).Input;
        StyleSearch(search);
        Place((RectTransform)search.transform, 11, 125, 222, 22);
        search.onValueChanged.AddListener(_ => { page = 0; Refresh(); });
        empty = Label(sheet, "Empty", 18, 179, 208, 60, 10, Style.Muted, TextAnchor.MiddleCenter);
        for (int i = 0; i < Capacity; i++)
        {
            int index = i;
            visible[i] = new EntryView(root, sheet, i, () => Choose(index));
        }
        landmark = Art(root, "Location", 0, 0, 29, 29, UiResources.Socket);
        landmark.rectTransform.anchorMin = landmark.rectTransform.anchorMax = new Vector2(.5f, .5f);
        Action(landmark, () => Inspect());
        var image = Block(landmark.transform, "Icon", 4, 4, 21, 21, Color.white);
        image.preserveAspect = true;
        var caption = Art(landmark.transform, "Caption", -38, -18, 105, 18, UiResources.Choice);
        mapTitle = Label(caption.transform, "Text", 5, 0, 90, 18, 10, Style.Gold, TextAnchor.MiddleCenter);
        mapTitle.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -1);
        sheet.SetAsLastSibling();
        previous = new Tab(sheet, "Previous", 13, 274, 46, 21, UiIcons.Previous, () => Turn(-1));
        next = new Tab(sheet, "Next", 185, 274, 46, 21, UiIcons.Next, () => Turn(1));
        count = Label(sheet, "Count", 60, 274, 124, 21, 9, Style.Muted, TextAnchor.MiddleCenter);
        Rule(sheet, 12, 297, 220);
        directory = new Tab(sheet, "Directory", 11, 299, 74, 24, null, () => Select(layer, DirectoryId));
        locate = new Tab(sheet, "Locate", 85, 299, 74, 24, null, FocusArea);
        inspect = new Tab(sheet, "Inspect", 159, 299, 74, 24, null, Inspect);
    }

    /// <summary>行和地图图钉只记录可见序号，复用后按当前页面取对象。</summary>
    private sealed class EntryView
    {
        internal readonly Image Surface, Pin;
        private readonly Text name, subtitle;
        private string lastName, lastNote;
        private readonly Image icon;
        internal EntryView(Transform map, Transform panel, int index, UnityEngine.Events.UnityAction select)
        {
            Surface = Art(panel, "Item" + index, 11, 150 + index * 31, 222, 30, UiResources.Leaf);
            Action(Surface, select);
            icon = Block(Surface.transform, "Icon", 8, 4, 22, 22, Color.white);
            icon.preserveAspect = true;
            name = Label(Surface.transform, "Name", 36, 1, 177, 15, 10, Style.Gold);
            subtitle = Label(Surface.transform, "Note", 36, 15, 178, 14, 8, Style.Ivory);
            Pin = Art(map, "Pin" + index, 0, 0, 23, 23, UiResources.Socket);
            Pin.rectTransform.anchorMin = Pin.rectTransform.anchorMax = new Vector2(.5f, .5f);
            Action(Pin, select);
            Block(Pin.transform, "Icon", 3, 3, 17, 17, Color.white).preserveAspect = true;
        }
        internal void Show(Entry item)
        {
            Surface.gameObject.SetActive(item != null);
            Pin.gameObject.SetActive(false);
            if (item == null) return;
            var portrait = item.PersonId > 0 ? World.world.units.get(item.PersonId) : null;
            icon.sprite = portrait != null && portrait.isAlive() ? ActorPortraitStage.Frame(portrait) ?? item.Icon : item.Icon;
            Pin.transform.GetChild(0).GetComponent<Image>().sprite = icon.sprite;
            name.text = item.Name;
            subtitle.text = item.Note;
            name.color = item.Choose != null || item.Point.HasValue ? UiTheme.Current.Ink.Gold : UiTheme.Current.Ink.Ivory;
            string tip = item.BookId > 0 && Knowledge.BookIntroduction.For(World.world.books.get(item.BookId)) is { } intro
                ? intro.Full + "\n" + item.Note : item.Note;
            if (lastName != item.Name || lastNote != tip)
            {
                lastName = item.Name;
                lastNote = tip;
                UiTooltip.Set(Surface.gameObject, item.Name, tip);
                UiTooltip.Set(Pin.gameObject, item.Name, tip);
            }
        }
    }

    private void Turn(int step)
    {
        page += step;
        Paint();
    }

    private void Choose(int index)
    {
        int at = page * Capacity + index;
        if (at >= entries.Count) return;
        var item = entries[at];
        if (!StillPresent()) { Refresh(); return; }
        if (item.Choose != null) item.Choose();
        else if (item.Point.HasValue) Focus(item.Point.Value);
    }

    private void Inspect()
    {
        long active = id;
        Refresh();
        if (active == id) openDetail?.Invoke();
    }

    private void Select(Layer target, long key, bool remember = true)
    {
        if (remember && (layer != target || id != key)) history.Push((layer, id, chapter, page, search.text, Capture()));
        search.SetTextWithoutNotify("");
        layer = target;
        id = key;
        chapter = page = 0;
        Refresh();
        if (remember && anchor.HasValue) FocusArea();
        if (target != Layer.Realm && ModClass.I.SubWorldManager.FocusedInstanceId.HasValue)
            ModClass.I.SubWorldManager.FocusMainWorld();
    }

    private void Back()
    {
        if (history.Count == 0) { Close(); return; }
        var prev = history.Pop();
        (layer, id, chapter, page) = (prev.layer, prev.id, prev.chapter, prev.page);
        search.SetTextWithoutNotify(prev.query);
        prev.view.Restore();
        Refresh();
    }

    /// <summary>只在从卷中查看人物时接管原版人物选择，退出人物志后归还。</summary>
    private void RestoreUnits()
    {
        if (priorUnits == null) return;
        SelectedUnit.clear();
        foreach (long key in priorUnits)
        {
            var actor = World.world.units.get(key);
            if (actor != null && actor.isAlive()) SelectedUnit.select(actor, key == primary);
        }
        priorUnits = null;
    }

    /// <summary>玩家从详情明确转去铺轨、查看整网或定位时，把地图交给所选工具。</summary>
    internal static void YieldToMap()
    {
        if (instance != null && instance.isActiveAndEnabled) instance.Dismiss(false);
    }

    /// <summary>在卷中开辟新世界后，随已聚焦的实例展开驻地页。</summary>
    internal static void FollowCreatedRealm(long key)
    {
        if (instance == null || !instance.isActiveAndEnabled) return;
        instance.Select(Layer.Realm, key, false);
        instance.chapter = 1;
        instance.Refresh();
        instance.FocusArea();
        instance.suspended = Capture();
    }

    private void Close() => Dismiss(true);

    private void Dismiss(bool restore)
    {
        RestoreUnits();
        if (restore) original.Restore();
        history.Clear();
        editors.Clear();
        id = DirectoryId;
        entries.Clear();
        openDetail = null;
        overlay.Begin();
        landmark.transform.GetChild(0).GetComponent<Image>().sprite = null;
        emblem.sprite = null;
        gameObject.SetActive(false);
    }

    private bool ViewingPeople => id != DirectoryId &&
        (layer == Layer.Sect && chapter == 1 || layer == Layer.Village && chapter == 2);

    /// <summary>从名录定位疆域或整条铁路，给底栏和右侧卷册预留空间。</summary>
    private void FocusArea()
    {
        // 外出的门人可能离山门很远。只在玩家主动定位时取景，不随移动中的队伍拖动镜头。
        Rect? bounds = null;
        int end = ViewingPeople ? Mathf.Min(entries.Count, (page + 1) * Capacity) : 0;
        for (int i = page * Capacity; i < end; i++)
        {
            var item = entries[i];
            if (item.PersonId == 0 || item.Point is not { } point) continue;
            var box = bounds ?? new Rect(point, Vector2.zero);
            bounds = Rect.MinMaxRect(Mathf.Min(box.xMin, point.x), Mathf.Min(box.yMin, point.y),
                Mathf.Max(box.xMax, point.x), Mathf.Max(box.yMax, point.y));
        }
        if ((bounds ?? overlay.Area) is not { } area)
        {
            if (anchor.HasValue) Focus(anchor.Value);
            return;
        }
        float room = Mathf.Max(.5f, 1f - (sheet.rect.width * sheet.localScale.x + 15) / root.rect.width);
        float zoom = Mathf.Max(area.height / 1.45f, area.width / (1.8f * room * World.world.camera.aspect));
        Focus(area.center, Mathf.Max(15, zoom + 3));
    }

    /// <summary>让焦点落在侧卷左侧可视区中央。</summary>
    private void Focus(Vector2 point, float? size = null)
    {
        if (ModClass.I.SubWorldManager.FocusedInstanceId.HasValue && !mapRealm.HasValue)
            ModClass.I.SubWorldManager.FocusMainWorld();
        MoveCamera.setFocusUnit(null);
        float offset = (sheet.rect.width * sheet.localScale.x + 7) / root.rect.width;
        MoveCamera.instance.forceZoom(size ?? Mathf.Clamp(World.world.camera.orthographicSize, 15, 25));
        float zoom = World.world.camera.orthographicSize;
        MoveCamera.instance.transform.position = new Vector3(point.x + offset * zoom * World.world.camera.aspect,
            point.y - zoom * .15f, MoveCamera.instance.transform.position.z);
    }

    private void Refresh()
    {
        refreshAt = Time.unscaledTime + (id == DirectoryId ? 4f : 1.5f);
        entries.Clear();
        overlay.Begin();
        topics = null;
        anchor = null;
        mapRealm = null;
        openDetail = null;
        inspect.Text.text = T("Details");
        description.enabled = true;
        foreach (var fact in facts)
        {
            fact.icon.enabled = false;
            fact.amount.enabled = false;
        }
        if (id != DirectoryId && !ReadSelection())
        {
            id = DirectoryId;
            chapter = page = 0;
        }
        if (id == DirectoryId) ReadDirectory();
        bool listing = id == DirectoryId;
        search.gameObject.SetActive(listing);
        mapTitle.text = title.text;
        if (listing && !string.IsNullOrWhiteSpace(search.text))
        {
            string query = search.text.Trim();
            entries.RemoveAll(row => (row.Name ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                (row.Note ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0);
        }
        for (int i = 0; i < layers.Length; i++)
        {
            layers[i].Text.text = T(((Layer)i).ToString());
            layers[i].Select(i == (int)layer);
        }
        for (int i = 0; i < chapters.Length; i++)
        {
            bool show = topics != null && i < topics.Length;
            chapters[i].Button.gameObject.SetActive(show);
            if (!show) continue;
            Place((RectTransform)chapters[i].Button.transform, listing ? 56 + i * 79 : 11 + i * 74, listing ? 98 : 126, 74, 22);
            chapters[i].Text.text = T(topics[i]);
            chapters[i].Select(i == chapter);
        }
        directory.Text.text = T("Directory");
        directory.Select(false, id != DirectoryId);
        locate.Text.text = T("Locate");
        locate.Select(false, anchor.HasValue || overlay.Area.HasValue || ViewingPeople && entries.Any(e => e.Point.HasValue));
        inspect.Select(openDetail != null, openDetail != null);
        Paint();
    }

    private void Paint()
    {
        int pages = Mathf.Max(1, (entries.Count + Capacity - 1) / Capacity);
        page = Mathf.Clamp(page, 0, pages - 1);
        count.text = entries.Count == 0 ? "" : $"{page + 1} / {pages}    ·    {entries.Count}";
        previous.Select(false, page > 0);
        next.Select(false, page + 1 < pages);
        empty.text = entries.Count == 0 ? T(id == DirectoryId && search.text.Length == 0 ? "NoPlaces" : "NoEntries") : "";
        for (int i = 0; i < Capacity; i++)
        {
            int at = page * Capacity + i;
            visible[i].Show(at < entries.Count ? entries[at] : null);
        }
    }

    /// <summary>打开原版或卷册详情时临时收起。返回后恢复当时的观察位置与页码。</summary>
    private void LateUpdate()
    {
        if (!Config.game_loaded || Config.worldLoading) return;
        bool blocked = ScrollWindow.isWindowActive() || ScrollWindow.isAnimationActive();
        if (blocked != behindWindow)
        {
            behindWindow = blocked;
            if (blocked) suspended = Capture();
            else { RestoreUnits(); suspended.Restore(); Refresh(); }
            sheet.gameObject.SetActive(!blocked);
        }
        var focused = ModClass.I.SubWorldManager.FocusedInstanceId;
        if (!blocked && (Time.unscaledTime >= refreshAt || (layer == Layer.Realm && id != DirectoryId &&
            (focused == id) != mapRealm.HasValue))) Refresh();
        bool mapped = !blocked && focused == mapRealm;
        overlay.gameObject.SetActive(mapped);
        if (!mapped)
        {
            landmark.gameObject.SetActive(false);
            foreach (var row in visible) row.Pin.gameObject.SetActive(false);
        }
        if (blocked) return;
        float scale = Mathf.Min(1f, (root.rect.height - 77) / sheet.rect.height, root.rect.width * .43f / sheet.rect.width);
        sheet.localScale = Vector3.one * scale;
        if (!mapped) return;
        var ui = CanvasMain.instance.canvas_ui;
        overlay.Project(World.world.camera, ui.renderMode == RenderMode.ScreenSpaceOverlay ? null : ui.worldCamera);
        ShowPin(landmark, mapRealm.HasValue || ViewingPeople ? null : anchor, -1);
        for (int i = 0; i < Capacity; i++)
        {
            int at = page * Capacity + i;
            ShowPin(visible[i].Pin, at < entries.Count ? entries[at].Point : null, i);
        }
    }

    private void ShowPin(Image pin, Vector2? point, int index)
    {
        bool show = point.HasValue;
        if (show)
        {
            Vector2 pos = overlay.Position(point.Value) + Vector2.up * (index < 0 ? 20 : 15);
            var view = root.rect;
            show = pos.x > view.xMin + 12 && pos.x < view.xMax - 12 && pos.y > view.yMin + 65 && pos.y < view.yMax - 15;
            for (int i = -1; show && i < index; i++)
            {
                var prior = i < 0 ? landmark : visible[i].Pin;
                if (prior.gameObject.activeSelf && (prior.rectTransform.anchoredPosition - pos).sqrMagnitude < 625) show = false;
            }
            if (show) pin.rectTransform.anchoredPosition = pos;
        }
        pin.gameObject.SetActive(show);
    }
}
