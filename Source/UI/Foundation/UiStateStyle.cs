using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>一次性应用控件状态，避免窗口分别修改 sprite、颜色和交互性。</summary>
internal static class UiStateStyle
{
    public static void SetSelected(Button button, bool selected)
    {
        ApplyVisual(button, selected ? UiControlState.Selected : UiControlState.Normal);
    }

    public static void ApplyVisual(Button button, UiControlState state)
    {
        Image image = button.GetComponent<Image>();
        if (UiInk.OnPaper(image.transform))
        {
            bool active = state is UiControlState.Selected or UiControlState.Destructive or UiControlState.Error;
            UiJournal.SetKeySurface(image, active);
            if (state == UiControlState.Disabled && button.GetComponentInChildren<Text>(true) is { } label)
                label.color = UiTheme.Current.Ink.Muted;
            return;
        }
        if (state is UiControlState.Normal or UiControlState.Selected && button.GetComponentInParent<UiJournalEditScope>(true) != null)
        {
            UiJournal.SetKeySurface(image, state == UiControlState.Selected);
            return;
        }
        UiResources.ApplySurface(image,
            state == UiControlState.Destructive ? UiSurface.DestructiveButton : UiSurface.Button,
            ResolveColor(state));
    }

    public static void ApplyRow(Image image, UiControlState state)
    {
        image.color = ResolveColor(state);
    }

    public static Color ResolveColor(UiControlState state)
    {
        UiPalette palette = UiTheme.Current.Palette;
        return state switch
        {
            UiControlState.Selected => palette.Selected,
            UiControlState.Disabled => palette.Disabled,
            UiControlState.Success => palette.Success,
            UiControlState.Warning => palette.Warning,
            UiControlState.Error => palette.ErrorSurface,
            _ => palette.Normal,
        };
    }
}
