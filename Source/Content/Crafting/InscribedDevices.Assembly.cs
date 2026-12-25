using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Artifacts.ActiveAbilities;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>插口保留原物，工具头决定可执行的工作。槽位号与模型部件对应。</summary>
internal enum DeviceSlot { Left, Right, Rack, Core, Base, Pole, Silk }
internal enum DeviceTool { Empty, Pick, Grip, Stove, Basket, Clamp, Relic, Cell, Feet, Legs, Float, Rod, Cloth }

/// <summary>物品只允许一个宿主。仓库转手和读回都检查双向关系。</summary>
internal struct DeviceAttachment : IComponent
{
    public Entity Host;
    public int Slot;
    public DeviceTool Tool;
}

internal static partial class InscribedDevices
{
    internal const int SlotCount = 5 + 2 * (MaxNodes - 1);
    internal static DeviceSlot FlagSlot(int node, bool silk) => (DeviceSlot)(5 + (node - 1) * 2 + (silk ? 1 : 0));
    internal static int NodeOf(DeviceSlot slot) => (int)slot < 5 ? 0 : 1 + ((int)slot - 5) / 2;
    internal static bool IsSilk(DeviceSlot slot) => slot >= DeviceSlot.Silk && (int)slot % 2 == 0;

    /// <summary>收面和放倒旗杆只改变现有构件的姿态和用途。重布时保留人工选择。</summary>
    internal static bool Fold(ActorExtend owner, Entity item, int revision, DeviceSlot slot)
    {
        int index = NodeOf(slot);
        if (!Usable(owner, item) || !item.TryGetComponent(out InscribedDevice device) || device.Mobile ||
            revision != device.Revision || index < 1 || index >= device.Nodes.Length || device.Broken(index)) return false;
        if (IsSilk(slot)) device.Folded ^= 1 << index;
        else device.Lowered ^= 1 << index;
        device.Parents = new int[device.Nodes.Length];
        RefreshNetwork(ref device);
        device.Revision++;
        item.Set(device);
        return true;
    }

    /// <summary>空装配表沿用原有随架工具组。明确装配后依照真实工具派工。</summary>
    internal static DeviceTool Tool(in InscribedDevice device, DeviceSlot slot)
    {
        if (device.Fittings == null)
        {
            if (!device.Mobile) return DeviceTool.Empty;
            return (device.Work, slot) switch
            {
                (DeviceWork.Mine, DeviceSlot.Left) => DeviceTool.Pick,
                (DeviceWork.Tend or DeviceWork.Repair, DeviceSlot.Right) => DeviceTool.Grip,
                (DeviceWork.Repair, DeviceSlot.Left) => DeviceTool.Clamp,
                (DeviceWork.Brew, DeviceSlot.Rack) => DeviceTool.Stove,
                (DeviceWork.Mine or DeviceWork.Haul, DeviceSlot.Rack) => DeviceTool.Basket,
                _ => DeviceTool.Empty
            };
        }
        Entity part = device.Fittings[(int)slot];
        return !part.IsNull && part.TryGetComponent(out DeviceAttachment link) && link.Slot == (int)slot
            ? link.Tool : DeviceTool.Empty;
    }

    /// <summary>采掘和维修需要不同的作业端，货篮和夹臂可跨工单使用。</summary>
    private static bool Supports(InscribedDevice device, DeviceWork job)
    {
        if (device.Fittings == null || !device.Mobile || job == DeviceWork.Cast) return true;
        var left = Tool(device, DeviceSlot.Left);
        var right = Tool(device, DeviceSlot.Right);
        var back = Tool(device, DeviceSlot.Rack);
        bool Has(DeviceTool tool) => tool == left || tool == right || tool == back;
        return job switch
        {
            DeviceWork.Mine => Has(DeviceTool.Pick) && Has(DeviceTool.Basket),
            DeviceWork.Tend => Has(DeviceTool.Grip),
            DeviceWork.Brew => Has(DeviceTool.Stove),
            DeviceWork.Haul => Has(DeviceTool.Basket),
            DeviceWork.Repair => Has(DeviceTool.Grip) && Has(DeviceTool.Clamp),
            _ => false
        };
    }

    /// <summary>岗位只关心能力。接口、物性和部件份额决定允许制作的工具头。</summary>
    internal static IEnumerable<DeviceTool> Options(ActorExtend owner, Entity part, bool mobile, DeviceSlot slot)
    {
        if (!part.IsAvailable() || part.HasComponent<DeviceAttachment>() || part.HasComponent<InscribedDevice>()) yield break;
        if (slot == DeviceSlot.Rack && part.HasComponent<ArtifactAbilitySet>() && owner.IsArtifactEquipped(part) &&
            !part.HasComponent<ArtifactDeployment>() && !part.HasComponent<ArtifactYuanshenControl>() && !Busy(part))
            yield return DeviceTool.Relic;
        if (!part.TryGetComponent(out MaterialLot lot) || !MaterialWorkshop.Available(part) || lot.Units < 20) yield break;
        if (slot >= DeviceSlot.Pole && lot.FittingWear >= (IsSilk(slot) ? FabricLife : Endurance)) yield break;
        bool billet = lot.Form is "Tempered" or "Carved" or "Alloy";
        if (slot == DeviceSlot.Core && lot.Conductive && (billet || lot.Supports(MaterialStructure.CrystalLattice) ||
            lot.Supports(MaterialStructure.ThunderVein))) yield return DeviceTool.Cell;
        if (!mobile)
        {
            if (IsSilk(slot) && (lot.Supports(MaterialStructure.Fibre) || lot.Supports(MaterialStructure.Cloth) ||
                lot.Supports(MaterialStructure.Thread))) yield return DeviceTool.Cloth;
            if (slot >= DeviceSlot.Pole && !IsSilk(slot) && billet) yield return DeviceTool.Rod;
            yield break;
        }
        if (slot is DeviceSlot.Left or DeviceSlot.Right)
        {
            if (billet || lot.Supports(MaterialStructure.Grain)) yield return DeviceTool.Pick;
            if (billet || lot.Supports(MaterialStructure.Fibre)) yield return DeviceTool.Grip;
            if (billet || lot.Supports(MaterialStructure.Metal)) yield return DeviceTool.Clamp;
        }
        if (slot == DeviceSlot.Rack)
        {
            if (billet || lot.Supports(MaterialStructure.Cloth)) yield return DeviceTool.Basket;
            if (billet || lot.Supports(MaterialStructure.Heat)) yield return DeviceTool.Stove;
        }
        if (slot == DeviceSlot.Base && billet)
        {
            yield return DeviceTool.Feet;
            yield return DeviceTool.Legs;
            if (lot.Conductive) yield return DeviceTool.Float;
        }
    }

    private static bool Busy(Entity part) => !part.IsNull && part.TryGetComponent(out ArtifactAbilityRuntime runtime) &&
        runtime.abilities != null && runtime.abilities.Any(entry => entry.activity_kind != ArtifactAbilityActivityKind.None);

    /// <summary>把实际物品锁在一个槽位。换件先检查工单、在途器身和代次，随后提交双向关系。</summary>
    internal static bool Fit(ActorExtend owner, Entity item, int revision, DeviceSlot slot, Entity part, DeviceTool tool)
    {
        if (!Usable(owner, item) || !item.TryGetComponent(out InscribedDevice device) || device.Revision != revision ||
            device.Owner != 0 && device.Owner != owner.Base.id || pending.ContainsKey(item) || device.Cargo != null ||
            (uint)slot >= SlotCount || NodeOf(slot) >= device.Nodes.Length || (tool == DeviceTool.Relic && device.Owner == 0)) return false;
        var parts = device.Fittings == null ? new Entity[SlotCount] : (Entity[])device.Fittings.Clone();
        var old = parts[(int)slot];
        if (Busy(old)) return false;
        if (tool == DeviceTool.Empty)
        {
            if (old.IsNull || !part.IsNull) return false;
        }
        else if (part.IsNull || part == item || !owner.GetItems().Contains(part) ||
            !Options(owner, part, device.Mobile, slot).Contains(tool)) return false;
        if (slot == DeviceSlot.Core)
        {
            float capacity = device.Storage * (part.IsNull ? 1 : 1 + part.GetComponent<MaterialLot>().Conduction);
            if (device.Charge > capacity) return false;
        }
        int node = NodeOf(slot);
        parts[(int)slot] = part;
        device.Fittings = parts;
        device.Revision++;
        if (!part.IsNull)
        {
            part.AddComponent(new DeviceAttachment { Host = item, Slot = (int)slot, Tool = tool });
            if (tool != DeviceTool.Relic) part.AddTag<TagOccupied>();
        }
        if (node > 0)
        {
            // 更换时原件带走自身磨损。空插口停用，装入后重新检查当前通路。
            if (IsSilk(slot))
            {
                device.FabricWear ??= new int[device.Nodes.Length];
                device.FabricWear[node] = part.IsNull ? FabricLife : part.GetComponent<MaterialLot>().FittingWear;
            }
            else device.Wear[node] = part.IsNull ? Endurance : part.GetComponent<MaterialLot>().FittingWear;
            device.Parents = new int[device.Nodes.Length];
            RefreshNetwork(ref device);
        }
        if (!Supports(device, device.Work)) StopWork(ref device);
        if (parts.All(value => value.IsNull)) device.Fittings = null;
        item.Set(device);
        Release(item, old);
        return true;
    }

    private static void StopWork(ref InscribedDevice device)
    {
        device.Work = DeviceWork.Cast;
        device.UseTreasury = device.Maintain = false;
    }

    private static void Release(Entity item, Entity part)
    {
        if (part.IsNull || !part.TryGetComponent(out DeviceAttachment link) || link.Host != item) return;
        if (link.Tool != DeviceTool.Relic) part.RemoveTag<TagOccupied>();
        part.RemoveComponent<DeviceAttachment>();
    }

    /// <summary>转移前交还原物。强制转移只清理仍指向本次安装的那一个槽位。</summary>
    internal static void Unlink(Entity item)
    {
        if (item.IsNull) return;
        if (item.TryGetComponent(out DeviceAttachment attachment))
        {
            var host = attachment.Host;
            if (!host.IsNull && host.TryGetComponent(out InscribedDevice parent) && parent.Fittings != null &&
                parent.Fittings[attachment.Slot] == item)
            {
                parent.Fittings[attachment.Slot] = default;
                if (parent.Fittings.All(value => value.IsNull)) parent.Fittings = null;
                if (attachment.Tool is DeviceTool.Cloth or DeviceTool.Rod)
                {
                    int node = NodeOf((DeviceSlot)attachment.Slot);
                    if (node < parent.Nodes.Length)
                    {
                        if (attachment.Tool == DeviceTool.Rod) parent.Wear[node] = Endurance;
                        else parent.FabricWear[node] = FabricLife;
                        RefreshNetwork(ref parent);
                    }
                }
                if (attachment.Tool == DeviceTool.Cell && parent.Charge > parent.Storage)
                {
                    parent.Dissipated += parent.Charge - parent.Storage;
                    parent.Charge = parent.Storage;
                }
                parent.Revision++;
                if (!Supports(parent, parent.Work)) StopWork(ref parent);
                host.Set(parent);
            }
            Release(host, item);
        }
        if (!item.TryGetComponent(out InscribedDevice device) || device.Fittings == null) return;
        foreach (var part in device.Fittings) Release(item, part);
        device.Fittings = null;
        if (device.Charge > device.Storage)
        {
            device.Dissipated += device.Charge - device.Storage;
            device.Charge = device.Storage;
        }
        device.Revision++;
        StopWork(ref device);
        item.Set(device);
    }

    /// <summary>死亡分配库存前释放插口，避免被占用的随行实物跳过遗物分配。</summary>
    internal static void ReleaseOnDeath(ActorExtend owner)
    {
        foreach (var item in owner.GetItems().Where(part => part.HasComponent<InscribedDevice>()).ToArray())
        {
            Recall(item);
            Unlink(item);
        }
    }

    /// <summary>先完成库存和物品引用的恢复，再检查两端身份，缺失的宿主不能继续占用物品。</summary>
    internal static void RestoreAttachments()
    {
        foreach (var part in ModClass.I.W.Query<DeviceAttachment>().Entities.ToEntityList())
        {
            var link = part.GetComponent<DeviceAttachment>();
            if (link.Host.IsNull || !link.Host.TryGetComponent(out InscribedDevice parent) || parent.Fittings == null ||
                parent.Fittings[link.Slot] != part || NodeOf((DeviceSlot)link.Slot) >= parent.Nodes.Length ||
                !(parent.Autonomous && !part.GetIncomingLinks<InventoryRelation>().Entities.Any()) &&
                !part.GetIncomingLinks<InventoryRelation>().Entities.Any(inventory =>
                    link.Host.GetIncomingLinks<InventoryRelation>().Entities.Contains(inventory)))
                Unlink(part);
        }
        foreach (var item in ModClass.I.W.Query<InscribedDevice>().Entities.ToEntityList())
        {
            ref var host = ref item.GetComponent<InscribedDevice>();
            if (host.Autonomous && host.Mobile && Carrier(item, host.Carrier) is { } body)
                body.GetExtend().MarkCultiwayStatsDirty();
            if (host.Fittings == null) continue;
            for (int i = 0; i < host.Fittings.Length; i++)
            {
                var part = host.Fittings[i];
                if (!part.IsNull && (!part.TryGetComponent(out DeviceAttachment link) || link.Host != item || link.Slot != i))
                    host.Fittings[i] = default;
            }
            if (!Supports(host, host.Work)) StopWork(ref host);
        }
    }

    /// <summary>共享真实设备原点，挂架高度只作用于器身展示。失联时停用。</summary>
    internal static bool TrySeat(Actor owner, Entity artifact, out Vector3 point)
    {
        point = default;
        if (owner == null || artifact.IsNull || !artifact.TryGetComponent(out DeviceAttachment link) ||
            link.Tool != DeviceTool.Relic || link.Host.IsNull || !link.Host.TryGetComponent(out InscribedDevice device) ||
            device.Owner != owner.id || device.OpensAt > Core.Performance.SimulationTime.Now || device.Fittings == null || device.Fittings[link.Slot] != artifact || device.Broken(0)) return false;
        Actor body = device.Mobile ? Carrier(link.Host, device.Carrier) : owner;
        if (body == null || !body.isAlive()) return false;
        point = device.Mount(0, device.Mobile ? body.current_position : null).World;
        return true;
    }

    /// <summary>仅允许设备在本次同步受理期间使用已装器物，后续活动由原法宝生命周期驱动。</summary>
    internal static Entity Ordering { get; private set; }

    internal static bool CommandRelic(ActorExtend owner, Entity item, Actor target)
    {
        if (!Ordering.IsNull || !Usable(owner, item) || pending.ContainsKey(item) ||
            !item.TryGetComponent(out InscribedDevice device) || device.Work != DeviceWork.Cast ||
            Tool(device, DeviceSlot.Rack) != DeviceTool.Relic || Network(device) == 0) return false;
        var relic = device.Fittings[(int)DeviceSlot.Rack];
        if (!TrySeat(owner.Base, relic, out var origin) || Busy(relic) || !owner.IsArtifactEquipped(relic) ||
            !relic.TryGetComponent(out ArtifactAbilitySet abilities) || !relic.HasComponent<ArtifactAbilityRuntime>()) return false;
        Ordering = relic;
        try
        {
            foreach (var entry in abilities.abilities)
            {
                var asset = Libraries.Manager.ArtifactAbilityLibrary.get(entry.ability_id);
                if (asset?.active_use == null || asset.use_profile.offensive <= 0 || target == null || !target.isAlive()) continue;
                var handle = new ActiveAbilityHandle(ArtifactActiveAbilityProvider.ProviderId, relic, entry.instance_id);
                var aim = asset.active_use.target_mode == ActiveAbilityTargetMode.Self
                    ? new ActiveAbilityTarget(owner.Base, origin)
                    : new ActiveAbilityTarget(asset.active_use.target_mode == ActiveAbilityTargetMode.Point ? null : target, target.current_position);
                if (ActiveAbilityService.TryUse(owner, handle, aim, ActiveAbilityUseOrigin.Autonomous)) return true;
            }
            return false;
        }
        finally { Ordering = default; }
    }
}
