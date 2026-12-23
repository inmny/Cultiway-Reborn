using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>标记可滚动列表的条目根节点，禁止 Tooltip 抢占整行指针事件。</summary>
internal sealed class UiListRowRootMarker : MonoBehaviour
{
}

/// <summary>列表 Row 的统一背景与可选点击表面，领域组件继续拥有具体槽位。</summary>
internal sealed class UiListRowChrome
{
    public Image Background { get; }
    public Button Button { get; }

    private readonly bool journal;

    private UiListRowChrome(Image background, Button button)
    {
        journal = background.GetComponentInParent<UiJournalScope>(true) != null;
        if (journal) UiJournal.SetRowSurface(background, false);
        Background = background;
        Button = button;
    }

    public static UiListRowChrome Attach(GameObject root, bool clickable)
    {
        MarkRoot(root);
        Image background = root.GetComponent<Image>() ?? root.AddComponent<Image>();
        UiResources.ApplySurface(background, UiSurface.WindowInner);
        Button button = clickable ? root.GetComponent<Button>() ?? root.AddComponent<Button>() : null;
        if (button != null) button.targetGraphic = background;
        return new UiListRowChrome(background, button);
    }

    public static UiListRowChrome From(GameObject root)
    {
        MarkRoot(root);
        return new UiListRowChrome(root.GetComponent<Image>(), root.GetComponent<Button>());
    }

    /// <summary>行从对象池取出后按当前选中状态绑定标题和摘要。嵌入的按钮单独跟随自身状态。</summary>
    internal void Bind(UiControlState state, Text title, Text detail)
    {
        SetState(state);
        var colors = state == UiControlState.Selected || !UiInk.OnPaper(Background.transform)
            ? UiJournal.Style : UiTheme.Current.Ink;
        title.color = colors.Gold;
        detail.color = colors.Ivory;
    }

    public void SetState(UiControlState state)
    {
        if (journal)
        {
            UiJournal.SetRowSurface(Background, state == UiControlState.Selected);
            if (state is not (UiControlState.Selected or UiControlState.Normal))
                Background.color = UiStateStyle.ResolveColor(state);
        }
        else UiStateStyle.ApplyRow(Background, state);
    }

    private static void MarkRoot(GameObject root)
    {
        if (root.GetComponent<UiListRowRootMarker>() == null) root.AddComponent<UiListRowRootMarker>();
    }
}
