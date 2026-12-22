using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Cultiway.UI;

/// <summary>复用输入框的校验与通知，支持单击、按住连调和键盘输入。</summary>
internal sealed class UiNumberStep : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private float next;
    private bool held, repeated;
    private Action change;

    /// <summary>在一个布局单元内夹住数值框，保留外层输入框原有的名称。</summary>
    internal static void Attach(InputField input, float width, int min = 0, int max = int.MaxValue)
    {
        var field = (RectTransform)input.transform;
        var group = UiLayout.Create(field.parent, input.name + "Step", true, width, field.rect.height, 1);
        group.transform.SetSiblingIndex(field.GetSiblingIndex());
        field.SetParent(group.transform, false);
        UiLayout.SetSize(field, width - 42, field.rect.height);
        input.textComponent.alignment = TextAnchor.MiddleCenter;
        input.textComponent.fontSize = 10;
        bool paper = UiInk.OnPaper(input.transform);
        if (paper) UiJournal.StyleSearch(input);
        Add(-1, UiIcons.Previous).transform.SetAsFirstSibling();
        Add(1, UiIcons.Next);

        Button Add(int delta, string icon)
        {
            var button = UiElements.CreateIconButton(group.transform, delta > 0 ? "More" : "Less", icon, 20, 22, null);
            if (paper) UiJournal.Slice(button.image, UiInk.Button);
            var step = button.gameObject.AddComponent<UiNumberStep>();
            step.change = () =>
            {
                if (!input.IsInteractable() || input.readOnly) return;
                int.TryParse(input.text, out int value);
                input.text = Math.Max(min, Math.Min(max, (long)value + delta)).ToString();
            };
            button.onClick.AddListener(() => { if (!step.repeated) step.change(); step.repeated = false; });
            return button;
        }
    }

    public void OnPointerDown(PointerEventData data)
    {
        held = data.button == PointerEventData.InputButton.Left;
        repeated = false;
        next = Time.unscaledTime + .45f;
    }
    public void OnPointerUp(PointerEventData data) => held = false;
    public void OnPointerExit(PointerEventData data) => held = false;
    private void OnDisable() => held = repeated = false;
    private void Update()
    {
        if (!held || Time.unscaledTime < next) return;
        repeated = true;
        next = Time.unscaledTime + .09f;
        change();
    }
}
