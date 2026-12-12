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
public class ArtifactPage : MonoBehaviour, IWorldBoundCreatureInfoPage
{
    private UiScrollPane list;
    private readonly List<UiJournal.Entry> rows = new();

    public static void Setup(CreatureInfoPage page)
    {
        var this_page = page.gameObject.AddComponent<ArtifactPage>();
        this_page.list = UiScrollPane.CreateVertical(page.transform, "Artifacts", 246, 208);
    }

    public static void Show(CreatureInfoPage page, Actor actor)
    {
        var this_page = page.GetComponent<ArtifactPage>();
        this_page.ClearWorldBinding();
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
            if (i == this_page.rows.Count) this_page.rows.Add(new UiJournal.Entry(this_page.list.Content, "EquippedArtifact"));
            EquippedArtifactRelation relation = actorExtend.E
                .GetRelation<EquippedArtifactRelation, Entity>(item);
            var sprite = item.GetComponent<SpecialItem>().GetSprite();
            string title = item.TryGetComponent(out EntityName name) ? name.value : LM.Get(item.GetComponent<ItemShape>().shape_id);
            string summary = $"{item.GetComponent<ItemLevel>().GetName()}  ·  {relation.state.GetName()}  ·  {relation.mode.GetName()}";
            this_page.rows[i].Bind(sprite, title, summary, () =>
            {
                WindowNewCreatureInfo.Inspection.ShowItem(item, actor, JournalInspection.T("Unequip"), () =>
                {
                    if (!item.IsNull && actorExtend.IsArtifactEquipped(item))
                        actorExtend.UnequipArtifact(item, suppressAutoEquip: true);
                    WindowNewCreatureInfo.ShowInventoryAfterChange();
                });
            });
        }
        this_page.list.ResetToTop();
    }

    public static string GetTitle(ActorExtend actor)
    {
        ArtifactLoadoutState state = actor.GetArtifactLoadoutState();
        float used = state.prepared_load + state.operating_load;
        return $"{LM.Get(nameof(ArtifactPage))} {used:0.#}/{actor.Base.stats[WorldboxGame.BaseStats.DivineSense.id]:0.#}";
    }

    public void ClearWorldBinding()
    {
        foreach (var row in rows) row.Clear();
    }

}
