using UnityEngine;
using UnityEngine.EventSystems;

namespace Cultiway.UI;

/// <summary>物品格在按下到松手间被复用时，撤销原指针的点击，保留键盘提交。</summary>
internal sealed class UiBoundPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    private object key;
    private PointerEventData held;

    internal void Bind(object next)
    {
        if (!Equals(key, next)) Cancel();
        key = next;
    }

    public void OnPointerDown(PointerEventData data)
    {
        if (held == null) held = data;
        else if (held != data) data.eligibleForClick = false;
    }

    public void OnPointerUp(PointerEventData data)
    {
        if (held == data) held = null;
    }

    private void Cancel()
    {
        if (held != null)
        {
            held.eligibleForClick = false;
            held.pointerDrag = null;
            GetComponent<UiItemDrag>()?.Cancel();
        }
        held = null;
    }

    private void OnDisable() => Cancel();
    private void OnApplicationFocus(bool focused) { if (!focused) Cancel(); }
}
