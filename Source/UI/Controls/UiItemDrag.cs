using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>开始拖动才显示落点和随指图标。只有松在最高层落点上才执行开始时捕获的命令。</summary>
internal sealed class UiItemDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    internal readonly struct Offer(RectTransform target, string label, Action submit)
    {
        internal readonly RectTransform Target = target;
        internal readonly string Label = label;
        internal readonly Action Submit = submit;
    }
    internal Func<Offer?> Read;
    private Image ghost, target;
    private Offer? current;
    private int pointer;

    public void OnBeginDrag(PointerEventData data)
    {
        data.eligibleForClick = false;
        if (data.button != PointerEventData.InputButton.Left || current.HasValue || Read?.Invoke() is not { } offer) return;
        current = offer;
        pointer = data.pointerId;
        var stage = offer.Target;
        target = UiJournal.Block(stage, "EquipmentDrop", 0, 0, stage.rect.width, stage.rect.height, new Color(0, .16f, .14f, .35f));
        target.raycastTarget = true;
        float x = (stage.rect.width - 104) / 2;
        var banner = UiJournal.Art(target.transform, "Command", x, 48, 104, 30, UiResources.Inscription);
        UiJournal.Label(banner.transform, "Action", 0, 0, 104, 30, UiJournalStyle.Body, UiJournal.Style.Gold,
            TextAnchor.MiddleCenter).text = offer.Label;
        banner.GetComponentInChildren<Text>().color = UiJournal.Style.Ivory;
        ghost = UiJournal.Block(stage.parent, "DraggedItem", 0, 0, 34, 34, Color.white);
        ghost.sprite = transform.Find("Icon").GetComponent<Image>().sprite;
        ghost.raycastTarget = false;
        ghost.preserveAspect = true;
        ghost.rectTransform.pivot = Vector2.one * .5f;
        OnDrag(data);
    }

    public void OnDrag(PointerEventData data)
    {
        if (!current.HasValue || data.pointerId != pointer) return;
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)ghost.transform.parent,
                data.position, data.pressEventCamera, out var point)) ghost.transform.position = point;
    }

    public void OnEndDrag(PointerEventData data)
    {
        if (data.pointerId != pointer || current is not { } offer) return;
        var hit = data.pointerCurrentRaycast.gameObject;
        bool apply = hit && target && hit.transform.IsChildOf(target.transform) && offer.Target.gameObject.activeInHierarchy;
        Cancel();
        if (apply) offer.Submit();
    }

    internal void Cancel()
    {
        current = null;
        if (target) { target.gameObject.SetActive(false); Destroy(target.gameObject); }
        if (ghost) { ghost.gameObject.SetActive(false); Destroy(ghost.gameObject); }
    }

    private void OnDisable() => Cancel();
    private void OnApplicationFocus(bool focused) { if (!focused) Cancel(); }
}
