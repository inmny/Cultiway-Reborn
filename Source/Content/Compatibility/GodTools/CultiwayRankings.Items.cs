using System;
using System.Collections.Generic;
using Cultiway.Content.Artifacts.ActiveAbilities;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Compatibility.GodTools;

/// <summary>物品榜与背包共用分类。每次打开榜单时只读取该类的实际物件。</summary>
internal static partial class CultiwayRankings
{
    /// <summary>列表只保存显示资料，点击时用持久编号重新查找物件。</summary>
    private sealed class InventoryRow
    {
        /// <summary>物品身份、归属与类别。</summary>
        public string Key, Name, Holder, Creator, Shape;
        /// <summary>原物品的图标。</summary>
        public Sprite Icon;
        /// <summary>未定品阶的物品不参与品阶统计。</summary>
        public ItemLevel? Grade;
        /// <summary>法宝能力数。</summary>
        public int Abilities;
        /// <summary>只有符箓与卷轴带有封存资料。</summary>
        public SealedSpellDescription Seal;
    }

    /// <summary>物品专属列只解释本类资料，查询、定位和品阶均由同一个入口提供。</summary>
    /// <param name="api">已就绪的天榜接口。</param>
    private static void RegisterItems(GodToolsRankingApi api)
    {
        RegisterInventory(api, Artifacts, SpecialItemCategories.Artifact, ArtifactIcon,
            () => ModClass.I.W.Query<Artifact, SpecialItem>().Entities,
            (item, row) => row.Abilities = item.TryGetComponent(out ArtifactAbilitySet set) ? set.abilities?.Length ?? 0 : 0);
        api.Field<InventoryRow>(Artifacts, "abilities", Locale + "abilities", "Number", row => api.Number(row.Abilities));
        api.Field<InventoryRow>(Artifacts, "shape", Locale + "shape", "Choice", row => api.Choice(row.Shape, row.Shape.Localize()));
        api.Board(Artifacts, Locale + "artifact_board", Group, 400, ArtifactIcon, "level", "abilities", "holder");

        const string materials = "cultiway:materials";
        var ingredient = SpecialItemCategories.Ingredient;
        RegisterInventory(api, materials, ingredient, ingredient.iconPath, () => ModClass.I.W.Query<SpecialItem>().Entities);
        api.Field<InventoryRow>(materials, "shape", Locale + "material_shape", "Category",
            row => api.Choice(row.Shape, row.Shape.Localize()), icon: ingredient.iconPath);
        api.Board(materials, Locale + "material_board", Group, 500, ingredient.iconPath, "level", "shape", "holder");

        RegisterPaper(api, "cultiway:talismans", SpecialItemCategories.Talisman, "talisman_board", 600,
            () => ModClass.I.W.Query<SpecialItem, Talisman>().Entities);
        RegisterPaper(api, "cultiway:scrolls", SpecialItemCategories.MagicScroll, "scroll_board", 700,
            () => ModClass.I.W.Query<SpecialItem, MagicScroll>().Entities);
    }

    /// <summary>共用物品编号、实际归属、详情与定位。已消耗和制作中的物品不入榜。</summary>
    private static void RegisterInventory(GodToolsRankingApi api, string id, SpecialItemCategoryAsset category,
        string icon, Func<IEnumerable<Entity>> query, Action<Entity, InventoryRow> populate = null)
    {
        api.Source<InventoryRow>(id, Read, row => row.Key, row => row.Name, row => row.Icon, key =>
        {
            if (Find(key, out var item))
                Tooltip.show(Anchor, WorldboxGame.Tooltips.SpecialItem.id, new TooltipData { tip_name = Key(item.Id) });
        }, key =>
        {
            lock (EntityStoreLock.GlobalLock)
                return Find(key, out var item) ? GetHolder(item).Tile : null;
        });
        api.Field<InventoryRow>(id, "name", Locale + "name", "Text", row => api.Text(row.Name));
        api.Field<InventoryRow>(id, "level", Locale + "grade", "Ordinal",
            row => row.Grade is ItemLevel grade ? Grade(api, grade) : null, GradeOptions, icon);
        api.Field<InventoryRow>(id, "holder", Locale + "holder", "Text", row => api.Text(row.Holder));
        api.Field<InventoryRow>(id, "creator", Locale + "creator", "Text", row => api.Text(row.Creator));

        bool Matches(Entity item) => !item.IsNull && !item.Tags.HasAny(Tags.Get<TagUncompleted, TagConsumed, TagRecycle>()) &&
            item.HasComponent<SpecialItem>() && ModClass.L.SpecialItemCategoryLibrary.Resolve(item) == category;

        bool Find(string key, out Entity item)
        {
            item = default;
            return ParseKey(key, out long pid) && ModClass.I.W.TryGetEntityByPid(pid, out item) && Matches(item);
        }

        IEnumerable<InventoryRow> Read()
        {
            var rows = new List<InventoryRow>();
            lock (EntityStoreLock.GlobalLock)
            {
                foreach (var item in query())
                {
                    if (!Matches(item) || !item.TryGetComponent(out ItemShape shape)) continue;
                    var row = new InventoryRow
                    {
                        Key = Key(item.Pid), Name = EntityName(item, shape.shape_id), Shape = shape.shape_id,
                        Icon = shape.Type == null ? SpriteTextureLoader.getSprite(icon) : item.GetComponent<SpecialItem>().GetSprite(),
                        Grade = item.TryGetComponent(out ItemLevel grade) ? grade : null,
                        Holder = GetHolder(item).Name,
                        Creator = item.TryGetComponent(out ItemCreation creation) ? creation.creator : null
                    };
                    populate?.Invoke(item, row);
                    rows.Add(row);
                }
            }
            return rows;
        }
    }

    /// <summary>纸张榜保留旧的筛选编号，单独区分制作费用和封存的施法层次。</summary>
    private static void RegisterPaper(GodToolsRankingApi api, string id, SpecialItemCategoryAsset category,
        string name, int order, Func<IEnumerable<Entity>> query)
    {
        var icon = category.iconPath;
        RegisterInventory(api, id, category, icon, query, (item, row) => row.Seal = SealedSpellDescription.Read(item));
        api.Field<InventoryRow>(id, "spell", SealedSpellDescription.Prefix + "sealed_spell", "Text", row => api.Text(row.Seal.Spell));
        api.Field<InventoryRow>(id, "strength", SealedSpellDescription.Prefix + (category == SpecialItemCategories.MagicScroll ? "mana_cost" : "talisman_strength"),
            "Number", row => row.Seal.Cost is float cost ? api.Number(cost) : null);
        api.Field<InventoryRow>(id, "power", SealedSpellDescription.Prefix + "talisman_power", "Number", row => api.Number(row.Seal.Power));
        api.Field<InventoryRow>(id, "element", Locale + "element", "Category", row => api.Choice(row.Seal.ElementId, row.Seal.ElementName));
        api.Field<InventoryRow>(id, "affixes", SealedSpellDescription.Prefix + "affixes", "Tags", row => api.Tags(row.Seal.Affixes));
        api.Field<InventoryRow>(id, "follow", SealedSpellDescription.Prefix + "follow", "Text", row => api.Text(row.Seal.Follow));
        api.Board(id, Locale + name, Group, order, icon, "power", "spell", "follow");
    }
}
