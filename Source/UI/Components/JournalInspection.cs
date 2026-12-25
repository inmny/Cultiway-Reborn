using System.Linq;
using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.UI;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI.Components;

/// <summary>卷册共用的查看页。原列表保留在后台，退出时恢复同一位置。</summary>
internal sealed partial class JournalInspection : MonoBehaviour
{
    private UiJournal journal;
    private Text title, subtitle, note, pageNumber;
    private Image emblem, still, scoreStrip;
    private RawImage picture;
    private RectTransform stage, details, factsPane;
    private readonly List<(string Key, string Value, Action Link)> lines = new();
    private readonly Text[] keys = new Text[4], values = new Text[4];
    private Button prior, next, execute, dismiss, left, middle, right, fourth;
    private Action use, returnToRecord;
    private ArtifactInspection artifact;
    private CreationInspection creation;
    private SpellRehearsal sealedDemo;
    private SpellRehearsal spell;
    private int start;
    private float clock;
    private Tab catalogTitle;
    private bool browsing;
    /// <summary>在全幅页打开资料时暂时收起整页，结束后恢复原来的阅读位置。</summary>
    private bool resumeSpread;
    private object selectedEntry;

    /// <summary>同一对象切换目录和详情时，保留演武时点或器身转角。</summary>
    internal void SelectEntry(object entry, bool docked, Action bind)
    {
        if (!Equals(entry, selectedEntry) || !gameObject.activeSelf)
        {
            bind();
            if (!gameObject.activeSelf) return;
            selectedEntry = entry;
        }
        Browse(docked);
    }

    /// <summary>在目录旁继续运行同一份演示，展开资料时只切换右栏。</summary>
    internal void Browse(bool showList = true)
    {
        browsing = true;
        catalogTitle.Text.text = trialLabel ?? title.text + "  ·  " + subtitle.text;
        if ((creation != null || artifact != null) && spell == null)
        {
            int extent = journal.Volume == UiVolume.Catalog ? 216 : 160;
            Place(picture.rectTransform, (stage.rect.width - extent) / 2, showList ? 49 : 42, extent, extent);
        }
        catalogTitle.Button.gameObject.SetActive(showList || journal.Volume == UiVolume.Rehearsal || onShelf);
        if (onShelf) SetShelfView(showList);
        if (journal.Volume == UiVolume.Rehearsal)
        {
            catalogTitle.Button.interactable = showList && !onShelf;
            rhythm.Button.gameObject.SetActive(showList && trial != null);
        }
        journal.Details.gameObject.SetActive(showList);
        details.gameObject.SetActive(!showList);
        UiInkVolume.Turn(showList ? journal.Details : details, showList);
    }

    /// <summary>目录附加的来源和研究记录也参与详情翻页。</summary>
    internal void Prepend(IEnumerable<(string Key, string Value)> facts)
    {
        int position = 0;
        foreach (var fact in facts) lines.Insert(position++, (fact.Key, fact.Value, null));
        ShowPage(0);
    }
    private bool paused, slow, looping;

    internal static JournalInspection Build(UiJournal layout)
    {
        var stage = layout.Stage;
        var root = Block(stage.parent, "Inspection", 0, 0, 0, 0, Color.clear).rectTransform;
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        var page = root.gameObject.AddComponent<JournalInspection>();
        page.journal = layout;
        page.Setup();
        root.SetSiblingIndex((layout.Navigation ?? layout.Stage).GetSiblingIndex());
        root.gameObject.SetActive(false);
        return page;
    }

    private void Setup()
    {
        RectTransform Pane(RectTransform source)
        {
            var pane = Block(transform, source.name, 0, 0, source.rect.width, source.rect.height, Color.clear).rectTransform;
            pane.anchoredPosition = source.anchoredPosition;
            return pane;
        }
        stage = Pane(journal.Stage);
        details = Pane(journal.Details);
        float width = stage.rect.width;
        bool pavilion = journal.Volume is UiVolume.Rehearsal or UiVolume.Catalog;
        note = Label(stage, "Mode", 0, 8, width, 19, UiJournalStyle.Body, Style.Gold, TextAnchor.MiddleCenter);
        if (journal.Volume != null)
        {
            float y = pavilion ? 270 : 8;
            scoreStrip = Art(stage, "ScoreStrip", 8, y, width - 16, 21, UiInk.Wash);
            Place(note.rectTransform, 18, y, width - 36, 21);
            note.transform.SetAsLastSibling();
            note.color = Style.Ivory;
        }
        still = Block(stage, "Still", (width - 110) / 2, 70, 110, 110, Color.white);
        still.preserveAspect = true;
        picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        picture.transform.SetParent(stage, false);
        picture.raycastTarget = false;
        var orbit = picture.gameObject.AddComponent<ArtifactOrbit>();
        orbit.Move = (yaw, pitch) =>
        {
            if (spell != null) return;
            artifact?.Turn(yaw, pitch);
            creation?.Turn(yaw, pitch);
        };
        orbit.Pick = uv =>
        {
            if (spell != null) return;
            artifact?.Pick(uv);
            creation?.Pick(uv);
            if (creation?.Medicine is { } pill)
            {
                int index = creation.Selected - 2;
                if (index >= 0 && index < pill.Cores.Length)
                {
                    var core = pill.Cores[index];
                    subtitle.text = T("Core." + core.Kind) + " · " + core.Fraction.ToString("P0");
                    var sources = pill.Inputs.Where(input => Content.Crafting.ElixirProfile.Property(input, out _) == core.Kind);
                    note.text = string.Join(" · ", sources.Select(Describe));
                }
                else
                {
                    subtitle.text = T(creation.Selected == 1 ? "Coat" : "Formula");
                    note.text = T("Material.Impurity") + " " + pill.Dose.Impurity.ToString("P0");
                }
            }
        };
        catalogTitle = new Tab(stage, "Read", 0, 28, width, 25, null, () => Browse(false));
        Slice(catalogTitle.Button.image, UiInk.Pine);
        catalogTitle.Text.color = Style.Gold;
        catalogTitle.Text.rectTransform.offsetMin = new Vector2(40, 0);
        catalogTitle.Text.rectTransform.offsetMax = new Vector2(-40, 0);
        catalogTitle.Button.gameObject.SetActive(false);
        left = Command(stage, "Left", 0, 218, 50, () => Control(0));
        middle = Command(stage, "Middle", 52, 218, 50, () => Control(1));
        right = Command(stage, "Right", 104, 218, 50, () => Control(2));
        fourth = Command(stage, "Fourth", 156, 218, 50, () => Control(3));
        if (journal.Volume != null)
        {
            float step = Mathf.Floor(width / 4);
            int index = 0;
            foreach (var button in new[] { left, middle, right, fourth })
            {
                Place((RectTransform)button.transform, 2 + index++ * step, pavilion ? 296 : 235, step - 4, 25);
                Slice(button.image, UiInk.Pine);
                button.GetComponentInChildren<Text>().color = Style.Ivory;
            }
            if (pavilion)
            {
                Place((RectTransform)catalogTitle.Button.transform, 2, 6, journal.Volume == UiVolume.Rehearsal ? 142 : width - 4, 25);
                catalogTitle.Text.rectTransform.offsetMin = new Vector2(8, 0);
                catalogTitle.Text.rectTransform.offsetMax = new Vector2(-8, 0);
                if (journal.Volume == UiVolume.Rehearsal) BuildIndexControls();
                catalogTitle.Text.color = Style.Ivory;
            }
        }
        if (journal.Volume is UiVolume.Portrait or UiVolume.Rehearsal) BuildShelf();
        factsPane = Block(details, "Facts", 0, 0, details.rect.width, 214, Color.clear).rectTransform;
        Art(factsPane, "Socket", 9, 8, 44, 44, UiResources.Socket);
        emblem = Block(factsPane, "Icon", 16, 15, 30, 30, Color.white);
        emblem.preserveAspect = true;
        title = Label(factsPane, "Title", 62, 6, 184, 26, UiJournalStyle.Title, Style.Gold);
        subtitle = Label(factsPane, "Subtitle", 62, 32, 184, 19, UiJournalStyle.Caption, Style.Jade);
        Rule(factsPane, 15, 59, 230);
        for (int i = 0; i < keys.Length; i++)
        {
            int y = 64 + 36 * i;
            keys[i] = Label(factsPane, "Key", 16, y, 63, 34, UiJournalStyle.Caption, Style.Muted);
            values[i] = Label(factsPane, "Value", 82, y, 162, 34, UiJournalStyle.Body, Style.Ivory, TextAnchor.MiddleRight);
            values[i].horizontalOverflow = HorizontalWrapMode.Wrap;
        }
        Rule(factsPane, 15, 210, 230);
        prior = Command(details, "PreviousDetail", 10, 218, 36, () => ShowPage(start - keys.Length));
        pageNumber = Label(details, "Page", 46, 218, 34, 30, UiJournalStyle.Caption, Style.Ivory, TextAnchor.MiddleCenter);
        next = Command(details, "NextDetail", 80, 218, 36, () => ShowPage(start + keys.Length));
        execute = Command(details, "Use", 120, 218, 63, Execute);
        dismiss = Command(details, "DismissDetail", 185, 218, 65, Dismiss);
    }

    private static Button Command(RectTransform host, string id, float x, float y, float w, Action action)
    {
        var tab = new Tab(host, id, x, y, w, 30, null, () => action());
        tab.Select(id == "DismissDetail");
        return tab.Button;
    }

    private static void Caption(Button button, string text)
    {
        button.gameObject.SetActive(!string.IsNullOrEmpty(text));
        button.GetComponentInChildren<Text>(true).text = text;
    }

    private void ShowPage(int offset)
    {
        start = offset;
        for (int i = 0; i < keys.Length; i++)
        {
            var line = i + start < lines.Count ? lines[i + start] : default;
            keys[i].text = line.Key;
            values[i].text = line.Value;
            FitParagraph(values[i], 162, UiJournalStyle.Body, line.Value is { Length: > 12 });
            var palette = UiTheme.Current.Ink;
            values[i].color = line.Link == null ? palette.Ivory : palette.Jade;
            var button = values[i].GetComponent<Button>();
            button?.onClick.RemoveAllListeners();
            UiTooltip.Clear(values[i].gameObject);
            values[i].raycastTarget = !string.IsNullOrEmpty(line.Value);
            if (!values[i].raycastTarget) continue;
            UiTooltip.Set(values[i].gameObject, line.Key, line.Value);
            values[i].GetComponent<TipButton>().showOnClick = line.Link == null;
            if (line.Link == null) continue;
            values[i].GetComponent<Button>().onClick.AddListener(line.Link.Invoke);
        }
        bool paged = lines.Count > keys.Length;
        Caption(prior, paged ? "<" : null);
        Caption(next, paged ? ">" : null);
        prior.interactable = offset > 0;
        next.interactable = offset + keys.Length < lines.Count;
        pageNumber.text = paged ? $"{offset / keys.Length + 1}/{Mathf.CeilToInt((float)lines.Count / keys.Length)}" : "";
    }

    private void Present(string name, string kind, Sprite icon, string action = null, Action apply = null)
    {
        Tooltip.hideTooltipNow();
        resumeSpread = journal.Spread != null && journal.Spread.gameObject.activeSelf;
        if (resumeSpread) journal.Spread.gameObject.SetActive(false);
        journal.Details.gameObject.SetActive(false);
        journal.Stage.gameObject.SetActive(false);
        gameObject.SetActive(true);
        title.text = name;
        subtitle.text = kind;
        emblem.sprite = still.sprite = icon;
        picture.enabled = creation != null || artifact != null || spell != null;
        still.enabled = !picture.enabled;
        use = apply;
        Caption(execute, action);
        Caption(dismiss, T("Return"));
        if (creation != null)
        {
            ShowCreation();
        }
        else if (artifact != null)
        {
            picture.texture = artifact.Image;
            Place(picture.rectTransform, (journal.Stage.rect.width - 188) / 2, 30, 188, 188);
            note.text = T("Model");
        }
        else if (spell != null)
        {
            picture.texture = spell.Image;
            PlaceArena();
            paused = slow = false;
            looping = true;
            spell.Advance(0);
            BindArena();
        }
        else note.text = kind;
        Controls();
        ShowPage(0);
        UiInkVolume.Turn(details);
    }

    /// <summary>演武和实物展示共用卷心，切回时按当前方向继续。</summary>
    private void ShowCreation()
    {
        creation.Draw(picture, 0);
        Place(picture.rectTransform, (stage.rect.width - 184) / 2, 33, 184, 184);
        note.text = T("ObjectModel");
    }

    private void Controls()
    {
        if (spell == null && journal.Volume.HasValue)
            foreach (var button in new[] { left, middle, right, fourth }) Slice(button.image, UiInk.Pine);
        picture.raycastTarget = spell == null && (artifact != null || creation?.Interactive == true);
        if (spell != null)
        {
            RefreshArena();
            if (journal.Volume != null)
            {
                Slice(left.image, paused ? UiInk.Red : UiInk.Pine);
                Slice(middle.image, slow ? UiInk.Red : UiInk.Pine);
                Slice(right.image, looping && artifact == null && creation == null ? UiInk.Red : UiInk.Pine);
                Slice(fourth.image, spell.PersonalShield || spell.Blocked ? UiInk.Red : UiInk.Pine);
            }
            Caption(left, T(spell.Finished ? "Replay" : paused ? "Play" : "Pause"));
            Caption(middle, slow ? "0.5×" : "1×");
            Caption(right, artifact != null || creation != null ? T("BackModel") : T(looping ? "Loop" : "Once"));
            Caption(fourth, T(spell.PersonalShield ? "Open" : spell.CanBlock && !spell.Blocked ? "Block" : "Shield"));
        }
        else if (creation != null)
        {
            Caption(left, T("Left"));
            Caption(middle, T("Right"));
            Caption(right, T(creation.Opened ? "Assemble" : "Separate"));
            Caption(fourth, creation.Medicine != null ? T(creation.Section ? "WholePill" : "CutPill") :
                sealedDemo == null ? null : T("Demo"));
        }
        else
        {
            Caption(left, artifact != null ? T("Left") : null);
            Caption(middle, artifact != null ? T("Right") : null);
            Caption(right, artifact?.HasAnchors == true ? T(artifact.NextLabel) : null);
            Caption(fourth, demonstrate == null ? null : T("Demo"));
        }
    }

    private void Control(int index)
    {
        if (path != null)
        {
            if (index == 3) ToggleChecks();
            else SelectLevel(index == 1 ? null : selectedLevel + index - 1);
            return;
        }
        if (creation != null && spell != null && index == 2)
        {
            var caster = arenaActor;
            ClearArena();
            arenaActor = caster;
            sealedDemo = spell;
            spell = null;
            ShowCreation();
            Controls();
            return;
        }
        if (creation != null && spell == null)
        {
            if (index == 3 && sealedDemo != null)
            {
                spell = sealedDemo;
                sealedDemo = null;
                picture.uvRect = new Rect(0, 0, 1, 1);
                picture.texture = spell.Image;
                PlaceArena();
                if (spell.Finished) spell.Restart(spell.Blocked, spell.PersonalShield);
                paused = slow = false;
                looping = true;
                spell.Advance(0);
                BindArena();
            }
            else creation.Select(index);
            Controls();
            return;
        }
        if (artifact != null && spell != null && index == 2) { RestoreModel(); return; }
        if (artifact != null && spell == null)
        {
            if (index == 3) demonstrate?.Invoke();
            else if (index == 2)
            {
                artifact.ToggleAnchors();
                Controls();
            }
            else artifact.Turn(index == 0 ? -30 : 30);
            return;
        }
        if (spell == null) return;
        switch (index)
        {
            case 0 when !spell.Finished: paused = !paused; break;
            case 1: slow = !slow; break;
            case 2: looping = !looping; break;
            default:
                bool change = index == 3;
                bool screen = change ? spell.CanBlock && !spell.Blocked && !spell.PersonalShield : spell.Blocked;
                bool shield = change ? !screen && !spell.PersonalShield : spell.PersonalShield;
                spell.Restart(screen, shield);
                spell.Advance(0);
                paused = false;
                break;
        }
        Controls();
    }

    private SkillReading reading;
    private int inkPhase;
    private SkillIcons.Preview iconMotion;
    private UiInkVolume styleVolume;

    /// <summary>只有打开的详情大图播放墨光。格子保持静止，关闭后释放当前资料。</summary>
    private void PresentReading(SkillReading page, string name, string kind, Sprite fallback)
    {
        Present(name,kind,SkillIcons.Draw(page.Emblem,48) ?? fallback);
        reading = page;
        inkPhase = 0;
        styleVolume = GetComponentInParent<UiInkVolume>();
        string body = page.Body, detail = page.Mechanism;
        UiTooltip.Set(title.gameObject,name,body,detail);
        UiTooltip.Set(emblem.gameObject,name,body,detail);
    }

    private void Update()
    {
        if (suspended) return;
        if (reading != null && !paused && emblem.isActiveAndEnabled)
        {
            float speed = styleVolume?.Current.Motion?.Speed ?? 1f;
            int phase = (int)(Time.unscaledTime*speed*5) & 3;
            if (phase != inkPhase)
            {
                inkPhase = phase;
                iconMotion ??= new SkillIcons.Preview(reading.Emblem);
                emblem.sprite = iconMotion.Frame(phase) ?? emblem.sprite;
            }
        }
        if (creation != null && spell == null) creation.Draw(picture, Time.unscaledDeltaTime);
        if (spell == null || paused) return;
        clock += Time.unscaledDeltaTime;
        if (clock < 1f / 30f) return;
        spell.Advance(Mathf.Min(clock, .08f) * (slow ? .5f : 1));
        clock = 0;
        RefreshArena();
        if (!spell.Finished) return;
        if (looping) spell.Restart(spell.Blocked, spell.PersonalShield);
        else
        {
            paused = true;
            Controls();
        }
    }

    private void Execute()
    {
        if (applyDraft != null) { applyDraft(); return; }
        if (path != null && record != null)
        {
            if (practitioner.Base.isRekt() || !path.IsOwnedBy(practitioner)) Close();
            else
            {
                if (viewingChecks) SelectLevel(null);
                if (record != null) ShowRecord(!recordHost.gameObject.activeSelf);
            }
            return;
        }
        var action = use;
        Close();
        action?.Invoke();
    }

    private void Dismiss()
    {
        if (cancelDraft != null) { cancelDraft(); return; }
        if (browsing)
        {
            Browse();
            return;
        }
        var restore = returnToRecord;
        Close();
        restore?.Invoke();
    }

    internal void Close()
    {
        if (!gameObject.activeSelf) return;
        Tooltip.hideTooltipNow();
        gameObject.SetActive(false);
        if (resumeSpread) journal.ShowSpread(true);
        else
        {
            journal.Stage.gameObject.SetActive(true);
            journal.Details.gameObject.SetActive(true);
        }
        resumeSpread = false;
    }

    private void OnDisable()
    {
        ClearDraft();
        if (reading != null)
        {
            UiTooltip.Clear(title.gameObject);
            UiTooltip.Clear(emblem.gameObject);
            iconMotion?.Dispose();
            iconMotion = null;
            reading = null;
        }
        ResetShelf();
        bookmark = null;
        trial = null;
        recordKey = trialLabel = null;
        selectedEntry = null;
        browsing = false;
        catalogTitle.Button.gameObject.SetActive(false);
        details.gameObject.SetActive(true);
        ClearArena();
        picture.texture = null;
        picture.uvRect = new Rect(0, 0, 1, 1);
        creation?.Dispose();
        creation = null;
        sealedDemo?.Dispose();
        sealedDemo = null;
        ClearRoute();
        still.sprite = emblem.sprite = null;
        artifact?.Dispose();
        artifact = null;
        demonstrate = null;
        itemKind = null;
        spell?.Dispose();
        spell = null;
        clock = 0;
        use = returnToRecord = null;
        lines.Clear();
        foreach (var value in values)
        {
            UiTooltip.Clear(value.gameObject);
            value.GetComponent<Button>()?.onClick.RemoveAllListeners();
        }
    }
}
