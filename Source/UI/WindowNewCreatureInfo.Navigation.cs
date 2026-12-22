using System;
using System.Collections.Generic;
using Cultiway.UI.CreatureInfoPages;
using Cultiway.Utils.Extension;

namespace Cultiway.UI;

public partial class WindowNewCreatureInfo
{
    /// <summary>跨人物只记编号。重新打开时按当前世界重新找人和有效章节。</summary>
    private readonly Stack<(long Person, CreatureInfoSection Section, string Chapter, int Offset, Action Restore)> trail = new();
    internal static readonly Dictionary<string, (string Id, string Title)> PracticeSources = new();
    private UiJournal.Tab previousActor, spreadBack;
    private UiJournal.Tab recent;
    internal static bool HasParent => _instance.trail.Count > 0;
    internal static Actor ViewedActor => _instance?.actor;

    /// <summary>偏好属于玩家，与人物体系、存档和目录固定签分别保存。</summary>
    private const string StyleKey = "Cultiway.Journal.Style";
    private static readonly (string Key, UiPresentation Style)[] Styles =
    {
        ("Xian", UiPresentations.Mountain), ("Magic", UiPresentations.Magic),
        ("Knight", UiPresentations.Knight), ("Beast", UiPresentations.Beast),
        ("Native", UiPresentations.Original)
    };

    private void BuildStyles(UiJournal layout)
    {
        var key = UnityEngine.PlayerPrefs.GetString(StyleKey, "");
        int index = Math.Max(0, Array.FindIndex(Styles, entry => entry.Key == key));
        var style = new UiJournal.Tab(layout.Stage.parent, "ChangeStyle", 266, 241, 42, 25, null, null);
        style.Button.onClick.AddListener(Next);
        style.Button.transform.SetSiblingIndex(layout.Spread.GetSiblingIndex());
        void Next()
        {
            index = (index + 1) % Styles.Length;
            Apply();
            UnityEngine.PlayerPrefs.SetString(StyleKey, Styles[index].Key);
            UnityEngine.PlayerPrefs.Save();
        }

        void Apply()
        {
            var entry = Styles[index];
            layout.Apply(entry.Style);
            style.Text.text = ActorOverview.T("Style." + entry.Key);
            UiTooltip.Set(style.Button.gameObject, "Cultiway.Profile.Style", "Cultiway.Profile.Style.Next");
            style.Button.GetComponent<TipButton>().showOnClick = false;
            portrait.PreferAvatar(entry.Style.Theme.Native);
        }

        Apply();
    }

    private void BuildLinks(UiJournal layout)
    {
        spreadBack = new UiJournal.Tab(layout.Spread, "JournalBack", 20, 15, 72, 25, null, GoBack);
        previousActor = new UiJournal.Tab(layout.Stage, "JournalBack", 12, 5, layout.Stage.rect.width - 24, 30,
            null, GoBack);
        recent = new UiJournal.Tab(layout.Stage, "Recent", 10, 8, layout.Stage.rect.width - 20, 20, null,
            () => SelectSection(CreatureInfoSection.Life));
    }

    /// <summary>直接选择导航项结束本人的章节往返，保留跨人物的上一级。</summary>
    private void SelectNavigation(CreatureInfoSection key, string chapter = null)
    {
        while (trail.Count > 0 && trail.Peek().Person == actor.id) trail.Pop();
        SelectSection(key, chapter);
    }

    private void RefreshLinks()
    {
        var parent = trail.Count == 0 ? null : World.world.units.get(trail.Peek().Person);
        previousActor.Button.gameObject.SetActive(trail.Count > 0);
        previousActor.Text.text = "<  " + (parent == null || parent.isRekt() || parent == actor
            ? ActorOverview.T("Back") : parent.getName());
        bool showRecent = trail.Count == 0 && section == CreatureInfoSection.Overview;
        recent.Button.gameObject.SetActive(showRecent);
        spreadBack.Text.text = previousActor.Text.text;
        previousActor.Select(false);
        UiJournal.Slice(recent.Button.image, UiInk.Wash);
        recent.Text.color = UiJournal.Style.Ivory;
        if (showRecent) recent.Text.text = RecentEvent?.Invoke(actor) ?? actor.getBirthday();
    }

    private Action CaptureReading()
    {
        if (actor == null || actor.isRekt()) return null;
        var previous = Capture(null);
        long selectedId = SelectedUnit.unit?.id ?? 0;
        var history = trail.ToArray();
        return () =>
        {
            if (actor == null || actor.isRekt() || actor.id != previous.Person && actor.id != selectedId) return;
            // 原版历史先恢复地图上的选中人物，再由人物志找回卷内追访的人物。
            if (actor.id != previous.Person && World.world.units.get(previous.Person) == null) return;
            trail.Clear();
            for (int i = history.Length - 1; i >= 0; i--) trail.Push(history[i]);
            trail.Push(previous);
            GoBack();
        };
    }

    private (long Person, CreatureInfoSection Section, string Chapter, int Offset, Action Restore) Capture(Action restore)
    {
        string chapter = choices.Count == 0 ? null : choices[selectedIndex].id;
        int offset = chapter != null && pages.TryGetValue(chapter, out var page)
            ? page.GetComponent<ActorJournalPage>()?.Offset ?? 0 : 0;
        if (chapter != null && pages.TryGetValue(chapter, out var detail))
            restore += detail.GetComponent<IJournalReading>()?.Remember();
        return (actor.id, section, chapter, offset, restore);
    }

    /// <summary>在当前卷册里读亲友资料，地图选中对象仍归原版管理。</summary>
    internal static void Visit(Actor other, CreatureInfoSection target = CreatureInfoSection.Overview)
    {
        var window = _instance;
        if (other == null || other.isRekt() || other == window.actor) return;
        window.trail.Push(window.Capture(null));
        window.BindActor(other);
        window.SelectSection(target);
    }

    /// <summary>只在总览打开所学的当次同步调用中提供定位。</summary>
    internal static string SkillFocus => _instance.skillFocus;
    private string skillFocus;

    /// <summary>从人物总览进入已学目录，并选中原术。</summary>
    internal static void VisitSkill(string key)
    {
        _instance.skillFocus = key;
        try { VisitChapter(nameof(SkillPage)); }
        finally { _instance.skillFocus = null; }
    }

    internal static bool HasChapter(string id) => _instance.available.Exists(entry => entry.id == id);

    /// <summary>只跳到确实可用的资料页。可附带原境界的恢复动作。</summary>
    internal static void VisitChapter(string id, Action restore = null)
    {
        var window = _instance;
        if (!HasChapter(id)) return;
        window.trail.Push(window.Capture(restore));
        window.SelectSection(window.available.Find(entry => entry.id == id).section, id);
    }

    private void GoBack()
    {
        while (trail.Count > 0)
        {
            var previous = trail.Pop();
            var unit = World.world.units.get(previous.Person);
            if (unit == null || unit.isRekt()) continue;
            if (unit != actor)
            {
                BindActor(unit);
                portrait.SetArtifacts(unit, ReadProfile(unit).Artifacts);
            }
            bool availablePage = previous.Chapter != null && HasChapter(previous.Chapter);
            SelectSection(availablePage ? previous.Section : CreatureInfoSection.Overview, previous.Chapter);
            if (availablePage && previous.Offset > 0)
                pages[previous.Chapter].GetComponent<ActorJournalPage>()?.Render(previous.Offset);
            previous.Restore?.Invoke();
            return;
        }
        RefreshLinks();
    }
}
