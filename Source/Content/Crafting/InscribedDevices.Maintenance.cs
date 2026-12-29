using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Core.Components;
using Cultiway.Core.Performance;
using Cultiway.Utils;
using Cultiway.Content.Components;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Sects;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Crafting;

internal static partial class InscribedDevices
{
    /// <summary>收阵后退回原符和失去结构的边料。零件越破损，回收量越少，原件批号只作为来源。</summary>
    internal static bool Dismantle(ActorExtend owner, Entity item)
    {
        if (!Usable(owner, item) || !item.TryGetComponent(out InscribedDevice device) || device.Owner != 0 ||
            pending.ContainsKey(item)) return false;
        var scrap = new List<Entity>(device.Parts.Length);
        item.AddTag<TagOccupied>();
        try
        {
            for (int i = 0; i < device.Parts.Length; i++)
            {
                var lot = device.Parts[i];
                int wear = device.Wear?[i] ?? 0;
                int recovered = lot.Units * (2 * Endurance - wear) / (3 * Endurance);
                if (recovered <= 0) continue;
                lot.Parent = lot.Batch;
                lot.Batch = Guid.NewGuid().ToString("N");
                lot.Loss = lot.Units - recovered;
                lot.Units = recovered;
                lot.Form = "Scrap";
                lot.Structure = MaterialStructure.Mineral;
                var piece = SpecialItemUtils.StartBuild(ItemShapes.Stone, SimulationTime.Now, owner.Base.getName(), 1e6f)
                    .AddTag<TagIngredient>().AddComponent(lot).AddComponent(ItemLevel.FromValue(1))
                    .AddComponent(new EntityName("Cultiway.Inspect.Material.Scrap".Localize())).Build();
                scrap.Add(piece);
                owner.AddSpecialItem(piece);
            }
            Unlink(item);
            item.RemoveComponent<InscribedDevice>();
            if(item.HasComponent<Heirloom>()) item.RemoveComponent<Heirloom>();
            return true;
        }
        catch
        {
            foreach (var piece in scrap) if (!piece.IsNull) piece.DeleteEntity();
            throw;
        }
        finally
        {
            if (!item.IsNull) item.RemoveTag<TagOccupied>();
        }
    }

    /// <summary>领料授权仅对本次部署有效。停止维护时归还载体实际持有的那份货物。</summary>
    internal static bool Assign(ActorExtend owner, Entity item, bool maintain, bool treasury)
    {
        if (!Usable(owner, item) || !item.TryGetComponent(out InscribedDevice device) || !device.Mobile ||
            device.Owner != owner.Base.id || maintain && !Supports(device, DeviceWork.Repair) || Carrier(item, device.Carrier) is not { } body) return false;
        if (!maintain || device.Work != DeviceWork.Repair) ReturnCargo(ref device, owner.Base, body);
        device.Work = maintain ? DeviceWork.Repair : DeviceWork.Cast;
        device.Maintain = maintain;
        device.UseTreasury = maintain && treasury;
        item.Set(device);
        return true;
    }

    private static Entity Cargo(Actor body, string batch) => body == null || body.isRekt() || batch == null ? default :
        body.GetExtend().GetItems().FirstOrDefault(item => item.TryGetComponent(out MaterialLot lot) && lot.Batch == batch);

    private static void ReturnCargo(ref InscribedDevice device, Actor actor, Actor body)
    {
        var cargo = Cargo(body, device.Cargo);
        if (!cargo.IsNull && actor != null && !actor.isRekt() && actor.isAlive()) actor.GetExtend().AddSpecialItem(cargo);
        device.Cargo = device.Destination = null;
    }

    private static void Replace(Entity item, ref InscribedDevice device, int index, Entity stock)
    {
        if (index > 0 && device.Fittings != null)
        {
            int socket = (int)FlagSlot(index, false);
            Release(item, device.Fittings[socket]);
            device.Fittings[socket] = default;
        }
        device.Revision++;
        device.Parts[index] = stock.GetComponent<MaterialLot>();
        device.Wear ??= new int[device.Nodes.Length];
        device.Wear[index] = 0;
        device.Repairs++;
        if (device.Mobile) device.Health = 1;
        device.Parents ??= new int[device.Nodes.Length];
        device.Connected = Network(device);
        item.Set(device);
        stock.DeleteEntity();
        if (World.world.units.get(device.Owner) is {} maintainer)
            HistoryFacts.Item(maintainer, item, "Repair");
    }

    /// <summary>只选能独立完成整道工序的材料，原矿和熔坯先按实际向上取整的损耗验算。</summary>
    internal static bool Suitable(Entity item)
    {
        if (!item.TryGetComponent(out MaterialLot lot) || string.IsNullOrEmpty(lot.Batch) || !lot.Conductive ||
            !MaterialWorkshop.Available(item) || Autonomy.SupplyOrders.Reserved(item)) return false;
        if (lot.Form == "Tempered") return true;
        if (!lot.Supports(MaterialStructure.Mineral)) return false;
        int units = lot.Form switch
        {
            "Whole" or "Cut" => lot.Units * 88 / 100,
            "Ingot" => lot.Units,
            _ => 0
        };
        return units * 95 / 100 >= 20;
    }

    internal static Entity PrepareSupply(ActorExtend owner, bool treasury)
    {
        var stock = Stock(owner);
        if (stock.IsNull) stock = owner.GetItems().Where(Suitable).OrderBy(item =>
            item.GetComponent<MaterialLot>().Supports(MaterialStructure.CrystalLattice)).ThenByDescending(item =>
            item.GetComponent<MaterialLot>().Form == "Ingot").ThenBy(item => (int)item.GetComponent<ItemLevel>()).FirstOrDefault();
        if (stock.IsNull && treasury && owner.sect is { } sect && !sect.isRekt())
        {
            stock = sect.Treasures.GetStoredItems().Where(item => Suitable(item) &&
                    ModClass.L.SpecialItemCategoryLibrary.Resolve(item)?.withdrawalMode == SpecialItemWithdrawalMode.Transfer &&
                    SectTreasurePolicy.CanClaim(owner.Base, item))
                .OrderBy(item => SectTreasurePolicy.GetClaimCost(owner.Base, item)).FirstOrDefault();
            if (stock.IsNull || !SectTreasureService.TryClaim(owner.Base, stock)) return default;
        }
        if (stock.IsNull) return default;
        var form = stock.GetComponent<MaterialLot>().Form;
        if (form == "Tempered") return stock;
        if (form != "Ingot")
        {
            if (!MaterialWorkshop.TryProcess(owner.Base, stock, "Ingot", out var ingot)) return default;
            stock = ingot;
        }
        return MaterialWorkshop.TryProcess(owner.Base, stock, "Tempered", out var output) ? output : default;
    }

    /// <summary>故障部件的批号就是工单标识。已修好、收阵、换主或失货时不再提交旧工单。</summary>
    private static bool Service(ref InscribedDevice worker, Actor actor, Actor body)
    {
        var owner = actor.GetExtend();
        foreach (var item in owner.GetItems())
        {
            if (!item.TryGetComponent(out InscribedDevice array) || array.Mobile || array.Owner != actor.id) continue;
            int index = array.DamageIndex;
            if (index < 0) continue;
            string target = array.Parts[index].Batch;
            if (worker.Destination != null && worker.Destination != target) continue;
            if (worker.Destination == null)
            {
                if (Active.Any(other => other.TryGetComponent(out InscribedDevice job) && job.Destination == target)) continue;
                if ((body.current_position - actor.current_position).sqrMagnitude > 4)
                {
                    body.goTo(actor.current_tile);
                    return true;
                }
                var stock = PrepareSupply(owner, worker.UseTreasury);
                if (stock.IsNull) return false;
                body.GetExtend().AddSpecialItem(stock);
                worker.Cargo = stock.GetComponent<MaterialLot>().Batch;
                worker.Destination = target;
                return true;
            }
            var cargo = Cargo(body, worker.Cargo);
            if (cargo.IsNull || !Suitable(cargo)) break;
            var point = Center(array.Nodes[index]);
            var tile = GroundCoverageV4.At(point);
            if (!GroundCoverageV4.OpenGround(tile)) break;
            if ((body.current_position - point).sqrMagnitude > 4)
            {
                body.goTo(tile);
                return true;
            }
            Replace(item, ref array, index, cargo);
            worker.Cargo = worker.Destination = null;
            return true;
        }
        if (worker.Destination != null) ReturnCargo(ref worker, actor, body);
        return false;
    }
}
