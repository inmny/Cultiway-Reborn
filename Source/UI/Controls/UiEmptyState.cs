using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>目录与滚动区共用的空状态。两侧留出原版列表的图标位，中间保留可换行的提示。</summary>
internal sealed class UiEmptyState
{
    public Text Text { get; }
    internal RectTransform Root { get; }

    public UiEmptyState(Transform parent, string value, float width, float height, string icon = UiIcons.Search)
    {
        if (!UiInk.OnPaper(parent) || width < 96)
        {
            Text = UiElements.CreateText(parent, "Empty", value, width, height, 7, TextAnchor.MiddleCenter);
            Text.raycastTarget = false;
            Root = Text.rectTransform;
            return;
        }
        Root = UiJournal.Art(parent, "EmptyRow", 0, 0, width, height, UiInk.Empty).rectTransform;
        UiLayout.SetSize(Root, width, height);
        Root.anchorMin = Root.anchorMax = new Vector2(.5f, .5f);
        Root.anchoredPosition = Vector2.zero;
        int side = Mathf.Clamp((int)height - 4, 1, 20);
        UiJournal.Art(Root, "Left", 6, (height - side) / 2, side, side, icon).preserveAspect = true;
        UiJournal.Art(Root, "Right", width - side - 6, (height - side) / 2, side, side, icon).preserveAspect = true;
        Text = UiJournal.Label(Root, "Empty", side + 8, 1, width - side * 2 - 16, height - 2, 9,
            UiJournal.Style.Muted, TextAnchor.MiddleCenter);
        Text.text = value;
    }

    public void SetVisible(bool visible) => Root.gameObject.SetActive(visible);
}
