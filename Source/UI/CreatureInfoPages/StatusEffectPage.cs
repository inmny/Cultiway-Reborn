using System.Collections.Generic;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using NeoModLoader.api.attributes;
using UnityEngine;

namespace Cultiway.UI.CreatureInfoPages;

public class StatusEffectPage : MonoBehaviour, IWorldBoundCreatureInfoPage
{
    private readonly List<UiJournal.Entry> rows = new();
    private UiScrollPane list;

    public static void Setup(CreatureInfoPage page)
    {
        var view = page.gameObject.AddComponent<StatusEffectPage>();
        view.list = UiScrollPane.CreateVertical(page.transform, "Statuses", 246, 208);
    }

    [Hotfixable]
    public static void Show(CreatureInfoPage page, Actor actor)
    {
        var view = page.GetComponent<StatusEffectPage>();
        view.ClearWorldBinding();
        int index = 0;
        foreach (var status in actor.GetExtend().GetStatuses())
        {
            if (!StatusService.IsActive(status)) continue;
            var asset = status.GetComponent<StatusComponent>().Type;
            if (index == view.rows.Count) view.rows.Add(new UiJournal.Entry(view.list.Content, "Status"));
            view.rows[index++].Bind(asset.GetSpriteIcon(), asset.GetName(), PossessionStatusEffectIcon.GetTimeText(status),
                () => WindowNewCreatureInfo.Inspection.ShowStatus(status));
        }
        view.list.ResetToTop();
    }

    public void ClearWorldBinding()
    {
        foreach (var row in rows) row.Clear();
    }
}
