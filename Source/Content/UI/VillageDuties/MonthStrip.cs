using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Cultiway.Content.UI.VillageDuties;

/// <summary>一次拖动用起点的相反状态涂过月份，单击仍交给原版开关。</summary>
internal sealed class MonthStrip : MonoBehaviour, IBeginDragHandler, IDragHandler
{
    internal Toggle[] Months;
    private int start;
    private bool work;

    public void OnBeginDrag(PointerEventData data)
    {
        start = Array.IndexOf(Months, GetComponent<Toggle>());
        work = !Months[start].isOn;
        data.eligibleForClick = false;
    }

    public void OnDrag(PointerEventData data)
    {
        var rect = (RectTransform)transform.parent;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, data.pressEventCamera, out var local)) return;
        var from = (RectTransform)Months[0].transform;
        float stride = ((RectTransform)Months[1].transform).anchoredPosition.x - from.anchoredPosition.x;
        int end = Mathf.Clamp(Mathf.RoundToInt((local.x - rect.rect.xMin - from.anchoredPosition.x) / stride), 0, Months.Length - 1);
        for (int i = Math.Min(start, end); i <= Math.Max(start, end); i++) Months[i].isOn = work;
    }
}
