using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.UI.Prefab;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Crafting;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Utils;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Libraries;

using Cultiway.UI.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.UI.CreatureInfoPages;

/// <summary>
/// 单位信息窗口的背包页，按特殊物品分类提供检索、对照和查看。
/// </summary>
public class InventoryPage : MonoBehaviour, IWorldBoundCreatureInfoPage, IJournalReading
{
    private const string AllItemsIconPath = "ui/icons/iconFavoriteItems";
    private readonly List<(SpecialItemCategoryAsset Category, Button Button)> categories = new();
    private Actor _actor;
    private ActorExtend _actorExtend;
    private SpecialItemCategoryAsset _selectedCategory;
    private UiJournalCatalog<InventoryEntry> catalog;

    public static void Setup(CreatureInfoPage page)
    {
        InventoryPage inventoryPage = page.gameObject.AddComponent<InventoryPage>();
        inventoryPage.Build(page.transform);
    }

    /// <summary>
    /// 将当前选中角色绑定到背包页并刷新物品快照。
    /// </summary>
    public static void Show(CreatureInfoPage page, Actor actor)
    {
        page.GetComponent<InventoryPage>().Bind(actor);
    }

    /// <summary>
    /// 一次性创建背包页的视觉结构和池化容器。
    /// </summary>
    private void Build(Transform parent)
    {
        var root = UiJournal.Block(parent, "Inventory Root", 0, 0, 246, 208, Color.clear).rectTransform;
        UiLayout.Stretch(root);
        var options = ModClass.L.SpecialItemCategoryLibrary.GetOrdered().ToList();
        options.Insert(0, null);
        float step = 240f / options.Count;
        foreach (var category in options)
        {
            var socket = UiJournal.Art(root, category?.id ?? "All", 2 + step * categories.Count, 0, step, 24, UiResources.Socket);
            socket.preserveAspect = true;
            var icon = UiJournal.Art(socket.transform, "Icon", (step - 16) / 2, 4, 16, 16, category?.iconPath ?? AllItemsIconPath);
            icon.preserveAspect = true;
            var button = UiJournal.Action(socket, () =>
            {
                _selectedCategory = category;
                catalog.Restart();
            });
            categories.Add((category, button));
        }
        catalog = new UiJournalCatalog<InventoryEntry>(root, "Item", entry => entry.Item.Id.ToString(), Describe,
            Refresh, Inspect, compact: true, drag: BeginDrag);
    }

    /// <summary>归还物品格后按分类和实物标识找回原页。</summary>
    Action IJournalReading.Remember()
    {
        var category = _selectedCategory;
        var point = catalog.Capture();
        return () => { _selectedCategory = category; catalog.Restore(point); };
    }

    private UiItemDrag.Offer? BeginDrag(InventoryEntry entry)
    {
        if (!entry.IsArtifact || entry.Item.IsNull) return null;
        Actor owner = _actor;
        return new UiItemDrag.Offer(WindowNewCreatureInfo.PortraitStage,
            JournalInspection.T(entry.Equipped ? "Unequip" : "Equip"), () => ApplyEquipment(owner, entry));
    }

    /// <summary>拖放与详情按钮走同一次归属、状态核验和装备调度。</summary>
    private void ApplyEquipment(Actor owner, InventoryEntry entry)
    {
        if (owner == null || owner != _actor || !owner.isAlive() || entry.Item.IsNull ||
            !_actorExtend.GetItems().Contains(entry.Item) || _actorExtend.IsArtifactEquipped(entry.Item) != entry.Equipped)
        {
            if (_actor != null && _actor.isAlive()) Refresh();
            return;
        }
        ToggleArtifact(entry.Item);
    }

    private void Bind(Actor actor)
    {
        bool changed = _actor != actor;
        _actor = actor;
        _actorExtend = actor.GetExtend();
        if (changed)
        {
            _selectedCategory = null;
            catalog.Reset();
        }
        else Refresh();
    }

    public void ClearWorldBinding()
    {
        _actor = null;
        _actorExtend = null;
        _selectedCategory = null;
        catalog.Clear(true);
    }

    internal static string Name(Entity item) => item.HasName ? item.Name.value :
        LMTools.GetOrFallback(item.GetComponent<SpecialItem>().Shape.shape_id, JournalInspection.T("Item"));

    private static UiJournalCatalog<InventoryEntry>.Face Describe(InventoryEntry entry)
    {
        var item = entry.Item;
        string grade = item.TryGetComponent(out ItemLevel level) ? level.GetName() : entry.Category?.GetName();
        if (entry.Equipped) grade += " · " + entry.State.GetName();
        return new(item.GetComponent<SpecialItem>().GetSprite(), Name(item), grade,
            entry.Equipped ? "+" : null, entry.Equipped ? entry.State.GetStateColor() : null,
            target =>
            {
                if (!item.IsNull) Tooltip.show(target, WorldboxGame.Tooltips.SpecialItem.id, new TooltipData { tip_name = item.Id.ToString() });
            });
    }

    /// <summary>库存变更后只重新绑定当前页，操作仍要核实实际归属。</summary>
    private void Refresh()
    {
        if (_actorExtend == null) return;
        var entries = CreateEntries();
        foreach (var (category, button) in categories)
        {
            int count = category == null ? entries.Count : entries.Count(entry => entry.Category == category);
            string name = category?.GetName() ?? "Cultiway.Inventory.Filter.All".Localize();
            UiTooltip.Set(button.gameObject, $"{name} · {count}", (category?.descriptionKey ?? "Cultiway.Inventory.Filter.All.Description").Localize());
            button.GetComponent<TipButton>().showOnClick = false;
            button.interactable = count != 0 || category == null;
            button.image.color = category == _selectedCategory ? UiJournal.Style.Gold : UiJournal.Style.Muted;
        }
        catalog.Bind(entries.Where(entry => (_selectedCategory == null || entry.Category == _selectedCategory) &&
            (catalog.Matches(Name(entry.Item)) || catalog.Matches(entry.Category?.GetName()))),
            "Cultiway.Catalog.Items".Localize(), (entries.Count == 0 ? "Cultiway.Inventory.Empty" : "Cultiway.Inventory.FilterEmpty").Localize());
    }

    private void Inspect(InventoryEntry entry)
    {
        Entity item = entry.Item;
        if (item.IsNull || !_actorExtend.GetItems().Contains(item) && !InscribedDevices.NearbyDevices(_actor).Contains(item))
        {
            Refresh();
            return;
        }
        var inspection = WindowNewCreatureInfo.Inspection;
        if (entry.IsArtifact)
        {
            Actor owner = _actor;
            inspection.ShowItem(item, owner, JournalInspection.T(entry.Equipped ? "Unequip" : "Equip"),
                () => ApplyEquipment(owner, entry));
        }
        else if (entry.IsElixir && IsCurrentControlledActor())
            inspection.ShowItem(item, _actor, JournalInspection.T("Consume"), () => ConsumeElixir(item));
        else if (IsCurrentControlledActor() && (Content.Crafting.MaterialWorkshop.Options(item).Any() ||
                 Content.Crafting.MaterialWorkshop.Blends(_actor, item).Any()))
            inspection.ShowWorkshop(item, _actor, Refresh);
        else inspection.ShowItem(item, _actor);
    }

    /// <summary>
    /// 解析物品分类、品阶和装备状态，并按页面规则生成排序后的库存快照。
    /// </summary>
    private List<InventoryEntry> CreateEntries()
    {
        List<InventoryEntry> entries = new();
        SpecialItemCategoryLibrary categories = ModClass.L.SpecialItemCategoryLibrary;
        foreach (Entity item in _actorExtend.GetItems().Concat(InscribedDevices.NearbyDevices(_actor)))
        {
            SpecialItemCategoryAsset category = categories.Resolve(item);
            bool isArtifact = item.HasComponent<Artifact>();
            bool isElixir = item.HasComponent<Elixir>();
            EquippedArtifactRelation relation = default;
            bool equipped = isArtifact &&
                            _actorExtend.TryGetArtifactEquipRelation(
                                item,
                                out relation);
            int level = item.TryGetComponent(out ItemLevel itemLevel)
                ? (int)itemLevel
                : -1;
            entries.Add(new InventoryEntry(
                item,
                category,
                isArtifact,
                isElixir,
                equipped,
                equipped ? relation.state : default,
                level));
        }

        entries.Sort(CompareEntries);
        return entries;
    }

    /// <summary>
    /// 按分类、装备状态、品阶和实体 ID 形成确定性顺序，未分类物品排在最后。
    /// </summary>
    private static int CompareEntries(InventoryEntry left, InventoryEntry right)
    {
        int leftOrder = left.Category?.order ?? int.MaxValue;
        int rightOrder = right.Category?.order ?? int.MaxValue;
        int result = leftOrder.CompareTo(rightOrder);
        if (result != 0) return result;

        result = right.Equipped.CompareTo(left.Equipped);
        if (result != 0) return result;

        result = right.Level.CompareTo(left.Level);
        return result != 0 ? result : left.Item.Id.CompareTo(right.Item.Id);
    }

    private void ToggleArtifact(Entity item)
    {
        if (_actorExtend.IsArtifactEquipped(item))
        {
            _actorExtend.UnequipArtifact(item, suppressAutoEquip: true);
        }
        else
        {
            _actorExtend.EquipArtifact(item, locked: true);
        }
        WindowNewCreatureInfo.ShowInventoryAfterChange();
    }

    /// <summary>只有当前唯一受控角色能从自己的背包手动服用丹药。</summary>
    private bool IsCurrentControlledActor()
    {
        return _actor != null && !_actor.isRekt() && ControllableUnit.count() == 1 &&
               ReferenceEquals(ControllableUnit.getControllableUnit(), _actor) &&
               ControllableUnit.isControllingUnit(_actor);
    }

    private void ConsumeElixir(Entity item)
    {
        if (!IsCurrentControlledActor() || item.IsNull || !item.HasComponent<Elixir>()) return;

        Elixir elixir = item.GetComponent<Elixir>();
        string name = elixir.Type?.GetName() ?? "Cultiway.Inventory.Elixir.Unknown".Localize();
        if (!_actorExtend.TryConsumeElixir(item))
        {
            ShowTip(string.Format("Cultiway.Inventory.Elixir.CannotConsume".Localize(), name));
            return;
        }

        _actorExtend.MarkCultiwayStatsDirty();
        _actor.setStatsDirty();
        _actor.updateStats();
        ShowTip(string.Format("Cultiway.Inventory.Elixir.Consumed".Localize(), name));
        WindowNewCreatureInfo.ShowInventoryAfterChange();
    }

    private static void ShowTip(string text)
    {
        if (!string.IsNullOrEmpty(text)) WorldTip.showNow(text, false, "top", 2.5f);
    }

    /// <summary>
    /// 单次刷新使用的库存展示快照。
    /// </summary>
    private readonly struct InventoryEntry
    {
        public readonly Entity Item;
        public readonly SpecialItemCategoryAsset Category;
        public readonly bool IsArtifact;
        public readonly bool IsElixir;
        public readonly bool Equipped;
        public readonly ArtifactControlState State;
        public readonly int Level;

        public InventoryEntry(
            Entity item,
            SpecialItemCategoryAsset category,
            bool isArtifact,
            bool isElixir,
            bool equipped,
            ArtifactControlState state,
            int level)
        {
            Item = item;
            Category = category;
            IsArtifact = isArtifact;
            IsElixir = isElixir;
            Equipped = equipped;
            State = state;
            Level = level;
        }
    }
}
