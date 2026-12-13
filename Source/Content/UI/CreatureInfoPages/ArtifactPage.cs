using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Utils;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.UI;
using Cultiway.UI.Prefab;
using Cultiway.UI.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using NeoModLoader.General;
using UnityEngine;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>
/// 单位信息窗口的"法宝"页：列出已装备法器，并用图标状态区分待命、运转与超载。
/// </summary>
public class ArtifactPage : MonoBehaviour, IWorldBoundCreatureInfoPage, IJournalReading
{
    private UiGroupedTable table;

    public static void Setup(CreatureInfoPage page)
    {
        var this_page = page.gameObject.AddComponent<ArtifactPage>();
        this_page.table = new UiGroupedTable(page.transform, WindowNewCreatureInfo.PageScrollbarTemplate,
            "EquippedArtifact", "Cultiway.Table.Artifact", "Cultiway.Table.Grade");
    }

    public static void Show(CreatureInfoPage page, Actor actor)
    {
        var this_page = page.GetComponent<ArtifactPage>();
        var items = new List<UiGroupedTable.Item>();
        var actorExtend = actor.GetExtend();
        List<Entity> artifacts = new(actorExtend.GetEquippedArtifacts());
        artifacts.Sort((left, right) =>
        {
            EquippedArtifactRelation leftRelation = actorExtend.E
                .GetRelation<EquippedArtifactRelation, Entity>(left);
            EquippedArtifactRelation rightRelation = actorExtend.E
                .GetRelation<EquippedArtifactRelation, Entity>(right);
            int stateOrder = rightRelation.state.CompareTo(leftRelation.state);
            return stateOrder != 0 ? stateOrder : left.Id.CompareTo(right.Id);
        });
        for (int i = 0; i < artifacts.Count; i++)
        {
            var item = artifacts[i];
            EquippedArtifactRelation relation = actorExtend.E
                .GetRelation<EquippedArtifactRelation, Entity>(item);
            var sprite = item.GetComponent<SpecialItem>().GetSprite();
            string title = item.TryGetComponent(out EntityName name) ? name.value : LM.Get(item.GetComponent<ItemShape>().shape_id);
            var grade = item.GetComponent<ItemLevel>();
            items.Add(new UiGroupedTable.Item
            {
                Icon = sprite, Title = title, Value = grade.GetName() + " · " + relation.mode.GetName(),
                Rank = (int)grade, Group = relation.state.GetName(), Inspect = () =>
                {
                    if (item.IsNull || actor.isRekt() || !actorExtend.IsArtifactEquipped(item)) return;
                    WindowNewCreatureInfo.Inspection.ShowItem(item, actor, JournalInspection.T("Unequip"), () =>
                    {
                        if (!item.IsNull && !actor.isRekt() && actorExtend.IsArtifactEquipped(item))
                            actorExtend.UnequipArtifact(item, suppressAutoEquip: true);
                        WindowNewCreatureInfo.ShowInventoryAfterChange();
                    });
                }
            });
        }
        this_page.table.Show(actor.id, items);
    }

    System.Action IJournalReading.Remember() => table.Remember();

    public static string GetTitle(ActorExtend actor)
    {
        ArtifactLoadoutState state = actor.GetArtifactLoadoutState();
        float used = state.prepared_load + state.operating_load;
        return $"{LM.Get(nameof(ArtifactPage))} {used:0.#}/{actor.Base.stats[WorldboxGame.BaseStats.DivineSense.id]:0.#}";
    }

    public void ClearWorldBinding()
    {
        table.Clear();
    }

}
