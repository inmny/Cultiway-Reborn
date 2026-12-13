using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Cultiway.UI;

/// <summary>只接收从当前视口命中的指针。拖动和双指缩放共用局部坐标，离开边缘仍能正常松手。</summary>
internal sealed class UiViewportInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IScrollHandler, IPointerClickHandler
{
    /// <summary>倍率、变化前的中心及中心位移。视口正中为零。</summary>
    internal Action<float, Vector2, Vector2> TransformView;
    /// <summary>短按位置。</summary>
    internal Action<Vector2> Pick;
    /// <summary>正在本视口操作的指针，Unity 的触点编号不保证连续。</summary>
    private PointerEventData first, second;
    private Vector2 a, b;
    private bool pinched;
    private int world;

    /// <summary>用按下所在的画布换算，适配窗口缩放和不同的轴心。</summary>
    private Vector2 Local(PointerEventData pointer, Vector2 screen)
    {
        var rect = (RectTransform)transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screen,
            pointer.pressEventCamera ?? pointer.enterEventCamera, out var point);
        return point - rect.rect.center;
    }

    public void OnPointerDown(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left) return;
        if (first == null && second == null)
        {
            world = MapBox.current_world_seed_id;
            first = data;
            a = Local(data, data.position);
            return;
        }
        data.eligibleForClick = false;
        if (pinched || first.pointerId < 0 || data.pointerId < 0 || data.pointerId == first.pointerId) return;
        first.eligibleForClick = false;
        second = data;
        b = Local(data, data.position);
        pinched = true;
    }

    public void OnInitializePotentialDrag(PointerEventData data)
    {
        if (pinched) data.useDragThreshold = false;
    }

    public void OnBeginDrag(PointerEventData data) => data.eligibleForClick = false;

    public void OnDrag(PointerEventData data)
    {
        if (data != first && data != second) return;
        if (world != MapBox.current_world_seed_id || Config.worldLoading) { Cancel(); return; }
        if (pinched && (first == null || second == null)) return;
        Vector2 point = Local(data, data.position);
        if (!pinched)
        {
            TransformView?.Invoke(1, a, point - a);
            a = point;
            return;
        }
        Vector2 centre = (a + b) * .5f;
        float span = Mathf.Max(1, Vector2.Distance(a, b));
        if (data == first) a = point;
        else b = point;
        TransformView?.Invoke(Mathf.Max(1, Vector2.Distance(a, b)) / span, centre, (a + b) * .5f - centre);
    }

    public void OnPointerUp(PointerEventData data)
    {
        if (pinched || world != MapBox.current_world_seed_id || Config.worldLoading) data.eligibleForClick = false;
        if (data == first) first = null;
        if (data == second) second = null;
        if (first == null && second == null) pinched = false;
    }

    public void OnPointerClick(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left && !data.dragging && data.eligibleForClick)
            Pick?.Invoke(Local(data, data.position));
    }

    public void OnScroll(PointerEventData data)
    {
        if (pinched) return;
        TransformView?.Invoke(Mathf.Pow(1.35f, Mathf.Clamp(data.scrollDelta.y, -3, 3)), Local(data, data.position), Vector2.zero);
        data.Use();
    }

    /// <summary>原触点失去归属，重新打开时等待新按下。</summary>
    internal void Cancel()
    {
        if (first != null) first.eligibleForClick = false;
        if (second != null) second.eligibleForClick = false;
        first = second = null;
        pinched = false;
    }

    private void OnDisable() => Cancel();
    private void OnApplicationFocus(bool focused) { if (!focused) Cancel(); }
}
