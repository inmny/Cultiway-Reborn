using Cultiway.Content.Interaction;
using Cultiway.Content.Knowledge;
using Cultiway.Core.Coordination;
using Cultiway.Core.Interaction;
using Cultiway.Core.Language;
using Cultiway.UI;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.Content.UI;

/// <summary>近景只显示离中心最近的一场。只有换发言人、轮次或语言才取词。</summary>
public sealed class ConversationLayer : MonoBehaviour
{
    private RectTransform root, paper;
    private Text title, line, stage;
    private Discussion focus;
    private int turn;
    private string language;
    private CoordinatedActivityStage phase;
    internal static void Initialize() => CanvasMain.instance.canvas_ui.gameObject.AddComponent<ConversationLayer>();

    private void Awake()
    {
        root = new GameObject("ConversationLayer", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(transform, false);
        root.SetAsFirstSibling();
        UiLayout.Stretch(root);
        paper = Art(root, "Dialogue", 0, 0, 222, 71, UiInk.Button).rectTransform;
        paper.anchorMin = paper.anchorMax = new Vector2(.5f, .5f);
        Art(paper, "Header", 3, 3, 216, 19, UiInk.Pine);
        title = Label(paper, "Speaker", 11, 3, 94, 18, 10, Style.Gold);
        stage = Label(paper, "Stage", 106, 3, 104, 18, 10, Style.Ivory, TextAnchor.MiddleRight);
        line = Label(paper, "Line", 11, 23, 200, 42, 11, UiTheme.Current.Ink.Ivory);
        line.supportRichText = title.supportRichText = stage.supportRichText = false;
        line.horizontalOverflow = HorizontalWrapMode.Wrap;
        Art(paper, "SpeakerPoint", 106, 65, 10, 10, UiInk.Gem);
        paper.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (!Config.game_loaded || Config.worldLoading || Meetings.Live.Count == 0 || ScrollWindow.isWindowActive() ||
            World.world.camera.orthographicSize > 36)
        {
            Hide();
            return;
        }
        var worlds = ModClass.I.SubWorldManager;
        var camera = World.world.camera;
        Discussion closest = null;
        float distance = float.MaxValue;
        Vector3 anchor = default;
        foreach (var talk in Meetings.Live)
        {
            if (talk.Speaker?.data == null) continue;
            Vector3 point = talk.Speaker.current_position;
            if (talk.Space > 0 && !worlds.TryProject(talk.Speaker, out point)) continue;
            var screen = camera.WorldToViewportPoint(point);
            if (screen.x < 0 || screen.y < 0 || screen.x > 1 || screen.y > 1) continue;
            float separation = (new Vector2(screen.x, screen.y) - Vector2.one * .5f).sqrMagnitude;
            if (separation >= distance) continue;
            distance = separation;
            closest = talk;
            anchor = point;
        }
        if (closest == null) { Hide(); return; }
        Canvas canvas = CanvasMain.instance.canvas_ui;
        Camera ui = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, camera.WorldToScreenPoint(anchor), ui, out var loc);
        paper.anchoredPosition = new Vector2(Mathf.Clamp(loc.x, root.rect.xMin + 116, root.rect.xMax - 116),
            Mathf.Clamp(loc.y + 56 + 250 / camera.orthographicSize, root.rect.yMin + 42, root.rect.yMax - 42));
        if (closest == focus && turn == focus.Turns && phase == focus.Stage &&
            language == LocalizedTextManager.instance.language) return;
        paper.gameObject.SetActive(true);
        focus = closest;
        phase = focus.Stage;
        turn = focus.Turns;
        language = LocalizedTextManager.instance.language;
        title.text = focus.Speaker.getName();
        stage.text = Words.Term("Cultiway.Talk." + focus.Purpose) + "  ·  " +
            Words.Term("Cultiway.Talk." + (focus.Result ?? (turn == 0 ? phase.ToString() : focus.Action.ToString())));
        line.text = Say(focus);
        FitParagraph(line, 200, 11, true);
    }

    /// <summary>文字只解读本轮可见的原知识与正式回答。不会因为观看而生成新观点。</summary>
    internal static string Say(Discussion talk)
    {
        var actor = talk.Speaker;
        var voice = new Speaker(new Referent(Core.Chronicles.WorldChronicle.Person(actor.id), actor.getName()),
            BookVoices.Manner(actor), null);
        string key = talk.Turns == 0 ? talk.Stage.ToString() : talk.Action.ToString();
        string detail = "";
        if (talk.Action is Speech.Explain or Speech.Compare && talk.Page() is { } page)
        {
            var facts = PageFacts.Of(page);
            var kind = talk.Action == Speech.Compare ? Meaning.Relation : Meaning.Ability;
            detail = facts.Body.Focus(kind, Meaning.State, Meaning.Ability)
                .Write(WritingStyle.Plain, Words.Current.Chinese ? 48 : 105).Text;
            if (talk.Action == Speech.Compare && talk.Comparison?.Invoke() is { Length: > 0 } changes)
            {
                key = "CompareDraft";
                var pieces = changes.Split('\n');
                detail = pieces[0];
                if (pieces.Length > 1)
                    detail = detail.TrimEnd('。', '.') + (Words.Current.Chinese ? "，" : ". ") +
                        pieces[pieces.Length - 1];
            }
        }
        if (talk.Action == Speech.Question && talk.Purpose == Intent.Discuss) key = "Propose";
        if (talk.Action == Speech.Thank && talk.Result == "Heard") key = "Consider";
        return voice.Say("Talk." + key, talk.Title, detail, talk.ProposalTitle, talk.Second.getName())
            .Write(WritingStyle.Plain, false);
    }

    private void Hide()
    {
        if (focus == null) return;
        paper.gameObject.SetActive(false);
        focus = null;
    }
}
