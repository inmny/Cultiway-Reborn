using System.Collections.Generic;
using Cultiway.Core.Components;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.UI;

/// <summary>本人和目标各自复用一组状态图标，跟随对应人物面板换行。</summary>
internal sealed class PossessionStatusEffectsUi(Transform parent)
{
    private readonly List<PossessionStatusEffectIcon> icons = new();
    private int count;

    /// <summary>原版和模组效果使用各自真实的状态提示。</summary>
    internal void Show(Actor actor, float top)
    {
        int index = 0;
        foreach (Status status in actor.getStatuses())
            if (status != null && !status.is_finished) Get(index++, top).Setup(status);
        foreach (var entity in actor.GetExtend().GetStatuses())
            if (!entity.IsNull && entity.HasComponent<StatusComponent>()) Get(index++, top).Setup(entity);
        while (count > index) icons[--count].Clear();
        count = index;
    }

    /// <summary>仅在首次出现更多状态时增加格子。</summary>
    private PossessionStatusEffectIcon Get(int index, float top)
    {
        if (index == icons.Count)
            icons.Add(Object.Instantiate(PossessionStatusEffectIcon.Prefab, parent, false));
        var icon = icons[index];
        var rect = (RectTransform)icon.transform;
        UiJournal.Place(rect, index % 9 * 22 + 4, top + index / 9 * 22, 20, 20);
        rect.localScale = Vector3.one * .72f;
        return icon;
    }

    internal bool Contains(Camera camera)
    {
        for (int i = 0; i < count; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(icons[i].RectTransform, Input.mousePosition, camera)) return true;
        return false;
    }

    internal void Clear()
    {
        while (count > 0) icons[--count].Clear();
    }
}
