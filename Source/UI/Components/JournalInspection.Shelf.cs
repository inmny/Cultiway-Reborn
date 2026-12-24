using Cultiway.Content.Skills;
using Cultiway.Core.Skills;
using System;
using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI.Components;

internal sealed partial class JournalInspection
{
    /// <summary>人物志和万法阁共用的题签、摘要、接续提示与独立的资料入口。</summary>
    private RectTransform shelf;
    private Tab readFacts, visit;
    private Text summaryText, sequenceText;
    private Image chainInk;
    private string displayedFollow;
    private SpellEventKind trigger, displayedTrigger;
    private bool suspended, onShelf;
    private string mainLabel, opening, firstMove, condition, continuation;
    private SpellV4Design currentDesign;
    private int displayedPhase;

    /// <summary>目录盖住卷面时挂起展示，返回后沿用原有播放状态。</summary>
    internal void Suspend(bool value) => suspended = value;

    /// <summary>只有目录演武使用加宽画心，独立资料页继续适用原人物、法宝和境界的尺寸。</summary>
    private void BuildShelf()
    {
        bool actor = journal.Volume == UiVolume.Portrait;
        float width = actor ? journal.Details.anchoredPosition.x - journal.Details.rect.width / 2 - 20 : stage.rect.width;
        shelf = Block(stage, "Shelf", 0, 0, width, stage.rect.height, Color.clear).rectTransform;
        float y = actor ? 191 : 248;
        Art(shelf, "SummaryInk", 8, 35, width - 16, 20, UiInk.Wash);
        summaryText = Label(shelf, "Summary", 15, 35, width - 30, 20, UiJournalStyle.Caption, Style.Ivory, TextAnchor.MiddleCenter);
        summaryText.color = Style.Ivory;
        chainInk = Art(shelf, "ChainInk", 8, y, width - 16, 21, UiInk.Wash);
        sequenceText = Label(shelf, "Sequence", 16, y, width - 32, 21, UiJournalStyle.Body, Style.Ivory, TextAnchor.MiddleCenter);
        sequenceText.supportRichText = true;
        sequenceText.resizeTextForBestFit = true;
        sequenceText.resizeTextMinSize = 8;
        sequenceText.resizeTextMaxSize = sequenceText.fontSize;
        sequenceText.color = Style.Ivory;
        readFacts = new Tab(shelf, "ReadFacts", actor ? width - 143 : width - 80, actor ? 6 : 270, actor ? 74 : 76,
            actor ? 25 : 22, null, () => Browse(false));
        if (actor) visit = new Tab(shelf, "Visit", width - 66, 6, 65, 25, null, Execute);
        shelf.gameObject.SetActive(false);
    }

    /// <summary>同项切换列表或详情时保留原画布，换术时重建单场演武。</summary>
    internal void SelectSpell(object entry, Action bind)
    {
        SelectEntry(entry, true, () =>
        {
            bind();
            if (gameObject.activeSelf) BindShelf();
        });
    }

    /// <summary>目录的画心宽度从纸面空位取得。资料页更换时保留人物脚点与特效的共同投影。</summary>
    private void BindShelf()
    {
        onShelf = true;
        shelf.gameObject.SetActive(true);
        var width = shelf.rect.width;
        if (journal.Volume == UiVolume.Portrait)
        {
            Place(stage, 18, 8, width, stage.rect.height);
            Place((RectTransform)catalogTitle.Button.transform, 1, 6, width - 147, 25);
            Slice(catalogTitle.Button.image, UiInk.Pine);
            catalogTitle.Text.rectTransform.offsetMin = new Vector2(7, 0);
            catalogTitle.Text.rectTransform.offsetMax = new Vector2(-7, 0);
            catalogTitle.Text.color = Style.Ivory;
            Place(still.rectTransform, (width - 110) / 2, 67, 110, 110);
            if (spell != null)
            {
                Place(picture.rectTransform, (width - 234) / 2, 21, 234, 195);
                arena.anchoredPosition = picture.rectTransform.anchoredPosition;
            }
            int slot = 0;
            foreach (var button in new[] { left, middle, right, fourth })
                Place((RectTransform)button.transform, 2 + slot++ * 73, 235, 69, 25);
            visit.Button.gameObject.SetActive(use != null);
            visit.Text.text = execute.GetComponentInChildren<Text>(true).text;
        }
        float footerWidth = journal.Volume == UiVolume.Portrait ? width : width - 76;
        float bottom = journal.Volume == UiVolume.Portrait ? 212 : 270;
        Place(scoreStrip.rectTransform, 8, bottom, footerWidth - 16, 21);
        Place(note.rectTransform, 16, bottom, footerWidth - 32, 21);
        note.transform.SetAsLastSibling();
        DescribeSequence(currentDesign);
        UiInkVolume.Turn(shelf);
    }

    /// <summary>摘要按选中的原术和试排节拍生成，所有费用均注明原术规则。</summary>
    private void DescribeSequence(SpellV4Design design)
    {
        var source = design?.Affixes.FirstOrDefault(SpellV4Catalog.IsSource);
        opening = source == null ? null : LMTools.GetOrKey("Cultiway.SkillV4.Interaction." + source);
        firstMove = mainLabel ?? title.text;
        if (design?.Basis != null && SpellV4Catalog.TryGet(design.Basis, out var basis)) firstMove = LMTools.GetOrKey(basis.Label);
        if (spell?.Recipe is { Count: > 1 } recipe) firstMove += " ×" + recipe.Count;
        var description = design == null ? null : new SpellV4Summary(null, design);
        condition = description?.FirstCondition;
        continuation = description?.FirstSpell;
        trigger = description?.FirstEvent ?? SpellEventKind.None;
        string cost = LMTools.GetOrKey(SpellV4Summary.Prefix + "cost");
        string paid = LMTools.GetOrKey(SpellV4Summary.Prefix + "effect_cost");
        string range = T("Range"), cooldown = T("Cooldown"), vigor = T("Vigor"), windup = T("Windup");
        summaryText.text = string.Join("    ", lines.Where(line => line.Key == cost || line.Key == paid || line.Key == range ||
            line.Key == cooldown || line.Key == vigor || line.Key == windup).Select(line => line.Key + " " + line.Value));
        if (summaryText.text.Length == 0) summaryText.text = subtitle.text;
        if (reading != null) UiTooltip.Set(summaryText.gameObject, title.text, reading.Body, reading.Mechanism);
        else UiTooltip.Clear(summaryText.gameObject);
        displayedPhase = -1;
        UpdateSequence();
    }

    /// <summary>仅主术收到的事件点亮条件。试挡的对手、借势地面和其他子弹不能代替后招出手。</summary>
    private void UpdateSequence()
    {
        var events = spell?.Events ?? SpellEventKind.None;
        var actualTrigger = spell?.LastTrigger ?? SpellEventKind.None;
        int phase = spell?.LastFollow != null ? 3 : (events & trigger) != 0 ? 2 :
            (events & SpellEventKind.Released) != 0 || spell?.Weapon != null ? 1 : 0;
        if (phase == displayedPhase && displayedFollow == spell?.LastFollow && displayedTrigger == actualTrigger) return;
        displayedTrigger = actualTrigger;
        displayedFollow = spell?.LastFollow;
        displayedPhase = phase;
        string Part(string text, int position) => phase == position ? "<color=#ffda86>" + text + "</color>" : text;
        string chain = opening == null ? "" : Part(opening, 0) + "  →  ";
        chain += Part(firstMove, 1);
        string when = phase == 3 && actualTrigger != trigger
            ? LMTools.GetOrKey(SpellV4Summary.Prefix + "on." + actualTrigger) : condition;
        if (when != null) chain += "  →  " + Part(when, 2);
        string nextMove = continuation;
        if (phase == 3 && SpellV4Catalog.TryGet(spell.LastFollow, out var nextSpell)) nextMove = LMTools.GetOrKey(nextSpell.Label);
        if (nextMove != null) chain += "  →  " + Part(nextMove, 3);
        chainInk.enabled = sequenceText.enabled = opening != null || nextMove != null || spell?.Recipe?.Count > 1;
        if (!chainInk.enabled && reading != null)
        {
            chainInk.enabled = sequenceText.enabled = true;
            chain = reading.Short;
            if (chain.Length > 35)
            {
                int split = chain.IndexOfAny(new[]{'。','.'});
                if (split > 0 && split < 35) chain = chain.Substring(0,split+1);
            }
        }
        sequenceText.text = chain;
        if (reading != null) UiTooltip.Set(sequenceText.gameObject,title.text,reading.Body,reading.Mechanism);
        else UiTooltip.Clear(sequenceText.gameObject);
    }

    /// <summary>阅读详情只翻动资料一栏。</summary>
    private void SetShelfView(bool showList)
    {
        catalogTitle.Button.interactable = false;
        readFacts.Text.text = T("Details");
        readFacts.Button.gameObject.SetActive(showList);
        if (visit != null)
            Place((RectTransform)catalogTitle.Button.transform, 1, 6, shelf.rect.width - (showList ? 147 : 70), 25);
        else
        {
            float width = shelf.rect.width - (showList ? 76 : 0);
            Place(scoreStrip.rectTransform, 8, 270, width - 16, 21);
            Place(note.rectTransform, 16, 270, width - 32, 21);
        }
        if (visit != null) execute.gameObject.SetActive(false);
    }

    /// <summary>回到人物原始画心后，其他查看页可以直接复用。</summary>
    private void ResetShelf()
    {
        suspended = false;
        mainLabel = null;
        currentDesign = null;
        if (!onShelf) return;
        onShelf = false;
        shelf.gameObject.SetActive(false);

        catalogTitle.Button.interactable = true;
        float width = journal.Stage.rect.width;
        float bottom = journal.Volume == UiVolume.Portrait ? 8 : 270;
        Place(scoreStrip.rectTransform, 8, bottom, width - 16, 21);
        Place(note.rectTransform, 18, bottom, width - 36, 21);
        if (journal.Volume != UiVolume.Portrait) return;
        Place(stage, 18, 8, width, journal.Stage.rect.height);
        Place(still.rectTransform, (width - 110) / 2, 70, 110, 110);
        int slot = 0;
        float step = Mathf.Floor(width / 4);
        foreach (var button in new[] { left, middle, right, fourth })
            Place((RectTransform)button.transform, 2 + slot++ * step, 235, step - 4, 25);
    }

    /// <summary>显示没有独立法体的动作与日用课程，沿用相同的题签和明细。</summary>
    internal void ShowLesson(string id)
    {
        Close();
        var plan = ActionLessons.PlanFor(id);
        string kind = T(plan.Body == null ? "Favorites" : "Designs");
        string cost = plan.Cost > 0 ? $"{plan.Cost:0.##} {ConstructionPresentation.ResourceNames(plan)}" :
            ConstructionPresentation.ResourceName("none");
        Add(T("Resource"), cost);
        Add(T("Cooldown"), string.Format(T("Seconds"), plan.Cooldown));
        Add(T("Duration"), string.Format(T("Seconds"), plan.Lifetime));
        foreach (var effect in ActionLessons.Explain(id).Split('\n').Skip(2))
            if (!string.IsNullOrWhiteSpace(effect)) Add(T("Effect"), effect);
        Present(LMTools.GetOrKey(ActionLessons.LessonName(id)), kind, ActionLessons.Icon(id));
    }
}
