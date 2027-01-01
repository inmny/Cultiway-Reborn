using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Artifacts.ActiveAbilities;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Const;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Visuals;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Performance;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>原地格保存资源归属，格心偏移保留精确落位。旧阵的两个偏移均为零。</summary>
internal struct InscribedNode(int x, int y)
{
    public int x = x;
    public int y = y;
    public float dx, dy;
    public readonly Vector2Int Tile() => new(x, y);
    /// <summary>格界取右上格，偏移始终在半格内。</summary>
    internal static InscribedNode At(Vector2 point)
    {
        int column = Mathf.FloorToInt(point.x), row = Mathf.FloorToInt(point.y);
        return new InscribedNode(column, row) { dx = point.x - column - .5f, dy = point.y - row - .5f };
    }

    /// <summary>整阵搬动只改所在格。</summary>
    internal readonly InscribedNode Shift(Vector2Int by) => new(x + by.x, y + by.y) { dx = dx, dy = dy };
}

/// <summary>原版移动实体与装配物双向核对，防止读档后误认同编号的人物。</summary>
internal struct DeviceCarrier : IComponent
{
    public Entity Source;
}

/// <summary>刻入阵基或傀儡核心的封存物。仍由原物件保存技能，只有一份可用余额。</summary>
internal partial struct InscribedDevice : IComponent
{
    /// <summary>当前位置与每段投入的部件。第一个位置是阵眼，其他位置是出口。</summary>
    public InscribedNode[] Nodes;
    public int Deployment;
    /// <summary>展开时钟随世界保存。旧存档没有时间窗，读回时直接使用已成的阵。</summary>
    public double OpeningAt, OpensAt;
    /// <summary>单独放置阵盘和接旗沿用原先的半秒准备，读档不补播。</summary>
    [Newtonsoft.Json.JsonIgnore] internal double PlacedAt;
    [Newtonsoft.Json.JsonIgnore] internal int PlacedNode;

    /// <summary>通过地形检查后启动布阵。施法、护面和取灵等到同一时刻才开放。</summary>
    internal void StartDeployment()
    {
        if (Pattern == null || Field == null) return;
        OpeningAt = SimulationTime.Now;
        OpensAt = OpeningAt + 2.8 + Math.Min(Field.Extent, ArrayPattern.MaxRadius) * .055;
        NextAt = Math.Max(NextAt, OpensAt);
    }

    /// <summary>返回当前世界时刻的展开比例；越过最终时刻后不再回放。</summary>
    internal readonly float Unfold(double now) => OpensAt <= OpeningAt || now >= OpensAt ? 1f :
        Mathf.Clamp01((float)((now - OpeningAt) / (OpensAt - OpeningAt)));

    /// <summary>常驻阵图、下一拍的轮转依据与尚未放行的一批。</summary>
    public ArrayPattern Pattern;
    /// <summary>上一次布成的阵图随物品流转。仿制时只读布置和术式，重新验算材料与所学。</summary>
    public ArrayPattern Drawing;
    public DeviceWork DrawingWork;
    public int Turn, Remaining, Formed, PreparingOutlet;
    /// <summary>本阵从支路实际送入阵眼地格的净灵。与仍可花费的储灵分开。</summary>
    public double Delivered;
    /// <summary>自布阵以来阵器实际花掉的储灵。</summary>
    public double Spent;
    public bool Backward;
    /// <summary>允许盟友将本人作为阵域内的移动出口。收阵后自动关闭。</summary>
    public bool OffersSeat;
    [Newtonsoft.Json.JsonIgnore] public Vector2? RelayPoint;
    public long AimId;
    public double BeginAt, FireAt;
    /// <summary>当前可达的边、目标位置与画面只在本场有效。</summary>
    [Newtonsoft.Json.JsonIgnore] public ArrayField Field;
    [Newtonsoft.Json.JsonIgnore] public Vector2 AimPoint;
    [Newtonsoft.Json.JsonIgnore] public string CastMaterial;
    [Newtonsoft.Json.JsonIgnore] public string[] Colors;
    [Newtonsoft.Json.JsonIgnore] public bool[][,] Marks;
    /// <summary>阵势和分区间隔随阵器保存，场上人物只记原版编号。</summary>
    public double[] BlockUntil;
    public long[] Locks;
    public int Momentum, Bursts, Interceptions, Reactions;
    /// <summary>下一个能延续接力的旗号，重复波次用放行序号。</summary>
    public int NextBeat;
    /// <summary>正在合炼的术力与已锁定的方向，离场清空。</summary>
    public ArrayFocus Focus;
    public double Expires;
    /// <summary>撤阵、换图或破阵时结束接力。已经支付的费用保留。</summary>
    internal void ResetFormation()
    {
        Focus = null;
        NextBeat = Momentum = 0;
        Expires = 0;
        Locks = null;
    }

    internal void AbortWave()
    {
        Remaining = Formed = PreparingOutlet = 0;
        AimId = 0;
        Locks = null;
        BeginAt = FireAt = 0;
    }
    internal readonly float Storage => Pattern == null ? Cost : Pattern.UnitCost * Pattern.Reserves(Nodes.Length - 1);
    /// <summary>可取回的真实部件。安装修改使打开的旧操作失效。</summary>
    public Entity[] Fittings;
    public int Revision;
    /// <summary>独立的旗面磨损与收起位置，收旗仍可中继，倒杆时线路断开。</summary>
    public int[] FabricWear;
    public int Folded, Lowered;
    internal readonly MaterialLot Conductor(int index)
    {
        var socket = index == 0 ? DeviceSlot.Core : InscribedDevices.FlagSlot(index, false);
        return Fittings != null && !Fittings[(int)socket].IsNull && Fittings[(int)socket].TryGetComponent(out MaterialLot lot)
            ? lot : Parts[index];
    }
    public readonly bool Standing(int i) => (Lowered & (1 << i)) == 0 && !Broken(i);
    public readonly bool Torn(int i) => FabricWear != null && i > 0 && FabricWear[i] >= InscribedDevices.FabricLife;
    public readonly bool Emits(int i) => Standing(i) && !Torn(i) && (Folded & (1 << i)) == 0;
    public readonly float Capacity => InscribedDevices.Tool(this, DeviceSlot.Core) == DeviceTool.Cell
        ? Storage * (1 + Fittings[(int)DeviceSlot.Core].GetComponent<MaterialLot>().Conduction) : Storage;
    public MaterialLot[] Parts;
    /// <summary>部署时的授权人和移动载体的原版人物编号。</summary>
    public long Owner, Carrier;
    // 旧存档中 Owner 为零的器物仍是收起状态。无主时只保留阵营和刻入功力。
    public bool Autonomous;
    public long Faction;
    public float Power;
    /// <summary>首次装配决定是否是移动形体。回收后保留该选择。</summary>
    public bool Mobile;
    /// <summary>预付与实际吸收的余额，只在确认出手时扣除。</summary>
    public float Charge, Cost;
    public string Material;
    [Newtonsoft.Json.JsonIgnore] public bool[,] Inscription;
    /// <summary>供绘制查询的最近一次通路。重新进入世界时重新求值。</summary>
    [Newtonsoft.Json.JsonIgnore] public int Connected;
    [Newtonsoft.Json.JsonIgnore] public int[] Parents;
    public double NextAt;
    public int Released;
    /// <summary>按节点记录实际出手数。零表示新装配，旧存档首次工作时补齐。</summary>
    public int[] Wear;
    public int Repairs;
    public bool Maintain, UseTreasury;
    /// <summary>本次派工与尚未饱和的净化容量。</summary>
    public DeviceWork Work;
    public float Filter;
    [Newtonsoft.Json.JsonIgnore] public int SiteCursor;
    public double NextBlock;
    /// <summary>同时运行的支路有自己的间隔。反击只对已确认的攻击者开放。</summary>
    public double NextPool, CounterUntil, NextResponse;
    public int ResponseCount;
    public int PoolTurn;
    public bool PoolBackward;
    public long CounterId;
    internal readonly bool Defends => Work == DeviceWork.Ward || Pattern?.Guard == true;
    internal readonly bool Collects => Work == DeviceWork.Gather || Pattern?.Pool == true;
    [Newtonsoft.Json.JsonIgnore] public Vector3? Contact;
    /// <summary>只凭目标部件和货物批号恢复在途订单。实物由载体库存持有。</summary>
    public string Destination, Cargo;
    /// <summary>只保留收付时真正通过的边。重选父节点后，旧的光流不会跳到新路上。</summary>
    [Newtonsoft.Json.JsonIgnore] public double LastSupply, LastRelease;
    [Newtonsoft.Json.JsonIgnore] public ulong SupplyPath, ReleasePath;
    [Newtonsoft.Json.JsonIgnore] public int Outlet;

    /// <summary>移动机架沿用脚点，旗首在插座上方三格，断旗退回破口。逻辑位置只取原地格或机架位置。</summary>
    internal readonly FormOutlet Mount(int index, Vector2? carrier = null)
    {
        Vector3 position = carrier ?? InscribedDevices.Center(Nodes[index]);
        float height = Mobile ? .72f : index == 0 ? 0f : !Standing(index) ? .8125f : 3f;
        return new FormOutlet(position, position + Vector3.forward * height, Vector3.forward);
    }

    public float Dissipated;
    public readonly bool Broken(int index) => Wear != null && Wear[index] >= InscribedDevices.Endurance;
    public readonly int DamageIndex => Wear == null ? -1 : Array.FindIndex(Wear, count => count >= InscribedDevices.Endurance);
    /// <summary>原形实际受损后，下一次展开恢复原先的生命比例。</summary>
    public float Health;

    // 八节点的每一对有向连接占一位，最低位留给阵眼自身出手。
    internal readonly ulong Edge(int node) => 1UL << (node * InscribedDevices.MaxNodes + Parents[node]);

    internal readonly ulong Route(int node)
    {
        ulong path = 1;
        for (; node > 0; node = Parents[node]) path |= Edge(node);
        return path;
    }
}

/// <summary>阵法和随行傀儡共享刻印、供能、索敌与投送。原术负责轨迹、碰撞和接续。</summary>
internal static partial class InscribedDevices
{
    internal const int MaxNodes = 8;
    internal const int Endurance = 12;
    internal const int FabricLife = 9;
    internal const int Reach = 9;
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
        return SpellPort.For(spell).Mounted ? spell : null;
    }

    /// <summary>选用导灵足够的矿质部件，按实际投入排序，优先使用较低品阶。</summary>
    internal static Entity Stock(ActorExtend owner) => owner.GetItems().Where(item =>
        item.TryGetComponent(out MaterialLot lot) && lot.Form == "Tempered" && lot.Conduction >= .5f &&
        lot.Units >= 20 && MaterialWorkshop.Available(item) && !Autonomy.SupplyOrders.Reserved(item)).OrderBy(item => (int)item.GetComponent<ItemLevel>()).FirstOrDefault();

    /// <summary>登记阵眼、追加阵旗或展开随行载体。失败时不消耗部件。</summary>
    internal static bool Place(ActorExtend owner, Entity item, Entity stock, bool mobile)
    {
        var actor = owner.Base;
        if (!Usable(owner, item) || !GroundCoverageV4.OpenGround(actor.current_tile) || Spell(item) is not { } spell) return false;
        var pos = new InscribedNode(actor.current_tile.x, actor.current_tile.y);
        bool exists = item.TryGetComponent(out InscribedDevice device);
        if (exists && device.Mobile != mobile) return false;
        bool extending = exists && device.Owner != 0;
        if (extending && (device.Pattern != null || mobile || device.Owner != actor.id || device.Nodes.Length >= MaxNodes ||
            device.Nodes.Any(node => node.Tile() == pos.Tile()) || !device.Nodes.Any(p => Linked(p, pos)))) return false;
        bool consume = !exists || extending;
        if (consume && (stock.IsNull || Stock(owner) != stock)) return false;
        if (!exists)
            device = new InscribedDevice { Parts = [], Nodes = [], Mobile = mobile, Health = 1 };
        if (consume) device.Parts = device.Parts.Append(stock.GetComponent<MaterialLot>()).ToArray();
        if (mobile)
        {
            if (device.Health <= 0 || device.Broken(0)) return false;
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
            device.Nodes = device.Nodes.Select(p => p.Shift(delta)).ToArray();
            if (!mobile && device.Nodes.Any(p => !GroundCoverageV4.OpenGround(GroundCoverageV4.At(Center(p))))) return false;
        }
        else device.Nodes = [pos];
        Array.Resize(ref device.Wear, device.Nodes.Length);
        if (device.BlockUntil != null) Array.Resize(ref device.BlockUntil, device.Nodes.Length);
        if (!mobile) Array.Resize(ref device.FabricWear, device.Nodes.Length);
        device.Cost = spell.Cost;
        device.Material = SpellV4Catalog.RecipeFor(spell.Id).Material;
        if (!mobile) device.Inscription = TalismanVfxManager.Strokes(TalismanVfxManager.Signature(spell.Id));
        device.Parents = new int[device.Nodes.Length];
        device.ResetFormation();
        device.Field = null;
        RefreshNetwork(ref device);
        if (!extending)
        {
            device.Deployment++;
            device.ReleasePath = device.SupplyPath = 0;
            device.Contact = null;
        }
        device.Owner = actor.id;
        device.NextAt = Math.Max(device.NextAt, SimulationTime.Now + .5);
        if (device.Pattern == null && !device.Mobile)
        {
            device.PlacedAt = SimulationTime.Now;
            device.PlacedNode = extending ? device.Nodes.Length - 1 : 0;
        }
        device.StartDeployment();
        item.AddComponent(device);
        if (consume) stock.DeleteEntity();
        if (!extending && !mobile && device.Deployment == 1)
            OpportunityWorld.Current.Witness(owner, OpportunityWorld.Change.Create,
                OpportunityWorld.Icon.Seal, 2, 0, item);
        return true;
    }

    /// <summary>整体移阵保留旗距、余量和磨损。逐格确认可以重布后才停用旧阵，不能横跨场景。</summary>
    internal static bool Transpose(ActorExtend owner,Entity item,bool commit)
    {
        if(!Usable(owner,item)||!item.TryGetComponent(out InscribedDevice d)||d.Mobile||d.Owner!=owner.Base.id||
            d.Autonomous||pending.ContainsKey(item)||d.Cargo!=null||Spell(item)==null)return false;
        var at=owner.Base.current_tile;
        var delta=new Vector2Int(at.x,at.y)-d.Nodes[0].Tile();
        if(delta==Vector2Int.zero)return false;
        foreach(var node in d.Nodes)
            if(!GroundCoverageV4.OpenGround(GroundCoverageV4.At(Center(node.Shift(delta)))))return false;
        if(!commit)return true;
        Recall(item);
        return Place(owner,item,default,false);
    }

    /// <summary>使用者离开主世界或转手时停止驱动。</summary>
    private static bool Usable(ActorExtend owner, Entity item) => owner?.Base != null && !owner.Base.isRekt() &&
        owner.Base.isAlive() && ModClass.I.SubWorldManager?.TryGetVisitor(owner.Base.id, out _, out _) != true &&
        item.IsAvailable() && owner.GetItems().Contains(item);

    internal static Actor Carrier(Entity item, long id)
    {
        var body = id > 0 ? World.world.units.get(id) : null;
        return body != null && !body.isRekt() && body.GetExtend().TryGetComponent(out DeviceCarrier link) &&
            link.Source == item ? body : null;
    }

    /// <summary>先切断控制，再回收本次部署的躯体。已离身的法体继续使用原施放结果。</summary>
    internal static void Recall(Entity item)
    {
        if (item.IsNull || !item.TryGetComponent(out InscribedDevice device) || device.Owner == 0) return;
        Close(item, device);
    }

    private static void Close(Entity item, InscribedDevice device)
    {
        if (Tool(device, DeviceSlot.Rack) == DeviceTool.Relic)
        {
            Unlink(device.Fittings[(int)DeviceSlot.Rack]);
            device = item.GetComponent<InscribedDevice>();
        }
        var body = Carrier(item, device.Carrier);
        if (device.Mobile) device.Health = body != null && body.isAlive() ? body.getHealthRatio() : 0;
        if (device.Mobile && device.Cargo != null) ReturnCargo(ref device, device.Controller, body);
        device.CounterId = 0;
        device.Maintain = device.UseTreasury = false;
        if (device.Pattern == null) device.Work = DeviceWork.Cast;
        device.AbortWave();
        device.ResetFormation();
        device.Field = null;
        device.OpeningAt = device.OpensAt = 0;
        device.OffersSeat = false;
        device.Carrier = device.Owner = 0;
        pending.Remove(item);
        item.Set(device);
        if (body != null && !body.isRekt() && body.isAlive()) body.dieAndDestroy(AttackType.None);
    }

    /// <summary>回收件使用新的淬坯修换破损核心。</summary>
    internal static bool Repair(ActorExtend owner, Entity item, Entity stock)
    {
        if (!Usable(owner, item) || !item.TryGetComponent(out InscribedDevice device) || device.Owner != 0 ||
            stock.IsNull || Stock(owner) != stock) return false;
        int node = device.Mobile && device.Health < 1 ? 0 : device.DamageIndex;
        if (node < 0) return false;
        Replace(item, ref device, node, stock);
        return true;
    }

    internal static Vector2 Center(InscribedNode point) => new(point.x + .5f + point.dx, point.y + .5f + point.dy);

    /// <summary>连接按地面线路穿越规则检查，墙与断地同时阻断供能。</summary>
    internal static bool Linked(InscribedNode a, InscribedNode b, int span = Reach) => (Center(a) - Center(b)).sqrMagnitude <= span * span + .001f &&
        GroundCoverageV4.Clear(null, Center(a), Center(b));

    /// <summary>从阵眼扩展可达集合，同一旗经多路接通也只取一次能量。</summary>
    internal static int Connected(InscribedNode[] nodes, int[] parents = null) =>
        Network(new InscribedDevice { Nodes = nodes, Parents = parents });

    private static int Network(in InscribedDevice device)
    {
        int mask = Trace(device);
        device.Field?.Refresh(device, mask);
        return mask;
    }

    private static int Trace(in InscribedDevice device)
    {
        var nodes = device.Nodes;
        if (nodes.Length == 0 || device.Broken(0) || !GroundCoverageV4.OpenGround(GroundCoverageV4.At(Center(nodes[0])))) return 0;
        int span = device.Pattern?.LinkSpan(nodes.Length - 1, false) ?? Reach;
        int rim = device.Pattern?.LinkSpan(nodes.Length - 1, true) ?? Reach;
        int active = 1, frontier = 1;
        while (frontier != 0)
        {
            int next = 0;
            for (int i = 0; i < nodes.Length; i++)
            {
                if ((frontier & (1 << i)) == 0) continue;
                for (int j = 1; j < nodes.Length; j++)
                {
                    if ((active & (1 << j)) != 0 || !device.Standing(j) || !AllowsLink(device, i, j) || !Linked(nodes[i], nodes[j], i == 0 ? span : rim)) continue;
                    next |= 1 << j;
                    active |= 1 << j;
                    if (device.Parents != null) device.Parents[j] = i;
                }
            }
            frontier = next;
        }
        return active;
    }

    // 长线按实际长度衰减。只从连通节点取用，按缺额限制本次抽取量。
    private static void Supply(ref InscribedDevice device, int index, double now, SubWorldCombat scene = null, Vector2 point = default)
    {
        float efficiency = Efficiency(device, index);
        var node = device.Nodes[index];
        var part = device.Conductor(index);
        float demand = Mathf.Min((device.Capacity - device.Charge) / efficiency, part.Conduction * part.Units * .1f);
        float taken = scene == null ? SpiritFlow.Take(WorldWakanService.GetTileId(node.x, node.y), demand, surplus: false) :
            scene.WithdrawClean(point, demand);
        Receive(ref device, index, now, taken, efficiency);
    }

    internal static void Receive(ref InscribedDevice device, int index, double now, float taken, float efficiency)
    {
        if (taken <= 0) return;
        device.Charge = Mathf.Min(device.Capacity, device.Charge + taken * efficiency);
        device.Dissipated += taken * (1f - efficiency);
        if (device.LastSupply != now) device.SupplyPath = 0;
        device.LastSupply = now;
        device.SupplyPath |= device.Route(index);
    }

    private static bool NeedsAid(Actor candidate, SpellEventKind events) =>
        ((events & SpellEventKind.Healed) != 0 && candidate.getHealthRatio() < 1 ||
         (events & SpellEventKind.StatusCleared) != 0 && CombatStatusEffects.ResolveHighestNegativePriority(candidate) > 0);

    /// <summary>在查询迭代之外处理实体变化，按世界时间低频检查当前部署。</summary>
    internal static void Tick(Entity item, double now)
    {
        if (item.IsNull || !item.TryGetComponent(out InscribedDevice device) || !device.Deployed || device.NextAt > now || device.OpensAt > now) return;
        // 访客由当地战场更新挂点。主图此时既不能从旧位置开火，也不能把离场判成失去装备。
        var worlds = ModClass.I.SubWorldManager;
        if (worlds != null && (device.Owner > 0 && worlds.TryGetVisitor(device.Owner, out _, out _) ||
            device.Carrier > 0 && worlds.TryGetVisitor(device.Carrier, out _, out _))) return;
        Actor actor = device.Controller;
        var body = device.Mobile ? Carrier(item, device.Carrier) : actor;
        // 无主机架损毁只留下原核心，仍可在最后落点取回修理。
        if (device.Autonomous && device.Mobile && (body == null || !body.isAlive() || body.current_tile == null))
        {
            if (device.Carrier > 0)
            {
                device.Health = 0;
                device.Carrier = 0;
                device.Deployment++;
                device.Revision++;
            }
            device.NextAt = now + 5;
            item.Set(device);
            return;
        }
        if (!Authorized(device, actor, item) || !device.Autonomous &&
            (body == null || body.isRekt() || !body.isAlive() || body.current_tile == null) || Spell(item) is not { } spell)
        {
            Recall(item);
            return;
        }
        device.NextAt = now + .75;
        if (pending.ContainsKey(item))
        {
            item.Set(device);
            return;
        }
        device.Wear ??= new int[device.Nodes.Length];
        if (device.Mobile)
        {
            if (device.Side is { } sideKingdom && body.kingdom != sideKingdom) body.joinKingdom(sideKingdom);
            bool working = actor != null && device.Maintain && Service(ref device, actor, body);
            if (actor != null && !working && !body.is_moving && device.Work is DeviceWork.Cast or DeviceWork.Repair)
            {
                if ((body.current_position - actor.current_position).sqrMagnitude > 64f) body.goTo(actor.current_tile);
                else if (device.Work == DeviceWork.Cast && actor.attack_target is Actor foe && !foe.isRekt() &&
                    SkillTargetRelationResolver.IsHostile(actor, foe))
                {
                    Vector2 axis = (foe.current_position - actor.current_position).normalized;
                    Vector2 side = Vector2.Perpendicular(axis);
                    if (Vector2.Dot(body.current_position - actor.current_position, side) < 0f) side = -side;
                    Vector2 flank = actor.current_position + axis * 2f + side * 2f;
                    if ((body.current_position - flank).sqrMagnitude > 4f && GroundCoverageV4.At(flank) is { } tile &&
                        !tile.Type.block && !tile.hasBuilding() && tile.isSameIsland(body.current_tile)) body.goTo(tile);
                }
            }
            device.Nodes[0] = new InscribedNode(body.current_tile.x, body.current_tile.y);
        }
        device.Parents ??= new int[device.Nodes.Length];
        if (!device.Mobile && device.Inscription == null)
            device.Inscription = TalismanVfxManager.Strokes(TalismanVfxManager.Signature(spell.Id));
        int mask = RefreshNetwork(ref device);
        if (device.Pattern is { Signal: ArraySignal.Enter or ArraySignal.Exit or ArraySignal.Cross } && device.Remaining == 0)
            device.NextAt = now + .1;
        if (device.Pattern != null && device.Field.Sources == 0)
        {
            item.Set(device);
            return;
        }
        bool mixed = device.Pattern?.Spells != null;
        if (device.Work is DeviceWork.Mist or DeviceWork.Seal or DeviceWork.Ward && !Cultiway.Const.GeneralSettings.EnableSkillSystems)
        {
            item.Set(device);
            return;
        }
        if (device.Collects && now >= device.NextPool)
        {
            double received = device.Delivered;
            Gather(ref device, now);
            if (device.Delivered > received)
            {
                SpellInsights.Observe(actor, FieldSpells.Intake);
                Signal(device, SpellEventKind.ResourceRestored, Center(device.Nodes[0]), 0, now, FieldSpells.Intake);
            }
            device.NextPool = now + 1.5;
            mask = device.Connected;
        }
        if (device.Work == DeviceWork.Gather && !device.Defends && device.Pattern?.Responses == null || device.Pattern != null && device.Field.Sources == 0)
        {
            item.Set(device);
            return;
        }
        var recipe = SpellV4Catalog.RecipeFor(spell.Id);
        bool support = !mixed && spell.Role is (BasicSpellRole.Support or BasicSpellRole.Guard);
        var events = RecipeComposer.AvailableEvents(recipe);
        var opening = support || actor == null ? null : Core.Combat.Tactical.CombatWorldService.Opportunity(actor);
        bool terrain = !mixed && spell.TargetMode == ActiveAbilityTargetMode.Point && spell.AimRule != null &&
            (support && spell.PayOnEffect || (events & (SpellEventKind.Grown | SpellEventKind.Repaired | SpellEventKind.Extinguished)) != 0);
        Vector2 aim = default;
        Vector2 source = default;
        int outletIndex = -1;
        Actor target = null;
        float best = Mathf.Min(spell.Range, 16f);
        best *= best;
        for (int i = 0; i < device.Nodes.Length; i++)
        {
            if ((mask & (1 << i)) == 0) continue;
            if (device.Remaining == 0 && device.Charge < device.Capacity) Supply(ref device, i, now);
        }
        if (device.Pattern?.Responses != null)
        {
            item.Set(device);
            if (RespondFromPort(item, device, actor, now)) return;
        }
        if (device.Work is not (DeviceWork.Cast or DeviceWork.Cycle or DeviceWork.Lightning or DeviceWork.Repair))
        {
            if (device.Mobile) RunWorker(ref device, actor, body, now);
            else if (device.Work is not (DeviceWork.Ward or DeviceWork.Gather)) Operate(ref device, actor, now);
            item.Set(device);
            return;
        }
        if (device.Pattern?.Signal == ArraySignal.Counter && device.Remaining == 0 &&
            (device.CounterId == 0 || device.CounterUntil < now))
        {
            item.Set(device);
            return;
        }
        if (device.Pattern?.Combines == true)
        {
            AdvanceFocus(item, ref device, actor, now);
            item.Set(device);
            return;
        }
        item.Set(device);
        if (device.Pattern == null && device.Work == DeviceWork.Cast && Tool(device, DeviceSlot.Rack) == DeviceTool.Relic &&
            mask != 0 && Cultiway.Const.GeneralSettings.EnableSkillSystems)
        {
            Vector2 seat = device.Mount(0, device.Mobile ? body.current_position : null).World;
            var enemy = Finder.getUnitsFromChunk(GroundCoverageV4.At(seat), 1, 16f)
                .Where(unit => unit.isAlive() && unit != actor && unit != body && device.Enemies.Matches(unit))
                .OrderBy(unit => (unit.current_position - seat).sqrMagnitude).FirstOrDefault();
            if (enemy != null && CommandRelic(actor.GetExtend(), item, enemy)) return;
            if (Busy(device.Fittings[(int)DeviceSlot.Rack])) return;
        }
        float cost = spell.Cost * (device.Remaining == 0 ? device.Pattern?.Waves ?? 1 : 1);
        if (!Cultiway.Const.GeneralSettings.EnableSkillSystems || device.Cargo != null ||
            !mixed && (device.Charge < cost || spell.Ready?.Invoke(actor) == false))
        {
            device.AbortWave();
            item.Set(device);
            return;
        }
        // 多目标批次中途失去一个目标时，只能在起势时已标出的活目标间交接。
        if (device.Locks is { Length: > 0 } marks && device.Remaining > 0)
        {
            bool Present(long id)
            {
                var unit = World.world.units.get(id);
                return unit != null && !unit.isRekt() && unit.isAlive() && !worlds.IsAway(unit) &&
                    InDomain(device, unit.current_position) && device.Enemies.Matches(unit);
            }
            if (!Present(device.AimId))
            {
                device.AimId = marks.FirstOrDefault(Present);
                if (device.AimId == 0)
                {
                    device.AbortWave();
                    device.ResetFormation();
                    item.Set(device);
                    return;
                }
                device.PreparingOutlet = 0;
            }
        }
        ArrayRelay relay = null;
        Vector2? moving = null;
        bool conduit = device.Pattern?.Mount == ArrayMount.Conduit;
        if (device.Pattern is { Mount: not ArrayMount.Fixed } && !conduit)
        {
            relay = ArrayRelay.Bind(actor, device);
            moving = relay?.Point(device);
            device.RelayPoint = moving;
            if (!moving.HasValue)
            {
                device.AbortWave();
                item.Set(device);
                return;
            }
        }
        float maximum = best;
        // 每面旗先用原出口，再试同一条已接通阵线的内段。两处都按原术射程检查。
        int seats = conduit ? 2 : 1;
        for (int step = 0; step < device.Nodes.Length * seats; step++)
        {
            int i = NextOutlet(device, step / seats);
            if (i < 0 || device.Remaining > 0 && device.PreparingOutlet > 0 && i != device.PreparingOutlet) continue;
            if ((mask & (1 << i)) == 0 || !device.Emits(i)) continue;
            if (mixed)
            {
                var member = BoundSpell(actor?.GetExtend(), device, i);
                if (member == null || device.Charge < member.Cost || member.Ready?.Invoke(actor) == false) continue;
                spell = member;
                recipe = SpellV4Catalog.RecipeFor(member.Id);
                maximum = best = Mathf.Pow(Mathf.Min(member.Range, 16f), 2f);
            }
            Vector2 point = device.Mount(i, device.Mobile ? body.current_position : null).World;
            if (conduit && step % seats == 1)
            {
                if (i == 0) continue;
                point = Vector2.Lerp(device.Field.Points[device.Parents[i]], point, .4f);
                if (!InDomain(device, point)) continue;
            }
            if (moving is { } mount)
            {
                if (!GroundCoverageV4.Clear(null, point, mount)) continue;
                point = mount;
            }
            if (recipe.Shape is FieldOperation operation)
            {
                if (!operation.Locate(actor, device.Side, point, spell.Radius, out _, unit => Accepts(device, unit))) continue;
                aim = source = point;
                outletIndex = i;
                break;
            }
            if (support && spell.TargetMode == ActiveAbilityTargetMode.Point &&
                (events & SpellEventKind.ResourceRestored) != 0 && spell.Relation == Core.Skills.Usage.SkillUseTargetRelation.WorldTile)
            {
                aim = device.Field?.Points[0] ?? point;
                if (!InDomain(device, aim) || (point - aim).sqrMagnitude > maximum) continue;
                source = point;
                outletIndex = i;
                break;
            }
            if (terrain)
            {
                if (!FindWorkSite(actor, spell, point, ref device.SiteCursor, out aim)) continue;
                outletIndex = i;
                source = point;
                break;
            }
            foreach (var candidate in Finder.getUnitsFromChunk(GroundCoverageV4.At(point), 1, Mathf.Sqrt(opening != null ? maximum : best)))
            {
                if (!support && (candidate == actor || candidate == body) || !candidate.isAlive() ||
                    ModClass.I.SubWorldManager?.TryGetVisitor(candidate.id, out _, out _) == true) continue;
                float distance = (candidate.current_position - point).sqrMagnitude;
                if (device.Work == DeviceWork.Lightning && !GroundCoverageV4.Clear(null, point, candidate.current_position)) continue;
                bool accepts = support ? (spell.PayOnEffect || spell.Role == BasicSpellRole.Guard
                    ? device.Friendly(candidate)
                    : device.Friendly(candidate) && NeedsAid(candidate, events)) : device.Enemies.Matches(candidate);
                if (distance >= maximum || !accepts || device.AimId != 0 && candidate.id != device.AimId ||
                    !Accepts(device, candidate)) continue;
                if (target != null && candidate != opening && (target == opening || distance >= best)) continue;
                if (target != null && candidate == target && distance >= best ||
                    actor != null && spell.TargetMode != ActiveAbilityTargetMode.Point && !spell.CanPrepareTarget(actor, candidate)) continue;
                if (spell.AimRule?.Invoke(actor, Order(candidate)) == false) continue;
                outletIndex = i;
                best = distance;
                source = point;
                target = candidate;
            }
            if (target != null && (device.Work == DeviceWork.Cycle || device.Pattern is { Order: not ArrayOrder.Nearest })) break;
        }
        if (terrain) item.Set(device);
        if (outletIndex < 0 || terrain && !InDomain(device, aim))
        {
            device.AbortWave();
            item.Set(device);
            return;
        }
        if (device.Pattern != null)
        {
            if (conduit) device.RelayPoint = source;
            if (device.Remaining == 0 && device.Pattern.Targets > 0)
                LockTargets(ref device, actor, target, maximum);
            bool ready = ReadyToFire(ref device, target, outletIndex, now);
            item.Set(device);
            if (!ready) return;
        }
        ActiveAbilityTarget Order(Actor victim) => new(spell.TargetMode == ActiveAbilityTargetMode.Point ? null : victim,
            victim != null ? victim.current_position : aim, runtimeData: new SkillCastRuntimeData { EffectScale = MaterialWorkshop.InscriptionScale(item) });
        var order = Order(target);
        if (!device.Autonomous && device.Pattern?.Targets > 0 && recipe.Source == null &&
            SpellV4Catalog.DeliveryFor(spell, recipe) == SpellDelivery.Overhead)
        {
            recipe = recipe.Copy();
            recipe.Source = new SpellSource(SpellDelivery.Overhead, 6, expanded: true);
        }
        if (device.Work == DeviceWork.Lightning && SpellMaterialEffects.ConductionFor(recipe) is { } conduction &&
            !recipe.Effects.Contains(conduction))
        {
            // 只在这次投送追加已有的水路反应，封存原术及其他阵网共用的配方保持独立。
            recipe = recipe.Copy();
            recipe.Effects = new List<EffectRule>(recipe.Effects) { conduction };
        }
        Vector2? Outlet() => relay != null ? relay.Point(device) : device.Mobile ? body.current_position : source;
        bool CanRelease() => !item.IsNull && item.TryGetComponent(out InscribedDevice current) && current.Owner == device.Owner &&
            current.Deployment == device.Deployment && current.Revision == device.Revision && current.Emits(outletIndex) && current.Carrier == device.Carrier && current.Charge >= spell.Cost &&
            (recipe.Shape is not FieldOperation work || work.Locate(actor, current.Side, aim, spell.Radius, out _,
                unit => Accepts(current, unit))) &&
            (!current.Mobile || Carrier(item, current.Carrier) == body && body.isAlive() && !worlds.IsAway(body)) &&
            Authorized(current, actor, item) && (current.Autonomous
                ? target == null || (support ? current.Friendly(target) : current.Enemies.Matches(target))
                : !body.isRekt() && body.isAlive()) &&
            (Network(current) & (1 << outletIndex)) != 0 &&
            Outlet() is { } actual && (!conduit || InDomain(current, actual) &&
                GroundCoverageV4.Clear(null, current.Field.Points[outletIndex], actual)) &&
            (relay == null || GroundCoverageV4.Clear(null, current.Field.Points[outletIndex], actual)) &&
            (current.Pattern == null || current.Field.Sources != 0 &&
                (current.Remaining == 0 || current.Formed == current.Field.Sources) &&
                (!mixed || BoundSpell(actor?.GetExtend(), current, outletIndex)?.Id == spell.Id) &&
                (target == null ? InDomain(current, aim) : !target.isRekt() && target.isAlive() &&
                    (current.Pattern.Signal is ArraySignal.Exit or ArraySignal.Cross or ArraySignal.Counter || InDomain(current, target.current_position)) &&
                    (target.current_position - actual).sqrMagnitude <= maximum));
        var shot = WorldSpellCast.Emit(SpellPort.For(spell), recipe, actor, device.Side, device.Power,
            source, order, CanRelease, () => Outlet());
        if (shot == null)
        {
            device.AbortWave();
            item.Set(device);
            return;
        }
        TrackShot(item, device, outletIndex, spell, shot, CanRelease);
    }

    /// <summary>正式阵器与随行机架共用一次实际付款、磨损和收尾。</summary>
    private static void TrackShot(Entity item, InscribedDevice device, int outletIndex, BasicSpellDefinition spell,
        WorldSpellCast shot, Func<bool> canRelease, SubWorldCombat scene = null, bool response = false)
    {
        shot.Outlet = device.Mobile ? OutletMotion.Hinge : OutletMotion.Socket;
        pending[item] = shot;
        bool paid = false;
        if (!response && (device.Pattern?.Steps > 0 || device.Pattern?.Responses != null))
        {
            // 多段法术只取首次确实扣血的回报。离阵后的攻击仍保留原术，不再取用旧阵势。
            bool used = false;
            shot.OnPrimaryResult += (result, direction) =>
            {
                if (used || !paid || result.Kind != SpellEventKind.Damage || result.Amount <= 0) return;
                used = true;
                if (device.Pattern.Responses != null && !item.IsNull && item.TryGetComponent(out InscribedDevice live) &&
                    live.Field == device.Field && live.Deployment == device.Deployment)
                    Signal(live, SpellEventKind.Damage, result.Point, result.Target, SimulationTime.Now, spell.Id);
                if (device.Pattern.Steps > 0) Respond(item, device, outletIndex, result, direction);
            };
        }
        void Pay()
        {
            if (item.IsNull || !item.TryGetComponent(out InscribedDevice current) || current.Deployment != device.Deployment ||
                current.Owner != device.Owner || current.Carrier != device.Carrier) return;
            if (paid && !spell.PayOnEffect) return;
            paid = true;
            double time = scene?.Time ?? SimulationTime.Now;
            if (response)
            {
                AssistBranch(ref current, outletIndex, spell.Cost, time);
                current.CastMaterial = SpellV4Catalog.RecipeFor(spell.Id).Material;
                current.NextResponse = time + 3;
                current.ResponseCount++;
                pending.Remove(item);
                item.Set(current);
                return;
            }
            if (current.Pattern?.Signal == ArraySignal.Counter) current.CounterId = 0;
            current.CastMaterial = SpellV4Catalog.RecipeFor(spell.Id).Material;
            Commit(ref current, outletIndex, spell.Cost, time);
            if (current.Pattern != null && !spell.PayOnEffect)
            {
                // 已经离开出口的弹体独立飞行。后续放行仍逐份复查储灵、阵位和目标。
                if (current.Remaining > 1)
                {
                    current.Remaining--;
                    current.PreparingOutlet = 0;
                    if (current.Locks is { Length: > 0 } locks)
                        current.AimId = locks[current.Remaining == 1 ? 0 : (current.Pattern.Waves - current.Remaining) % locks.Length];
                    current.FireAt = time + current.Pattern.Interval;
                    current.NextAt = current.FireAt;
                }
                else current.AbortWave();
                if (pending.TryGetValue(item, out var preparing) && preparing == shot) pending.Remove(item);
            }
            if (scene != null) scene.Runtime.Battle.DeviceReleases++;
            item.Set(current);
            if (current.Broken(outletIndex) && current.Controller is {} owner)
                HistoryFacts.Item(owner, item, "Damage");
        }
        if (spell.PayOnEffect)
        {
            shot.EffectSource = canRelease;
            shot.OnEffectPaid = Pay;
        }
        else shot.OnReleased = _ => Pay();
        shot.OnEnded += () =>
        {
            if (!pending.TryGetValue(item, out var active) || active != shot) return;
            pending.Remove(item);
            if (!paid && !item.IsNull && item.TryGetComponent(out InscribedDevice current) && current.Remaining > 0)
            {
                current.AbortWave();
                item.Set(current);
            }
        };
    }

    /// <summary>随行设备从本层真实机架投送封存术。主人或载体离层后，未出手的部分立即失效。</summary>
    internal static WorldSpellCast LaunchInScene(Entity item, SubWorldCombat scene, SubWorldCombat.Fighter carrier,
        Transform root, SpellFieldIndex fields)
    {
        if (!Cultiway.Const.GeneralSettings.EnableSkillSystems || pending.ContainsKey(item) || item.IsNull ||
            !item.TryGetComponent(out InscribedDevice device) || !device.Mobile || device.Carrier != carrier.Person.id ||
            device.Work != DeviceWork.Cast || device.Cargo != null || !device.Emits(0) ||
            scene.FindPerson(device.Owner) is not { Alive: true } owner || !owner.Person.GetExtend().GetItems().Contains(item) ||
            Spell(item) is not { Role: BasicSpellRole.Attack or BasicSpellRole.Control } spell ||
            spell.Ready?.Invoke(owner.Person) == false || !SpellPort.For(spell).Fits(SpellNeed.Station)) return null;
        var point = device.Mount(0, carrier.Foot).World;
        if (device.Charge < device.Capacity) Supply(ref device, 0, scene.Time, scene, point);
        item.Set(device);
        if (device.Charge < spell.Cost) return null;
        float best = Mathf.Min(16f, spell.Range);
        SubWorldCombat.Fighter enemy = null;
        foreach (var other in scene.Fighters)
        {
            if (!other.Alive || other == carrier || owner.Allied(other)) continue;
            float distance = Vector2.Distance(point, other.Foot);
            if (distance > best || !scene.ClearPath(point, other.Foot)) continue;
            best = distance;
            enemy = other;
        }
        if (enemy == null) return null;
        var aim = new CastAim(point, enemy.Foot, enemy.Foot - point, enemy.Id);
        var shot = WorldSpellCast.StartLocal(scene, owner, root, SpellV4Catalog.RecipeFor(spell.Id), aim, spell.Id, fields);
        if (shot == null) return null;
        bool Valid() => scene.Owns(owner) && owner.Alive && scene.Owns(carrier) && carrier.Alive &&
            !item.IsNull && item.TryGetComponent(out InscribedDevice current) && current.Owner == device.Owner &&
            current.Carrier == device.Carrier && current.Deployment == device.Deployment && current.Revision == device.Revision &&
            current.Emits(0) && current.Charge >= spell.Cost && owner.Person.GetExtend().GetItems().Contains(item);
        shot.LocalEffectScale = MaterialWorkshop.InscriptionScale(item);
        shot.HasPrepaidSource = Valid;
        shot.ReleaseCaster();
        TrackShot(item, device, 0, spell, shot, Valid, scene);
        return shot;
    }

    /// <summary>清除仅属于本次地图的待发引用。</summary>
    internal static void Clear()
    {
        pending.Clear();
        Active.Clear();
        Wards.Clear();
    }
}
