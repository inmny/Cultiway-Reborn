using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Artifacts.ActiveAbilities;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Visuals;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Performance;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>只存整数地格，存档不需要 Unity 向量的派生属性。</summary>
internal struct InscribedNode(int x, int y)
{
    public int x = x;
    public int y = y;
    public readonly Vector2Int Tile() => new(x, y);
}

/// <summary>原版移动实体与装配物双向核对，防止读档后误认同编号的人物。</summary>
internal struct DeviceCarrier : IComponent
{
    public Entity Source;
}

/// <summary>刻入阵基或傀儡核心的封存物。仍由原物件保存技能，只有一份可用余额。</summary>
internal struct InscribedDevice : IComponent
{
    /// <summary>当前位置与每段投入的部件。第一个位置是阵眼，其他位置是出口。</summary>
    public InscribedNode[] Nodes;
    public int Deployment;
    public MaterialLot[] Parts;
    /// <summary>部署时的授权人和移动载体的原版人物编号。</summary>
    public long Owner, Carrier;
    /// <summary>首次装配决定是否是移动形体。回收后保留该选择。</summary>
    public bool Mobile;
    /// <summary>预付与实际吸收的余额，只在确认出手时扣除。</summary>
    public float Charge, Cost;
    public string Material;
    /// <summary>供绘制查询的最近一次通路。重新进入世界时重新求值。</summary>
    [Newtonsoft.Json.JsonIgnore] public int Connected;
    [Newtonsoft.Json.JsonIgnore] public int[] Parents;
    public double NextAt;
    public int Released;
    /// <summary>原形实际受损后，下一次展开恢复原先的生命比例。</summary>
    public float Health;
}

/// <summary>阵法和随行傀儡共享刻印、供能、索敌与投送。原术负责轨迹、碰撞和接续。</summary>
internal static class InscribedDevices
{
    internal const int MaxNodes = 8;
    private const int Reach = 9;
    private static readonly Dictionary<Entity, WorldSpellCast> pending = new();
    internal static readonly List<Entity> Active = new();

    /// <summary>从原物品取出完整术式，只接受能独立投送且无需自身动作的战斗法体。</summary>
    internal static BasicSpellDefinition Spell(Entity item)
    {
        if (!item.IsAvailable() || item.Tags.Has<TagPendingConsumable>()) return null;
        BasicSpellDefinition spell;
        if (item.TryGetComponent(out Talisman seal)) spell = ConsumableSpellSnapshot.Recipe(seal.SkillContainer, false);
        else if (item.TryGetComponent(out MagicScroll scroll)) spell = ConsumableSpellSnapshot.Recipe(scroll.SkillContainer, true);
        else return null;
        if (spell == null || spell.Cost <= 0 || spell.Range <= 0 || spell.PayOnEffect ||
            spell.TargetMode == ActiveAbilityTargetMode.Self || spell.Role is not (BasicSpellRole.Attack or BasicSpellRole.Control)) return null;
        var recipe = SpellV4Catalog.RecipeFor(spell.Id);
        return recipe != null && (recipe.Source != null || SpellV4Catalog.DeliveryFor(spell, recipe) != SpellDelivery.None)
            ? spell : null;
    }

    /// <summary>选用导灵足够的矿质部件，按实际投入排序，优先使用较低品阶。</summary>
    internal static Entity Stock(ActorExtend owner) => owner.GetItems().Where(item =>
        item.TryGetComponent(out MaterialLot lot) && lot.Form == "Tempered" && lot.Conduction >= .5f &&
        lot.Units >= 20 && MaterialWorkshop.Available(item)).OrderBy(item => (int)item.GetComponent<ItemLevel>()).FirstOrDefault();

    /// <summary>登记阵眼、追加阵旗或展开随行载体。失败时不消耗部件。</summary>
    internal static bool Place(ActorExtend owner, Entity item, Entity stock, bool mobile)
    {
        var actor = owner.Base;
        if (!Usable(owner, item) || !GroundCoverageV4.OpenGround(actor.current_tile) || Spell(item) is not { } spell) return false;
        var pos = new InscribedNode(actor.current_tile.x, actor.current_tile.y);
        bool exists = item.TryGetComponent(out InscribedDevice device);
        if (exists && device.Mobile != mobile) return false;
        bool extending = exists && device.Owner != 0;
        if (extending && (mobile || device.Owner != actor.id || device.Nodes.Length >= MaxNodes ||
            device.Nodes.Contains(pos) || !device.Nodes.Any(p => Linked(p, pos)))) return false;
        bool consume = !exists || extending;
        if (consume && (stock.IsNull || Stock(owner) != stock)) return false;
        if (!exists)
            device = new InscribedDevice { Parts = [], Nodes = [], Mobile = mobile, Health = 1, Charge = spell.Cost };
        if (consume) device.Parts = device.Parts.Append(stock.GetComponent<MaterialLot>()).ToArray();
        if (mobile)
        {
            if (device.Health <= 0) return false;
            Actor servant = World.world.units.spawnNewUnit(Actors.GhostFire.id, actor.current_tile, pSpawnHeight: 0);
            if (servant == null) return false;
            servant.GetExtend().AddComponent(new DeviceCarrier { Source = item });
            servant.joinKingdom(actor.kingdom);
            servant.setName("Cultiway.Inspect.Sentinel".Localize());
            servant.data.health = Mathf.Max(1, Mathf.RoundToInt(servant.getMaxHealth() * device.Health));
            device.Carrier = servant.id;
        }
        if (extending) device.Nodes = device.Nodes.Append(pos).ToArray();
        else if (device.Nodes.Length > 0)
        {
            var delta = pos.Tile() - device.Nodes[0].Tile();
            device.Nodes = device.Nodes.Select(p => new InscribedNode(p.x + delta.x, p.y + delta.y)).ToArray();
            if (!mobile && device.Nodes.Any(p => !GroundCoverageV4.OpenGround(GroundCoverageV4.At(Center(p))))) return false;
        }
        else device.Nodes = [pos];
        device.Cost = spell.Cost;
        device.Material = SpellV4Catalog.RecipeFor(spell.Id).Material;
        device.Parents = new int[device.Nodes.Length];
        device.Connected = Connected(device.Nodes, device.Parents);
        if (!extending) device.Deployment++;
        device.Owner = actor.id;
        device.NextAt = Math.Max(device.NextAt, SimulationTime.Now + .5);
        item.AddComponent(device);
        if (consume) stock.DeleteEntity();
        return true;
    }

    /// <summary>使用者离开主世界或转手时停止驱动。</summary>
    private static bool Usable(ActorExtend owner, Entity item) => owner?.Base != null && !owner.Base.isRekt() &&
        owner.Base.isAlive() && ModClass.I.SubWorldManager?.TryGetVisitor(owner.Base.id, out _, out _) != true &&
        item.IsAvailable() && owner.GetItems().Contains(item);

    private static Actor Carrier(Entity item, long id)
    {
        var body = id > 0 ? World.world.units.get(id) : null;
        return body != null && !body.isRekt() && body.GetExtend().TryGetComponent(out DeviceCarrier link) &&
            link.Source == item ? body : null;
    }

    /// <summary>先切断控制，再回收本次部署的躯体。已离身的法体继续使用原施放结果。</summary>
    internal static void Recall(Entity item)
    {
        if (item.IsNull || !item.TryGetComponent(out InscribedDevice device) || device.Owner == 0) return;
        var body = Carrier(item, device.Carrier);
        if (device.Mobile) device.Health = body != null && body.isAlive() ? body.getHealthRatio() : 0;
        device.Carrier = device.Owner = 0;
        pending.Remove(item);
        item.Set(device);
        if (body != null && !body.isRekt() && body.isAlive()) body.dieAndDestroy(AttackType.None);
    }

    /// <summary>回收件使用新的淬坯修换破损核心。</summary>
    internal static bool Repair(ActorExtend owner, Entity item, Entity stock)
    {
        if (!Usable(owner, item) || !item.TryGetComponent(out InscribedDevice device) || !device.Mobile ||
            device.Owner != 0 || device.Health >= 1 || stock.IsNull || Stock(owner) != stock) return false;
        device.Health = 1;
        device.Parts = [stock.GetComponent<MaterialLot>()];
        item.Set(device);
        stock.DeleteEntity();
        return true;
    }

    internal static Vector2 Center(InscribedNode point) => new(point.x + .5f, point.y + .5f);

    /// <summary>连接按地面线路穿越规则检查，墙与断地同时阻断供能。</summary>
    private static bool Linked(InscribedNode a, InscribedNode b) => (a.Tile() - b.Tile()).sqrMagnitude <= Reach * Reach &&
        GroundCoverageV4.Clear(null, Center(a), Center(b));

    /// <summary>从阵眼扩展可达集合，同一旗经多路接通也只取一次能量。</summary>
    internal static int Connected(InscribedNode[] nodes, int[] parents = null)
    {
        if (nodes.Length == 0 || !GroundCoverageV4.OpenGround(GroundCoverageV4.At(Center(nodes[0])))) return 0;
        int active = 1, visited = 0;
        while (visited != active)
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                int flag = 1 << i;
                if ((active & flag) == 0 || (visited & flag) != 0) continue;
                visited |= flag;
                for (int j = 1; j < nodes.Length; j++)
                {
                    if ((active & (1 << j)) != 0 || !Linked(nodes[i], nodes[j])) continue;
                    active |= 1 << j;
                    if (parents != null) parents[j] = i;
                }
            }
        }
        return active;
    }

    /// <summary>在查询迭代之外处理实体变化，按世界时间低频检查当前部署。</summary>
    internal static void Tick(Entity item, double now)
    {
        if (item.IsNull || !item.TryGetComponent(out InscribedDevice device) || device.Owner <= 0 || device.NextAt > now) return;
        Actor actor = World.world.units.get(device.Owner);
        var body = device.Mobile ? Carrier(item, device.Carrier) : actor;
        if (actor == null || actor.isRekt() || !Usable(actor.GetExtend(), item) || body == null || body.isRekt() ||
            !body.isAlive() || body.current_tile == null || Spell(item) is not { } spell)
        {
            Recall(item);
            return;
        }
        if (pending.ContainsKey(item)) return;
        if (device.Mobile)
        {
            if (body.kingdom != actor.kingdom) body.joinKingdom(actor.kingdom);
            if ((body.current_position - actor.current_position).sqrMagnitude > 64) body.goTo(actor.current_tile);
            device.Nodes[0] = new InscribedNode(body.current_tile.x, body.current_tile.y);
        }
        device.Parents ??= new int[device.Nodes.Length];
        int mask = device.Connected = Connected(device.Nodes, device.Parents);
        device.NextAt = now + .75;
        Vector2 source = default;
        int outletIndex = -1;
        Actor target = null;
        float best = Mathf.Min(spell.Range, 16f);
        best *= best;
        for (int i = 0; i < device.Nodes.Length; i++)
        {
            if ((mask & (1 << i)) == 0) continue;
            var p = device.Nodes[i];
            Vector2 point = device.Mobile ? body.current_position : Center(p);
            if (device.Charge < spell.Cost)
            {
                var demand = Mathf.Min(spell.Cost - device.Charge, device.Parts[i].Conduction * device.Parts[i].Units * .05f);
                device.Charge += WorldWakanService.WithdrawClean(WorldWakanService.GetTileId(p.x, p.y), demand);
            }
            foreach (var candidate in Finder.getUnitsFromChunk(GroundCoverageV4.At(point), 1, Mathf.Sqrt(best)))
            {
                if (candidate == actor || candidate == body || !candidate.isAlive() ||
                    ModClass.I.SubWorldManager?.TryGetVisitor(candidate.id, out _, out _) == true) continue;
                float distance = (candidate.current_position - point).sqrMagnitude;
                if (distance >= best || !SkillTargetRelationResolver.IsHostile(actor, candidate) ||
                    spell.TargetMode != ActiveAbilityTargetMode.Point && !spell.CanPrepareTarget(actor, candidate)) continue;
                if (spell.AimRule?.Invoke(actor, Order(candidate)) == false) continue;
                outletIndex = i;
                best = distance;
                source = point;
                target = candidate;
            }
        }
        item.Set(device);
        if (target == null || device.Charge < spell.Cost || !Cultiway.Const.GeneralSettings.EnableSkillSystems) return;
        if (spell.Ready?.Invoke(actor) == false) return;
        ActiveAbilityTarget Order(Actor victim) => new(spell.TargetMode == ActiveAbilityTargetMode.Point ? null : victim,
            victim.current_position, runtimeData: new SkillCastRuntimeData { EffectScale = MaterialWorkshop.InscriptionScale(item) });
        var order = Order(target);
        var recipe = SpellV4Catalog.RecipeFor(spell.Id);
        bool CanRelease() => !item.IsNull && item.TryGetComponent(out InscribedDevice current) && current.Owner == actor.id &&
            current.Deployment == device.Deployment && current.Carrier == device.Carrier && current.Charge >= spell.Cost &&
            Usable(actor.GetExtend(), item) && !body.isRekt() && body.isAlive() &&
            (device.Mobile || (Connected(current.Nodes) & (1 << outletIndex)) != 0);
        var shot = WorldSpellCast.Project(spell.Id, recipe, actor, source, order, spell.Id, CanRelease,
            () => device.Mobile ? body.current_position : source, range: spell.Range, allowDistant: true);
        if (shot == null) return;
        pending[item] = shot;
        shot.OnReleased = () =>
        {
            if (item.IsNull || !item.TryGetComponent(out InscribedDevice current)) return;
            current.Charge = Mathf.Max(0, current.Charge - spell.Cost);
            current.Released++;
            current.NextAt = SimulationTime.Now + 1.5;
            item.Set(current);
        };
        shot.OnEnded += () =>
        {
            if (pending.TryGetValue(item, out var active) && active == shot) pending.Remove(item);
        };
    }

    /// <summary>清除仅属于本次地图的待发引用。</summary>
    internal static void Clear()
    {
        pending.Clear();
        Active.Clear();
    }
}
