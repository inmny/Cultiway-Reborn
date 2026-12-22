using System;
using Cultiway.UI.CreatureInfoPages;
using UnityEngine;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI;

/// <summary>宽幅页面在紧凑窗口里借用原来的画布，最后一层收起后归还。</summary>
internal sealed class UiWidePage : MonoBehaviour
{
    internal Action Changed;
    private void OnEnable() => Changed?.Invoke();
    private void OnDisable() => Changed?.Invoke();
}

public partial class WindowNewCreatureInfo
{
    private Tab styleButton, layoutButton, deskButton;
    private UiStyleChoice choice;
    private UiStyleDesk desk;
    private bool compact;

    private void BuildStyles(UiJournal layout)
    {
        choice = UiStyleChoice.Load();
        styleButton = StyleCommand(journal.Stage.parent, "ChangeStyle", 241, NextStyle);
        layoutButton = StyleCommand(journal.Stage.parent, "ChangeLayout", 213, () =>
        {
            choice.Compact = !choice.Compact;
            choice.Save();
            FitPage();
        });
        desk = new UiStyleDesk(layout.Stage.parent, () => actor, selected =>
        {
            choice = selected;
            choice.Save();
            FitPage(true);
        });
        deskButton = StyleCommand(journal.Document.Outer, "StyleCollection", 0, () => desk.Open(choice));
        deskButton.Text.text = ActorOverview.T("ComposeStyle");
        UiTooltip.Set(deskButton.Button.gameObject, "Cultiway.Style.Desk", "Cultiway.Style.Hint");
        deskButton.Button.GetComponent<TipButton>().showOnClick = false;
        foreach (var page in new[] { layout.Spread.gameObject, directory.gameObject, inspection.gameObject, desk.Root.gameObject })
            page.AddComponent<UiWidePage>().Changed = FitPage;
        FitPage(true);
    }

    private Tab StyleCommand(Transform host, string name, int y, UnityEngine.Events.UnityAction action)
    {
        var tab = new Tab(host, name, 0, y, 78, 25, null, action);
        if (host == journal.Document.Outer)
        {
            var rect = tab.Button.image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, 0);
            rect.pivot = new Vector2(1, 1);
            rect.anchoredPosition = new Vector2(-4, -8);
            tab.Button.transform.SetAsLastSibling();
        }
        else
        {
            tab.Button.transform.SetSiblingIndex(journal.Spread.GetSiblingIndex());
        }
        return tab;
    }

    private void NextStyle()
    {
        choice.Theme = (choice.Theme + 1) % UiPresentations.Choices.Length;
        choice.Scene = choice.Motion = choice.Controls = -1;
        choice.Save();
        FitPage(true);
    }

    private void FitPage() => FitPage(false);

    /// <summary>不重新绑定角色或切换章节。目录与演武继续读原有的选择和滚动位置。</summary>
    private void FitPage(bool force)
    {
        if (journal == null || styleButton == null || !this || !journal.Document) return;
        bool narrow = choice.Compact && !desk.Root.gameObject.activeSelf && !journal.Spread.gameObject.activeSelf && !directory.gameObject.activeSelf &&
                      !inspection.gameObject.activeSelf;
        if (!force && compact == narrow) return;
        compact = narrow;
        var style = choice.Resolve();
        journal.Document.Resize(compact ? new Vector2(336, 362) : null);
        if (compact) style = new UiPresentation(UiPageLayout.Compact).Over(style);
        journal.Apply(style);
        styleButton.Text.text = ActorOverview.T("Style." + UiStyleChoice.Key(choice.Theme));
        layoutButton.Text.text = ActorOverview.T(compact ? "Wide" : "Compact");
        UiTooltip.Set(styleButton.Button.gameObject, "Cultiway.Profile.Style", "Cultiway.Profile.Style.Next");
        styleButton.Button.GetComponent<TipButton>().showOnClick = false;
        Place(styleButton.Button.image.rectTransform, compact ? 270 : 266, compact ? 18 : 241, 42, 25);
        Place(layoutButton.Button.image.rectTransform, compact ? 270 : 266, compact ? 47 : 213, 42, 25);
        Place(deskButton.Button.image.rectTransform, -4, -8, 78, 25);
        deskButton.Button.image.rectTransform.anchorMin = deskButton.Button.image.rectTransform.anchorMax = new Vector2(1, 0);
        deskButton.Button.image.rectTransform.pivot = new Vector2(1, 1);
        deskButton.Button.image.rectTransform.anchoredPosition = new Vector2(-4, -8);
        Place(previousActor.Button.image.rectTransform, compact ? 61 : 12, 5, compact ? 102 : 222, compact ? 23 : 30);
        Place(recent.Button.image.rectTransform, compact ? 61 : 10, 8, compact ? 102 : 226, 20);
        portrait.PreferAvatar(style.Widgets.Native);
        portrait.SetCompact(compact);
        for (int i = 0; i <= Slots; i++)
        {
            var tab = i == Slots ? contents : sections[i];
            if (compact) Place(tab.Button.image.rectTransform, 1, 5 + i * 40, 30, 31);
            else Place(tab.Button.image.rectTransform, i == Slots ? 501 : 10 + i * 70, 7, i == Slots ? 69 : 68, 30);
            tab.SetVertical(compact);
        }
        if (actor != null) RefreshNavigation();
    }
}
