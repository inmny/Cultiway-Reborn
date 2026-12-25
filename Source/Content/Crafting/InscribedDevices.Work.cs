using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Combat;
using Cultiway.Core.Performance;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>供能与磨损由设备统一管理。投送类仍调用封存的原术，生产类向实际工作对象提交一次操作。</summary>
internal enum DeviceWork
{
    Cast, Gather, Purify, Grow, Aid, Ward, Mist, Seal, Heat, Lightning, Cycle,
    Mine, Tend, Brew, Haul, Repair
}

internal static partial class InscribedDevices
{
    /// <summary>根据实体与所刻术式提供可切换的阵务。守山和修补沿用原先的两个入口。</summary>
    internal static IEnumerable<DeviceWork> Jobs(InscribedDevice device, BasicSpellDefinition spell)
    {
        yield return DeviceWork.Cast;
        if (device.Mobile)
        {
            for (var job = DeviceWork.Mine; job <= DeviceWork.Repair; job++)
                if (Supports(device, job)) yield return job;
            yield break;
        }
        yield return DeviceWork.Gather;
        foreach (var work in WorkSpells.All.Keys) yield return work;
        yield return DeviceWork.Ward;
        var recipe = SpellV4Catalog.RecipeFor(spell.Id);
        if (recipe?.Material == SpellV4Decorations.Lightning &&
            SpellMaterialEffects.ConductionFor(recipe) != null)
            yield return DeviceWork.Lightning;
        if (device.Nodes.Length > 1) yield return DeviceWork.Cycle;
    }

    /// <summary>换派前交还当前批次，已经离身的法术继续按原预算运行。</summary>
    internal static bool SelectWork(ActorExtend owner, Entity item, DeviceWork job)
    {
        if (!Usable(owner, item) || pending.ContainsKey(item) || !item.TryGetComponent(out InscribedDevice device) ||
            device.Owner != owner.Base.id || Spell(item) is not { } spell || !Jobs(device, spell).Contains(job)) return false;
        if (device.Mobile)
        {
            var body = Carrier(item, device.Carrier);
            if (body == null) return false;
            ReturnCargo(ref device, owner.Base, body);
        }
        if (device.Pattern != null)
        {
            // 撤图时阵盘保留可容纳的部分，多出的净灵回到阵眼地格；放不下则暂缓撤图。
            float excess = device.Charge - device.Cost * (device.Capacity / device.Storage);
            if (excess > 0)
            {
                var origin = device.Nodes[0];
                int cell = WorldWakanService.GetTileId(origin.x, origin.y);
                if (WorldWakanService.MaximumValue - WorldWakanService.GetClean(cell) < excess) return false;
                SpiritFlow.Deposit(cell, excess);
                device.Charge -= excess;
            }
        }
        device.OpeningAt = device.OpensAt = 0;
        device.ResetFormation();
        device.CounterId = 0;
        device.Pattern = null;
        device.Field = null;
        device.Colors = null;
        device.Marks = null;
        device.CastMaterial = null;
        device.RelayPoint = null;
        device.AbortWave();
        device.Revision++;
        device.Work = job;
        device.SiteCursor = 0;
        device.Maintain = job == DeviceWork.Repair;
        device.UseTreasury = false;
        item.Set(device);
        return true;
    }

    /// <summary>确认实际完成的一次工作。光流、磨损和支出共享同一出口。</summary>
    private static void Commit(ref InscribedDevice device, int outlet, float cost, double now)
    {
        device.Contact = null;
        device.LastRelease = now;
        device.Outlet = outlet;
        device.Turn = outlet;
        if (device.Pattern?.Order == ArrayOrder.Alternate)
        {
            if (outlet == device.Nodes.Length - 1) device.Backward = true;
            if (outlet == 1) device.Backward = false;
        }
        device.ReleasePath = device.Route(outlet);
        device.Wear[outlet]++;
        if (outlet > 0 && cost > 0)
        {
            device.FabricWear ??= new int[device.Nodes.Length];
            device.FabricWear[outlet]++;
        }
        if (outlet > 0 && device.Fittings != null)
        {
            var rod = device.Fittings[(int)FlagSlot(outlet, false)];
            var silk = device.Fittings[(int)FlagSlot(outlet, true)];
            if (!rod.IsNull) rod.GetComponent<MaterialLot>().FittingWear = device.Wear[outlet];
            if (!silk.IsNull) silk.GetComponent<MaterialLot>().FittingWear = device.FabricWear?[outlet] ?? 0;
        }
        if (device.Broken(outlet) || device.Torn(outlet)) RefreshNetwork(ref device);
        device.Spent += cost;
        device.Charge = Mathf.Max(0, device.Charge - cost);
        device.Released++;
        device.NextAt = now + 1.5;
    }

    /// <summary>地块术按出口逐段探查。每次最多检查十二格，交给原术判断此格是否确实可用。</summary>
    private static bool FindWorkSite(Actor owner, BasicSpellDefinition spell, Vector2 origin, ref int cursor, out Vector2 aim)
    {
        int radius = Mathf.Clamp(Mathf.FloorToInt(spell.Range), 1, 9);
        int width = radius * 2 + 1;
        for (int i = 0; i < 12; i++)
        {
            cursor = (cursor + 1) % (width * width);
            aim = origin + new Vector2(cursor % width - radius, cursor / width - radius);
            if ((aim - origin).sqrMagnitude > radius * radius || GroundCoverageV4.At(aim) == null) continue;
            if (spell.AimRule(owner, new ActiveAbilityTarget(null, aim))) return true;
        }
        aim = default;
        return false;
    }

    /// <summary>聚灵阵与驻点都按可达父链输送地块盈余，每一跳扣除实际损耗。</summary>
    internal static float Relay(int source, int sink, float limit, int[] parents, int index, out float loss)
    {
        float efficiency = 1;
        for (int at = index; at > 0; at = parents[at]) efficiency *= .9f;
        return SpiritFlow.Transfer(source, sink, index > 0 ? limit : 0, efficiency, out loss);
    }

    /// <summary>聚灵只从支路抽取盈余。阵心存不下的份量仍在原地。</summary>
    private static void Gather(ref InscribedDevice device, double now)
    {
        var root = device.Nodes[0];
        int sink = WorldWakanService.GetTileId(root.x, root.y);
        bool parallel = device.Pattern?.Parallel == true;
        int layers = device.Pattern?.Layers ?? 0;
        var cursor = device;
        if (device.Work != DeviceWork.Gather)
        {
            cursor.Work = DeviceWork.Gather;
            cursor.Turn = device.PoolTurn;
            cursor.Backward = device.PoolBackward;
        }
        for (int step = 0; step < device.Nodes.Length; step++)
        {
            int i = device.Pattern == null || parallel ? step : NextOutlet(cursor, step);
            if (parallel && (device.Field.Sources & 1 << i) == 0) continue;
            if (i <= 0 || (device.Connected & (1 << i)) == 0) continue;
            var node = device.Nodes[i];
            int source = WorldWakanService.GetTileId(node.x, node.y);
            // 同一支路从阵心向外逐层分配，内层较浓。每笔走实际扣取与损耗。
            float limit = device.Conductor(i).Conduction;
            float efficiency = Efficiency(device, i);
            float delivered = SpiritFlow.Transfer(source, sink, limit * (layers + 1), efficiency, out float loss);
            for (int r = 1; r <= layers; r++)
            {
                var delta = Vector2Int.RoundToInt((device.Field.Points[i] - device.Field.Points[0]).normalized * r);
                int inner = WorldWakanService.GetTileId(root.x + delta.x, root.y + delta.y);
                if (inner < 0 || !InDomain(device, Center(root) + (Vector2)delta)) continue;
                delivered += SpiritFlow.Transfer(source, inner, limit * (layers + 1 - r), efficiency, out float wasted);
                loss += wasted;
            }
            if (delivered <= 0) continue;
            device.Dissipated += loss;
            device.Delivered += delivered;
            if (device.LastSupply != now) device.SupplyPath = 0;
            device.SupplyPath |= device.Route(i);
            device.LastSupply = now;
            if (device.Work == DeviceWork.Gather)
            {
                Commit(ref device, i, 0, now);
                device.ReleasePath = 0;
            }
            else AssistBranch(ref device, i, 0, now);
            if (!parallel) return;
        }
    }

    /// <summary>阵基只操作沿地面可达的局部对象，一次心跳至多提交一件工作。</summary>
    private static void Operate(ref InscribedDevice device, Actor owner, double now)
    {
        if (device.Charge < 1 || !WorkSpells.All.TryGetValue(device.Work, out var operation)) return;
        bool filtered = device.Work == DeviceWork.Purify;
        for (int step = 1; step <= device.Nodes.Length; step++)
        {
            int i = device.Pattern == null || device.Pattern.Order == ArrayOrder.Nearest
                ? (device.Outlet + step) % device.Nodes.Length : NextOutlet(device, step - 1);
            if (i < 0) continue;
            if ((device.Connected & (1 << i)) == 0 || !device.Emits(i)) continue;
            var p = Center(device.Nodes[i]);
            var snapshot = device;
            if (!operation.Locate(owner, device.Side, p, 4, out var unit, candidate => Accepts(snapshot, candidate))) continue;
            if (filtered && !LoadFilter(ref device, owner)) return;
            var result = operation.Commit(owner, unit, p, filtered ? device.Filter : float.MaxValue);
            if (result.Amount <= 0) continue;
            if (filtered) device.Filter -= result.Amount;
            Commit(ref device, i, 1, now);
            device.CastMaterial = operation.Material;
            SpellInsights.Observe(owner, operation.Id);
            Signal(device, result.Kind, result.Point, operation.Target == FieldOperation.Recipient.Enemy ? result.Target : 0,
                now, operation.Id);
            return;
        }
    }

    /// <summary>滤料是器物的耗材。无主阵只能使用留在阵内的余量。</summary>
    private static bool LoadFilter(ref InscribedDevice device, Actor owner)
    {
        if (device.Filter > 0) return true;
        if (owner == null) return false;
        var stock = owner.GetExtend().GetItems().FirstOrDefault(candidate =>
            candidate.TryGetComponent(out MaterialLot lot) && lot.Supports(MaterialStructure.Absorbent) &&
            MaterialWorkshop.Available(candidate));
        if (stock.IsNull) return false;
        device.Filter = stock.GetComponent<MaterialLot>().Units * .25f;
        stock.DeleteEntity();
        return true;
    }

    /// <summary>只有启用护山的阵网参与受击查询。挡住伤害后才消耗阵力，断路与换主即时失效。</summary>
    internal static readonly List<Entity> Wards = new();

    internal static void Absorb(ActorExtend target, BaseSimObject attacker, ElementComposition element,
        AttackType attackType, ref float damage)
    {
        if (damage <= 0 || Wards.Count == 0 || !Cultiway.Const.GeneralSettings.EnableSkillSystems) return;
        double now = SimulationTime.Now;
        var self = target.Base;
        if (ModClass.I.SubWorldManager?.TryGetVisitor(self.id, out _, out _) == true) return;
        foreach (var item in Wards)
        {
            if (item.IsNull || !item.TryGetComponent(out InscribedDevice device) || !device.Defends ||
                !device.Deployed || device.OpensAt > now || device.Charge < .01f || now < device.NextBlock || device.Parents == null) continue;
            // 先排除远处受击，再检查本次阵路。默认范围仍是每个节点周围四格。
            bool local = device.Pattern == null || device.Pattern.Zone == ArrayZone.Reach;
            float radius = local ? 4.01f : (device.Field?.Extent ?? device.Pattern.Radius) + 4f;
            bool nearby = false;
            for (int i = 0; i < device.Nodes.Length; i++)
                if ((Center(device.Nodes[i]) - self.current_position).sqrMagnitude <= radius * radius)
                {
                    nearby = true;
                    break;
                }
            if (!nearby) continue;
            RefreshNetwork(ref device);
            if (!InDomain(device, self.current_position)) continue;
            int outlet = -1;
            float best = local ? 16.01f : radius * radius;
            for (int i = 0; i < device.Nodes.Length; i++)
            {
                if ((device.Connected & (1 << i)) == 0 || !device.Emits(i)) continue;
                Vector2 node = Center(device.Nodes[i]);
                float distance = (node - self.current_position).sqrMagnitude;
                if (distance >= best || !GroundCoverageV4.Clear(null, node, self.current_position)) continue;
                best = distance;
                outlet = i;
            }
            if (outlet < 0) continue;
            Actor owner = device.Controller;
            if (!Authorized(device, owner, item) ||
                !device.Friendly(self)) continue;
            bool shared = device.Pattern?.Parallel == true;
            if (shared) outlet = device.Field.Sector(self.current_position);
            float shield = shared ? Shelter(ref device, outlet, now, damage, false) : SpiritScreen.Strength(device.Charge);
            float absorbed = CombatDamageEffects.AbsorbDamage(ref damage, ref shield, target);
            if (absorbed <= 0) return;
            if (shared) Shelter(ref device, outlet, now, absorbed, true);
            else
            {
                AssistBranch(ref device, outlet, SpiritScreen.Expense(absorbed), now);
                device.NextBlock = now + .5;
            }
            if (attacker?.isActor() == true) RespondTo(ref device, attacker.a.id, now);
            SpellInsights.Observe(owner, FieldSpells.Screen);
            device.Contact = ShieldAbsorptionScope.ContactFor(target) ?? (Vector3)self.current_position;
            Signal(device, SpellEventKind.Intercepted, device.Contact.Value, attacker?.isActor() == true ? attacker.a.id : 0, now, FieldSpells.Screen);
            item.Set(device);
            return;
        }
    }

    /// <summary>采矿与栽培在工位寻找可达目标，采得的货物先由傀儡持有，交回后再开下一单。</summary>
    private static void RunWorker(ref InscribedDevice worker, Actor owner, Actor body, double now)
    {
        if (worker.Cargo != null)
        {
            if ((worker.Work is DeviceWork.Mine or DeviceWork.Tend) && now - worker.LastRelease < 5 &&
                HasCourier(owner.id)) return;
            if (Approach(body, owner.current_tile)) ReturnCargo(ref worker, owner, body);
            return;
        }
        if (worker.Charge < 1 || worker.Connected == 0)
        {
            if (!worker.Broken(0)) Approach(body, owner.current_tile);
            return;
        }
        bool worked = false;
        var home = owner.current_tile;
        var inventory = body.GetExtend();
        if (worker.Work == DeviceWork.Mine)
        {
            var rock = FindRock(home, ref worker.SiteCursor);
            if (rock == null || !Approach(body, rock.current_tile) || !MineralDeposits.CanMine(rock)) return;
            rock.extractResources(body);
            worked = rock.isOnRemove();
        }
        else if (worker.Work == DeviceWork.Tend)
        {
            var plant = Finder.getUnitsFromChunk(home, 1, 9).FirstOrDefault(unit => unit.asset == Actors.Plant &&
                unit.isAlive() && unit.current_tile.isSameIsland(home) && PlantHarvest.Ready(unit) && PlantHarvest.Kind(unit) != null);
            if (plant != null)
            {
                if (!Approach(body, plant.current_tile)) return;
                worked = PlantHarvest.Pick(body, plant);
            }
            else if (Approach(body, home))
            {
                var seed = owner.GetExtend().GetItems().FirstOrDefault(item => item.TryGetComponent(out MaterialLot lot) &&
                    PlantHarvest.CanSow(lot) && MaterialWorkshop.Available(item));
                if (!seed.IsNull) worked = PlantHarvest.Sow(owner, seed);
            }
        }
        else if (worker.Work == DeviceWork.Brew)
            worked = Approach(body, home) && WorkSpells.Assist(owner);
        else if (worker.Work == DeviceWork.Haul)
        {
            foreach (var other in Active)
            {
                if (other.IsNull || !other.TryGetComponent(out InscribedDevice source) || source.Owner != owner.id ||
                    source.Work is not (DeviceWork.Mine or DeviceWork.Tend) || source.Cargo == null) continue;
                var producer = Carrier(other, source.Carrier);
                if (producer == null || !Approach(body, producer.current_tile)) return;
                var shipment = Cargo(producer, source.Cargo);
                if (shipment.IsNull) continue;
                inventory.AddSpecialItem(shipment);
                source.Cargo = source.Destination = null;
                other.Set(source);
                worked = true;
                break;
            }
        }
        if (!worked) return;
        var goods = inventory.GetItems().FirstOrDefault(item => item.HasComponent<MaterialLot>());
        if (!goods.IsNull)
        {
            worker.Cargo = goods.GetComponent<MaterialLot>().Batch;
            worker.Destination = "owner/" + owner.id;
        }
        Commit(ref worker, 0, 1, now);
    }

    /// <summary>短暂等待空闲运力，超时自行送回。失货与撤单沿用批号检查。</summary>
    private static bool HasCourier(long owner)
    {
        foreach (var item in Active)
            if (!item.IsNull && item.TryGetComponent(out InscribedDevice other) && other.Owner == owner &&
                other.Work == DeviceWork.Haul && other.Cargo == null && !other.Broken(0)) return true;
        return false;
    }

    private static bool Approach(Actor body, WorldTile tile)
    {
        if ((body.current_position - new Vector2(tile.x + .5f, tile.y + .5f)).sqrMagnitude <= 4) return true;
        body.goTo(tile);
        return false;
    }

    private static readonly Vector2Int[] mineSites = (from dx in Enumerable.Range(-9, 19)
        from dy in Enumerable.Range(-9, 19)
        where dx * dx + dy * dy <= 81
        orderby dx * dx + dy * dy
        select new Vector2Int(dx, dy)).ToArray();

    /// <summary>无矿时每次只检查附近一小段，找到矿体后在抵达前持续复查同一格。</summary>
    private static Building FindRock(WorldTile home, ref int cursor)
    {
        cursor = Mathf.Clamp(cursor, 0, mineSites.Length - 1);
        for (int step = 0; step < 24; step++)
        {
            var delta = mineSites[cursor];
            var tile = World.world.GetTile(home.x + delta.x, home.y + delta.y);
            if (tile != null && MineralDeposits.CanMine(tile.building) && tile.isSameIsland(home)) return tile.building;
            cursor = (cursor + 1) % mineSites.Length;
        }
        return null;
    }
}
