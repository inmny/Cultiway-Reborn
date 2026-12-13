using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>跟随原版历史的一次阅读位置。先重建资料，再按稳定层级归还滚动位置。</summary>
internal sealed class UiReadingPoint
{
    private readonly int world = MapBox.current_world_seed_id;
    private readonly ScrollWindow window;
    private readonly Action restore;
    private readonly (ScrollRect Scroll, Vector2 Offset)[] positions;

    private UiReadingPoint(ScrollWindow window, UiJournalScope scope)
    {
        this.window = window;
        restore = scope.Capture?.Invoke();
        positions = scope.GetComponentsInChildren<ScrollRect>()
            .Where(s => s.content && s.gameObject.activeInHierarchy)
            .Select(s => (s, s.content.anchoredPosition)).ToArray();
    }

    internal static UiReadingPoint Capture(ScrollWindow window)
    {
        var background = window.transform.Find("Background");
        var scope = background?.Find("Journal")?.GetComponent<UiJournalScope>() ?? background?.GetComponent<UiJournalScope>();
        return scope == null ? null : new UiReadingPoint(window, scope);
    }

    internal void ReturnTo(ScrollWindow target)
    {
        if (target == window && target.isActiveAndEnabled) target.StartCoroutine(AfterLayout());
    }

    private bool Current => window == ScrollWindow.getCurrentWindow() && !Config.worldLoading &&
                            MapBox.current_world_seed_id == world;

    private IEnumerator AfterLayout()
    {
        while (Current && ScrollWindow.isAnimationActive()) yield return null;
        if (!Current) yield break;
        restore?.Invoke();
        Canvas.ForceUpdateCanvases();
        foreach (var (scroll, offset) in positions)
        {
            if (!scroll || !scroll.isActiveAndEnabled || !scroll.content || !scroll.viewport) continue;
            scroll.StopMovement();
            Vector2 size = scroll.content.rect.size - scroll.viewport.rect.size;
            var next = scroll.content.anchoredPosition;
            if (scroll.vertical) next.y = Mathf.Clamp(offset.y, 0, Mathf.Max(0, size.y));
            if (scroll.horizontal) next.x = Mathf.Clamp(offset.x, -Mathf.Max(0, size.x), 0);
            scroll.content.anchoredPosition = next;
        }
    }
}
