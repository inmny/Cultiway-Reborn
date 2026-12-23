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
    private bool compact;
    private UiStyleHost appearance;

    private void BuildStyles(UiJournal layout)
    {
        appearance = layout.Document.GetComponent<UiStyleHost>();
        appearance.Subject = () => actor;
        appearance.Arrange = FitPage;
        foreach (var page in new[] { layout.Spread.gameObject, directory.gameObject, inspection.gameObject })
            page.AddComponent<UiWidePage>().Changed = Reflow;
        appearance.Refresh();
    }

    private bool Narrow(bool requested) => requested && !journal.Spread.gameObject.activeSelf &&
        !directory.gameObject.activeSelf && !inspection.gameObject.activeSelf;

    private void Reflow()
    {
        if (appearance && journal?.Document && isActiveAndEnabled && compact != Narrow(appearance.Compact))
            appearance.Refresh();
    }

    /// <summary>只重排展示位置，保留当前人物、章节、演武和阅读位置。</summary>
    private void FitPage(UiPresentation style, bool requested)
    {
        compact = Narrow(requested);
        journal.Document.Resize(compact ? new Vector2(336, 362) : null);
        if (compact) style = new UiPresentation(UiPageLayout.Compact).Over(style);
        journal.Apply(style);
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
