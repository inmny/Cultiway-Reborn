using NeoModLoader.api;
using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Artifacts;
using Newtonsoft.Json;
using Cultiway.Content.UI.Atlas;
using Cultiway.Core.Chronicles;
using Cultiway.UI;
using Cultiway.UI.Prefab;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;
using static Cultiway.UI.CreatureInfoPages.ActorOverview;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>人物志的只读卷。导航只存世界内编号，不向原版申请人物或改变当前选择。</summary>
public sealed class WindowMemorial : AbstractWideWindow<WindowMemorial>
{
    internal const string Id = "Cultiway.UI.Memorial";
    private static WindowMemorial instance;
    private static (Chronicle World, long Person, int Mode) request;
    private readonly Stack<(long Person, int Mode, int Index, Action Restore)> trail = new();
    private Chronicle book;
    private long person;
    private Witness subject;
    private int mode, index;
    private UiJournal journal;
    private LifeScroll life;
    private KinScroll kin;
    private readonly Tab[] tabs = new Tab[4];
    private Tab previous, next, watch, back, period, native;
    private Text heading, stamp, rank, signature, page, note, cause;
    private Image sprite, weapon;
    private RectTransform figure;
    private readonly Image[] ornaments = new Image[Cultiway.UI.CreatureInfoPages.ActorProfile.MaxArtifacts];
    private readonly Image[] motes = new Image[18];
    private Tab stance;
    private int equipped, paintedFrame = -1;
    private bool meditating;
    private RawImage painting;
    private Texture2D owned;
    private bool original;
    private Fact[] images;
    private Fact[] facts;
    private Fact end;

    /// <summary>从活人、故人关系图或史册进入同一卷。跨人追访保留卷内历史。</summary>
    internal static void Open(long id, int chapter = 0)
    {
        if (id <= 0) return;
        if (instance != null && instance.book == WorldChronicle.Book && instance.isActiveAndEnabled)
        {
            if (instance.person != id) instance.trail.Push(instance.Capture());
            instance.Visit(id, chapter);
            return;
        }
        request = (WorldChronicle.Book, id, chapter);
        ScrollWindow.showWindow(Id);
    }

    /// <summary>旧事实只提供有来源的查阅操作。</summary>
    internal static (Sprite Icon, string Action, Action Open) Link(Fact fact, Witness owner)
    {
        var icon = UiResources.GetSprite("cultiway/icons/cultilog/log_cat_book");
        var item = fact.Parties.FirstOrDefault(p => p.Role is "item" or "work");
        if (!string.IsNullOrEmpty(item.Key)) return (icon, T("Provenance"), () => WindowChronicle.Open(item));
        var other = fact.Parties.FirstOrDefault(p => p.Key != owner.Key && Chronicle.PersonId(p) > 0);
        long id = Chronicle.PersonId(other);
        if (id <= 0) return (icon, null, null);
        return (icon, T("ViewRecord"), () => Open(id));
    }

    protected override void Init()
    {
        instance = this;
        UiWideWindowFit.Attach(BackgroundTransform);
        var context = UiWindowContext.Bind(BackgroundTransform);
        journal = new UiJournal(context, UiVolume.Portrait);
        journal.Remember(() =>
        {
            var here = Capture();
            var chain = trail.ToArray();
            var origin = book;
            return () =>
            {
                if (origin != WorldChronicle.Book) return;
                trail.Clear();
                for (int i = chain.Length - 1; i >= 0; i--) trail.Push(chain[i]);
                Restore(here);
            };
        });
        var stage = journal.Stage;
        ActorPortraitStage.CreateMotes(stage, motes);
        figure = Block(stage, "Portrait", 0, 0, 246, 200, Color.clear).rectTransform;
        sprite = Block(figure, "OldFrame", 64, 47, 118, 118, Color.white);
        sprite.preserveAspect = true;
        painting = new GameObject("InkPortrait", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        painting.transform.SetParent(figure, false);
        painting.raycastTarget = false;
        Place(painting.rectTransform, 27, 22, 192, 168);
        weapon = Block(figure, "Weapon", 137, 58, 92, 92, Color.white);
        weapon.preserveAspect = true;
        for (int i = 0; i < ornaments.Length; i++)
        {
            ornaments[i] = Block(stage, "Equipped", 0, 0, 52, 52, Color.white);
            ornaments[i].preserveAspect = true;
        }
        stance = new Tab(stage, "Stance", 6, 2, 62, 24, null, () =>
        {
            meditating = !meditating;
            Pose();
        });
        Art(stage, "Signer", 36, 171, 174, 31, UiInk.Wash);
        signature = Label(stage, "Name", 42, 171, 162, 31, 16, Style.Ivory, TextAnchor.MiddleCenter);
        signature.color = Style.Ivory;
        signature.supportRichText = false;
        previous = new Tab(stage, "EarlierPortrait", 18, 217, 33, 26, null, () => ShowFrame(index - 1));
        next = new Tab(stage, "LaterPortrait", 195, 217, 33, 26, null, () => ShowFrame(index + 1));
        previous.Text.text = "<";
        next.Text.text = ">";
        Art(stage, "DateWash", 49, 214, 148, 31, UiInk.Wash);
        page = Label(stage, "Time", 52, 217, 142, 26, 11, Style.Ivory, TextAnchor.MiddleCenter);
        page.color = Style.Ivory;
        native = new Tab(stage, "Appearance", 164, 2, 76, 24, null, () => { original = !original; DisplayAppearance(); });
        var paper = journal.Details;
        heading = Label(paper, "Name", 3, 5, 246, 35, 17, Style.Gold);
        heading.supportRichText = false;
        stamp = Label(paper, "Moment", 3, 41, 247, 20, 11, Style.Muted);
        Rule(paper, 3, 68, 250);
        rank = Label(paper, "Stage", 3, 74, 249, 26, 13, Style.Jade);
        cause = Label(paper, "Ending", 3, 102, 248, 34, 11, Style.Ivory);
        cause.horizontalOverflow = HorizontalWrapMode.Wrap;
        cause.supportRichText = false;
        Fit(cause, 9);
        note = Label(paper, "Evidence", 3, 140, 247, 68, 12, Style.Ivory, TextAnchor.UpperLeft);
        note.horizontalOverflow = HorizontalWrapMode.Wrap;
        note.supportRichText = false;
        note.resizeTextForBestFit = false;
        note.fontSize = 12;
        watch = new Tab(paper, "Memorize", 3, 218, 116, 27, null, Pin);
        new Tab(paper, "OpenChronicle", 126, 218, 122, 27, null, () => WindowChronicle.Open(subject)).Text.text = T("SourceBook");
        var dates = Page("MemorialLife");
        LifeScroll.Setup(dates, context.ScrollbarTemplate);
        life = dates.GetComponent<LifeScroll>();
        var graph = Page("MemorialKin");
        KinScroll.Setup(graph);
        kin = graph.GetComponent<KinScroll>();
        period = new Tab(journal.Spread, "KinYear", 502, 15, 76, 25, null, () => ShowYear(index + 1));
        back = new Tab(journal.Navigation, "EarlierPerson", 6, 5, 72, 29, null, () => Restore(trail.Pop()));
        string[] labels = { "AppearanceBook", "Life", "Relations", "Afterlife" };
        for (int i = 0; i < tabs.Length; i++)
        {
            int pick = i;
            tabs[i] = new Tab(journal.Navigation, labels[i], 84 + 123 * i, 5, 120, 29, null, () => Select(pick));
        }
        CreatureInfoPage Page(string key)
        {
            var page = CreatureInfoPage.Instantiate(journal.Spread, pName: key);
            Place((RectTransform)page.transform, 0, 0, 600, 277);
            page.gameObject.SetActive(false);
            return page;
        }
    }

    public override void OnNormalEnable()
    {
        book = WorldChronicle.Book;
        if (request.World == book && request.Person > 0) Visit(request.Person, request.Mode);
        request = default;
    }

    private (long, int, int, Action) Capture() => (person, mode, index, mode == 2 ? kin.Remember() : mode == 0 ? null : life.Remember());

    private void Restore((long Person, int Mode, int Index, Action Restore) state)
    {
        Visit(state.Person, state.Mode);
        if (mode == 0 && state.Index != index) ShowFrame(state.Index);
        if (mode == 2) ShowYear(state.Index);
        state.Restore?.Invoke();
    }

    /// <summary>画卷按本人的时间线取证。切换对象时重新解析头像和事实。</summary>
    private void Visit(long id, int chapter)
    {
        person = id;
        end = People.Departure(id);
        images = book.Memories(id).Where(x => x.Kind == "Portrait" && Chronicle.PersonId(x.Lead) == id || x.Kind == "Departed")
            .OrderBy(f => f.At.Time).ThenBy(f => f.Id).ToArray();
        var unit = World.world.units.get(id);
        var title = end != null ? People.PastName(id, end) : unit?.data?.name ?? images.LastOrDefault()?.Lead.Name;
        facts = People.Biography(id, title);
        title ??= facts.SelectMany(f => f.Parties).FirstOrDefault(w => Chronicle.PersonId(w) == id).Name;
        subject = new Witness(WorldChronicle.Person(id), string.IsNullOrEmpty(title) ? "#" + id : title);
        original = meditating = false;
        back.Text.text = "<  " + T("Back");
        back.Select(false, trail.Count > 0);
        Select(chapter);
    }

    private void Select(int chapter)
    {
        if (book != WorldChronicle.Book) return;
        mode = chapter;
        life.ClearWorldBinding();
        kin.ClearWorldBinding();
        ClearFrame();
        journal.ShowSpread(mode != 0);
        kin.gameObject.SetActive(mode == 2);
        life.gameObject.SetActive(mode is 1 or 3);
        period.Button.gameObject.SetActive(mode == 2 && images.Length > 0);
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i].Text.text = T(tabs[i].Button.name);
            tabs[i].Select(i == mode, i != 3 || end != null);
        }
        if (mode == 0) ShowFrame(images.Length - 1);
        else if (mode == 2) ShowYear(images.Length);
        else life.Past(subject, mode == 3 ? People.Legacy(person) : facts, mode == 3);
        UiInkVolume.Turn(mode == 0 ? journal.Details : journal.Spread);
    }

    /// <summary>时间签依次切到留影年份，完整图可看到后世传承。</summary>
    private void ShowYear(int target)
    {
        index = target > images.Length ? 0 : target;
        int year = index == images.Length ? int.MaxValue : images[index].At.Year;
        period.Text.text = year == int.MaxValue ? T("AllYears") : string.Format(T("PastYear"), year);
        kin.Past(person, year);
        period.Button.transform.SetAsLastSibling();
    }

    /// <summary>从保存的表型还原站姿。按真实记录选择该时点的境界、物件与归属。</summary>
    private void ShowFrame(int target)
    {
        ClearFrame();
        index = Mathf.Clamp(target, 0, Math.Max(0, images.Length - 1));
        var moment = images.ElementAtOrDefault(index);
        var model = moment == null ? null : People.Portrait(person, moment);
        signature.text = moment?.Lead.Name is { Length: > 0 } recorded ? recorded : subject.Name;
        heading.text = subject.Name + "   ·   " + T(end == null ? "AppearanceBook" : "LatePerson");
        previous.Select(false, index > 0);
        next.Select(false, index + 1 < images.Length);
        page.text = moment == null ? T("NoPortrait") : string.Format(T("PortraitAt"), moment.At.Year, model.Age);
        stamp.text = moment == null ? "" : string.Format(T("PictureIndex"), index + 1, images.Length);
        sprite.sprite = model?.Render(person, out owned);
        sprite.enabled = sprite.sprite != null;
        if (model?.Adult == true && model.Scholar)
            painting.texture = ActorPortraitStage.Paint(model.Sex == ActorSex.Female, model.Skin, model.Shade, ColorAsset.getExistingColorAsset(model.Dye ?? "")?.getColorMainSecond() ?? Color.white);
        if (!string.IsNullOrEmpty(model?.Weapon))
        {
            ActorPortraitStage.BindWeapon(weapon, AssetManager.items.get(model.Weapon), ColorAsset.getExistingColorAsset(model.Dye ?? ""));
        }
        if (moment?.Attachments != null)
        {
            foreach (string part in moment.Attachments)
            {
                if (equipped == ornaments.Length) break;
                var item = JsonConvert.DeserializeObject<PortraitRecord.Ornament>(part);
                var icon = ArtifactAppearanceRenderer.HistoricalIcon(item.Shape);
                if (icon == null) continue;
                var display = ornaments[equipped++];
                display.sprite = icon;
                display.enabled = true;
                UiTooltip.Set(display.gameObject, item.Name, page.text);
                display.gameObject.GetComponent<TipButton>().showOnClick = false;
            }
        }
        DisplayAppearance();
        var evidence = facts.Where(f => moment == null || f.At.Time <= moment.At.Time &&
            (model.Through < 0 || f.Id <= model.Through)).ToArray();
        var level = evidence.FirstOrDefault(f => f.Lead.Key == subject.Key && f.Kind is "Advance" or "Granted")?.Role("level").Name;
        rank.text = model?.Stage ?? level ?? T("AppearanceBook");
        cause.text = string.Join("  ·  ", moment?.Parties.Skip(1).Where(w => w.Name.Length > 0).Select(w => w.Name) ?? Array.Empty<string>());
        if (moment?.Kind == "Departed" && cause.text.Length == 0) cause.text = T("LatePerson");
        var brief = Narrator.Current.Write(evidence.Take(6).ToArray(), subject.Key, Prose.Brief, book);
        note.text = string.Join("", brief.Select(x => x.Text).Take(2));
        ShowPin();
        UiInkVolume.Turn(journal.Stage);
    }

    private void ShowPin()
    {
        bool saved = book.Watching(subject.Key);
        watch.Text.text = T(saved ? "Remembered" : "PinPerson");
        watch.Select(saved);
    }

    private void Pin()
    {
        bool pin = !book.Watching(subject.Key);
        book.Watch(subject.Key, pin);
        if (pin && World.world.units.get(person) is { } actor && actor.isAlive()) People.Remember(actor, T("PinPerson"), true);
        ShowPin();
    }

    /// <summary>同一时期保留两种图像，换装束只切可见层，不重建图集。</summary>
    private void DisplayAppearance()
    {
        painting.enabled = painting.texture != null && !original;
        sprite.enabled = !painting.enabled && sprite.sprite != null;
        native.Button.gameObject.SetActive(painting.texture != null);
        native.Text.text = T(original ? "Painting" : "Costume");
        stance.Button.gameObject.SetActive(painting.enabled);
        Place(weapon.rectTransform, painting.enabled ? 137 : 134, painting.enabled ? 58 : 63, 92, 92);
        Pose();
    }

    private void Pose()
    {
        weapon.enabled = weapon.sprite != null && !(painting.enabled && meditating);
        stance.Text.text = T(meditating ? "StandPose" : "SitPose");
        ActorPortraitStage.PaintPose(painting, Time.unscaledTime, meditating, ref paintedFrame);
    }

    private void Update()
    {
        if (book != null && book != WorldChronicle.Book) { GetComponent<ScrollWindow>().clickHide(); return; }
        if (book == null || mode != 0 || !figure.gameObject.activeInHierarchy) return;
        float time = Time.unscaledTime;
        ActorPortraitStage.PaintPose(painting, time, meditating, ref paintedFrame);
        ActorPortraitStage.FloatEquipment(ornaments, equipped, time, 246, 190, figure);
        ActorPortraitStage.Drift(motes, time, 246, 190);
    }

    private void ClearFrame()
    {
        paintedFrame = -1;
        weapon.sprite = null;
        weapon.enabled = false;
        equipped = 0;
        foreach (var item in ornaments)
        {
            item.sprite = null;
            item.enabled = false;
            UiTooltip.Clear(item.gameObject);
        }
        if (owned != null) { Destroy(sprite.sprite); Destroy(owned); owned = null; }
        if (painting.texture != null) Destroy(painting.texture);
        painting.texture = null;
        sprite.sprite = null;
    }

    public override void OnNormalDisable()
    {
        life.ClearWorldBinding();
        kin.ClearWorldBinding();
        trail.Clear();
        ClearFrame();
        end = null;
        book = null;
        facts = images = Array.Empty<Fact>();
    }
}
