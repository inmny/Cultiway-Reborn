using System.Collections.Generic;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.UI.Prefab;
using Cultiway.Utils.Extension;
using NeoModLoader.api.attributes;
using UnityEngine;

namespace Cultiway.UI.CreatureInfoPages;

public class StatusEffectPage : MonoBehaviour, IWorldBoundCreatureInfoPage, IJournalReading
{
    private UiGroupedTable table;

    public static void Setup(CreatureInfoPage page)
    {
        var view = page.gameObject.AddComponent<StatusEffectPage>();
        view.table = new UiGroupedTable(page.transform, WindowNewCreatureInfo.PageScrollbarTemplate,
            "Status", "Cultiway.Table.Status", "Cultiway.Table.Time");
    }

    [Hotfixable]
    public static void Show(CreatureInfoPage page, Actor actor)
    {
        var items = new List<UiGroupedTable.Item>();
        foreach (var status in actor.GetExtend().GetStatuses())
        {
            if (!StatusService.IsActive(status)) continue;
            var asset = status.GetComponent<StatusComponent>().Type;
            bool negative = asset.GetExtend<StatusAssetExtend>().negative;
            items.Add(new UiGroupedTable.Item
            {
                Group = (negative ? "Cultiway.Table.Harmful" : "Cultiway.Table.Other").Localize(),
                Icon = asset.GetSpriteIcon(), Title = asset.GetName(), Value = PossessionStatusEffectIcon.GetTimeText(status),
                Rank = StatusService.Remaining(status), Inspect = () =>
                {
                    if (StatusService.IsActive(status)) WindowNewCreatureInfo.Inspection.ShowStatus(status);
                }
            });
        }
        page.GetComponent<StatusEffectPage>().table.Show(actor.id, items);
    }

    System.Action IJournalReading.Remember() => table.Remember();
    public void ClearWorldBinding() => table.Clear();
}
