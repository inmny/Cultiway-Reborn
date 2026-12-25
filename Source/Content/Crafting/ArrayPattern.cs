using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;
using Ink = Cultiway.Content.Combat.SkillV4.SpellV4Decorations;

namespace Cultiway.Content.Crafting;

/// <summary>布设时移动实物的方式。自由阵保留既有位置。</summary>
internal enum ArrayLayout { Free, Ring, Arc, Line, Grid, DoubleRing }
/// <summary>供能路径与围合边分开。放射不绕路，串联按实物次序传递。</summary>
internal enum ArrayLinks { Network, Spokes, Chain, Wheel }
/// <summary>阵域选择目标或受保护者。放行后的法体继续按自己的接触规则运动。</summary>
internal enum ArrayZone { Reach, Interior, Border, Lines, Core, Posts, Exterior }
/// <summary>同一组出口可以逐次、往复或向阵眼汇聚。</summary>
internal enum ArrayOrder { Nearest, Rotate, Reverse, Alternate, Centre }
/// <summary>断路时保留其余扇区、重新搭边或等全阵恢复。</summary>
internal enum ArrayBreak { Local, Rejoin, Closed }

/// <summary>一份阵图只记布阵规则和学过的术式，不持有世界或图像对象。</summary>
internal sealed partial class ArrayPattern
{
    /// <summary>按实际安装顺序布置阵位。落点保留地格内的偏移。</summary>
    public ArrayLayout Layout;
    public ArrayLinks Links;
    public ArrayZone Zone;
    public ArrayOrder Order;
    public ArraySignal Signal;
    public ArrayMount Mount;
    public ArrayBreak Failure;
    /// <summary>开始放行前的等待、同批出手数及间隔，按世界秒计。</summary>
    public float Prepare, Interval;
    public int Waves = 1;
    /// <summary>各支路可以同时工作。分流层数控制内圈，拦截高度控制来弹。</summary>
    public bool Parallel;
    /// <summary>在主阵务之外同时运行的取灵和护面，共用真实支路与储灵。</summary>
    public bool Pool, Guard;
    public int Layers;
    public float Height;
    /// <summary>一次预选的目标数。每次实伤按材质接力，满额后按半径合击。</summary>
    public int Targets, Steps;
    /// <summary>多术积势把各旗的力量合成一次投送。普通轮转仍各自投送原术。</summary>
    internal bool Combines => Steps > 0 && Spells != null && !LinkHits;
    /// <summary>逐旗放出原术时，只按真实命中接力。相生合炼则逐旗供力。</summary>
    public bool LinkHits;
    public float BurstRadius;
    /// <summary>分区蓄能按支持的旗数扩容，仍要从地格真实取用。</summary>
    internal int Reserves(int flags) => (Parallel && Height > 0 ? Mathf.Max(flags, Waves) : Waves) + (Guard ? 1 : 0) + (Responses == null ? 0 : 1);
    /// <summary>按旗位绑定的术式。未另刻时使用原封存物。</summary>
    public string[] Spells;
    /// <summary>阵盘容量按最贵一招与实际供能的波数核算。</summary>
    public float UnitCost;
    /// <summary>演示与操作共用的建议半径，单位为格。</summary>
    public float Radius = 6;
    /// <summary>常驻阵图的布设半径，旧图按已存数值恢复。</summary>
    internal const int MaxRadius = 96;

    /// <summary>阵心到旗座留出取整余量。闭合边按外圈相邻两旗的弦长核对。</summary>
    internal int LinkSpan(int flags, bool chord)
    {
        if (Layout == ArrayLayout.Free) return InscribedDevices.Reach;
        float width = chord && flags >= 3 ? 2 * Radius * Mathf.Sin(Mathf.PI / flags) : 0f;
        return Mathf.Max(InscribedDevices.Reach, Mathf.CeilToInt(Mathf.Max(Radius, width)) + 1);
    }

    /// <summary>推演时保留阵形，分离下一份方案。</summary>
    internal ArrayPattern Copy()
    {
        var copy = (ArrayPattern)MemberwiseClone();
        copy.Spells = Spells?.ToArray();
        copy.Responses = Responses?.ToArray();
        return copy;
    }

    /// <summary>存档或界面提交只接受可执行的组合。</summary>
    internal bool Valid(int nodes) =>
        ValidResponses(nodes - 1) && Layout is >= ArrayLayout.Free and <= ArrayLayout.DoubleRing &&
        Zone is >= ArrayZone.Reach and <= ArrayZone.Exterior && Links is >= ArrayLinks.Network and <= ArrayLinks.Wheel &&
        Mount is >= ArrayMount.Fixed and <= ArrayMount.Conduit &&
        Signal is >= ArraySignal.Pulse and <= ArraySignal.Counter &&
        Order is >= ArrayOrder.Nearest and <= ArrayOrder.Centre && Failure is >= ArrayBreak.Local and <= ArrayBreak.Closed &&
        Radius is >= 2 and <= MaxRadius && Prepare is >= 0 and <= 6 && Interval is >= 0 and <= 6 &&
        Layers is >= 0 and <= 3 && Height is >= 0 and <= 12 && Targets >= 0 && Targets <= Waves &&
        Steps >= 0 && Steps <= nodes && BurstRadius is >= 0 and <= 10 &&
        Waves >= 1 && Waves <= nodes && UnitCost > 0 && !float.IsInfinity(UnitCost) &&
        (Spells == null || Spells.Length == nodes - 1 && Spells.Length > 0 && Spells.All(id => !string.IsNullOrEmpty(id)));

    /// <summary>先给出相对位置，实际安装时再核对墙体、地格和每条传输线路。</summary>
    internal Vector2 Offset(int slot, int count)
    {
        int side = Mathf.CeilToInt(Mathf.Sqrt(count + 1));
        int centre = side / 2;
        int index = slot < centre * side + centre ? slot : slot + 1;
        if (Layout == ArrayLayout.Grid)
            return new Vector2(index % side - centre, index / side - centre) * (Radius / (centre * Mathf.Sqrt(2)));
        if (Layout == ArrayLayout.Line)
            return Vector2.right * ((slot / 2 + 1) * (slot % 2 == 0 ? 1 : -1) * Radius / ((count + 1) / 2));
        if (Layout == ArrayLayout.Arc)
        {
            float angle = Mathf.PI * (slot / (float)Mathf.Max(1, count - 1) - .5f);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Radius;
        }
        bool inner = Layout == ArrayLayout.DoubleRing && slot < count / 2;
        int start = Layout == ArrayLayout.DoubleRing && !inner ? count / 2 : 0;
        var ring = new SpellRingFormation(inner ? count / 2 : count - start, inner ? Radius * .5f : Radius,
            inner ? Mathf.PI / 3f : 0, 0);
        return ring.Slot(Vector3.zero, slot - start);
    }
}

/// <summary>阵图目录只提供参数和所需的材质。查找目标、收付和绘制不读取名称。</summary>
internal sealed partial class ArrayDesign(string key, DeviceWork work, int flags, ArrayPattern pattern,
    string[] materials = null, string required = null)
{
    internal readonly string Key = key;
    internal readonly DeviceWork Work = work;
    internal readonly int Flags = flags;
    internal readonly ArrayPattern Pattern = pattern;
    internal readonly string[] Materials = materials;
    internal readonly string Required = required;

    internal static readonly ArrayDesign[] Library =
    [
        new("Gather", DeviceWork.Gather, 3, new() { Layout = ArrayLayout.Ring, Links = ArrayLinks.Spokes,
            Zone = ArrayZone.Posts, Order = ArrayOrder.Rotate, Radius = 16 }),
        new("Shield", DeviceWork.Ward, 3, new() { Layout = ArrayLayout.Ring, Links = ArrayLinks.Wheel,
            Zone = ArrayZone.Interior, Radius = 18 }),
        new("Cycle", DeviceWork.Cycle, 5, new() { Layout = ArrayLayout.Ring, Links = ArrayLinks.Wheel,
            Zone = ArrayZone.Interior, Order = ArrayOrder.Rotate, Radius = 12, Prepare = .35f },
            ArrayFocus.Cycle),
        new("Storm", DeviceWork.Cast, 4, new() { Layout = ArrayLayout.Ring, Links = ArrayLinks.Spokes,
            Zone = ArrayZone.Interior, Order = ArrayOrder.Rotate, Radius = 14, Prepare = 2f, Waves = 3,
            Interval = .42f, Failure = ArrayBreak.Closed }, required: Ink.Lightning),
        new("Circulation", DeviceWork.Gather, 6, new() { Layout = ArrayLayout.Ring, Links = ArrayLinks.Wheel,
            Zone = ArrayZone.Interior, Order = ArrayOrder.Rotate, Radius = 16, Parallel = true, Layers = 2 }),
        new("Rampart", DeviceWork.Ward, 4, new() { Layout = ArrayLayout.Ring, Links = ArrayLinks.Wheel,
            Zone = ArrayZone.Interior, Radius = 18, Parallel = true, Height = 7 }),
        new("Confluence", DeviceWork.Cycle, 5, new() { Layout = ArrayLayout.Ring, Links = ArrayLinks.Wheel,
            Zone = ArrayZone.Interior, Order = ArrayOrder.Rotate, Radius = 12,
            Steps = ArrayFocus.Cycle.Length, BurstRadius = 8, Prepare = 1.24f, Failure = ArrayBreak.Closed },
            ArrayFocus.Cycle),
        new("Tribulation", DeviceWork.Cast, 6, new() { Layout = ArrayLayout.Ring, Links = ArrayLinks.Spokes,
            Zone = ArrayZone.Interior, Order = ArrayOrder.Rotate, Radius = 14, Prepare = 2, Waves = 6,
            Targets = 3, Steps = 6, BurstRadius = 3, Interval = .28f, Failure = ArrayBreak.Closed }, required: Ink.Lightning)
    ];
}

internal static partial class InscribedDevices
{
    /// <summary>仅允许阵主已经掌握、能够离身投送且逐发可计价的攻击术。</summary>
    internal static IEnumerable<BasicSpellDefinition> Arsenal(ActorExtend owner) =>
        Projectable(owner).Where(spell => spell.Role == BasicSpellRole.Attack &&
            (SpellPort.For(spell).Results & SpellEventKind.Damage) != 0);

    /// <summary>以材料顺序从本人所学推演，缺一门就不动旧阵。</summary>
    internal static bool Arrange(ActorExtend owner, Entity item, int revision, ArrayDesign design)
    {
        if (!item.TryGetComponent(out InscribedDevice d) || d.Nodes.Length <= design.Flags ||
            design.Required != null && d.Material != design.Required) return false;
        var plan = design.Pattern.Copy();
        if (design.Materials != null)
        {
            var candidates = Arsenal(owner).ToArray();
            plan.Spells = new string[d.Nodes.Length - 1];
            for (int i = 0; i < plan.Spells.Length; i++)
            {
                var material = design.Materials[i % design.Materials.Length];
                var spell = candidates.FirstOrDefault(s => SpellV4Catalog.RecipeFor(s.Id).Material == material);
                if (spell == null) return false;
                plan.Spells[i] = spell.Id;
            }
        }
        return SetPattern(owner, item, revision, design.Work, plan, true);
    }

    /// <summary>整阵试排通过后一次替换，不免费造旗，也不重置部件计数。</summary>
    internal static bool SetPattern(ActorExtend owner, Entity item, int revision, DeviceWork work, ArrayPattern source, bool move) =>
        CommitPlan(owner, item, revision, work, source, move, null);

    /// <summary>只有确认推演才登记来源。套用现成阵图、预览与取消不登记。</summary>
    internal static bool FinalizePattern(ActorExtend owner, Entity item, int revision, DeviceWork work, ArrayPattern plan,
        Core.Knowledge.Chapter basis)
    {
        if (basis != null && !Knowledge.Scholarship.Sources(owner).Any(p => p.Key == basis.Key)) return false;
        if (!SetPattern(owner, item, revision, work, plan, plan.Layout != ArrayLayout.Free)) return false;
        Knowledge.ResearchService.Complete(owner, Knowledge.Scholarship.Drawing.Record(item), basis == null ? [] : [basis]);
        return true;
    }

    internal static bool FromDrawing(ActorExtend owner, Entity item, int revision, ArrayDrawing drawing) =>
        !item.IsNull && item.TryGetComponent(out InscribedDevice device) && device.Nodes.Length == drawing.Flags + 1 &&
        (drawing.Material == null || device.Material == drawing.Material) &&
        CommitPlan(owner, item, revision, drawing.Work, drawing.Plan, true, drawing.Offsets);

    /// <summary>研究用现有阵器核对整张图，只在副本上试排，不移动阵旗或重置战斗状态。</summary>
    internal static bool Fits(ActorExtend owner, Entity item, ArrayDrawing drawing) =>
        item.TryGetComponent(out InscribedDevice d) && d.Nodes.Length == drawing.Flags + 1 &&
        (drawing.Material == null || d.Material == drawing.Material) &&
        CommitPlan(owner, item, d.Revision, drawing.Work, drawing.Plan, true, drawing.Offsets, true);

    private static bool CommitPlan(ActorExtend owner, Entity item, int revision, DeviceWork work, ArrayPattern source,
        bool move, InscribedNode[] offsets, bool preview = false)
    {
        if (!Usable(owner, item) || pending.ContainsKey(item) || !item.TryGetComponent(out InscribedDevice d) ||
            d.Mobile || d.Owner != owner.Base.id || d.Revision != revision || Spell(item) is not { } spell ||
            !Jobs(d, spell).Contains(work) || d.Nodes.Length < 2) return false;
        var plan = source.Copy();
        plan.UnitCost = spell.Cost;
        if (!plan.Valid(d.Nodes.Length) || !plan.BindResponses(owner, work) || !plan.Compatible(work, d.Nodes.Length) ||
            plan.Steps > 0 && (plan.Spells == null ? plan.Steps != plan.Waves : plan.Steps > plan.Spells.Length)) return false;
        if (plan.Mount != ArrayMount.Fixed && (work is not (DeviceWork.Cycle or DeviceWork.Cast or DeviceWork.Lightning) ||
            plan.Zone != ArrayZone.Interior)) return false;
        if (plan.Signal != ArraySignal.Pulse && (plan.Zone == ArrayZone.Reach ||
            work is not (DeviceWork.Cast or DeviceWork.Cycle or DeviceWork.Lightning or DeviceWork.Mist or DeviceWork.Seal) ||
            plan.Signal == ArraySignal.Cross && plan.Zone is not (ArrayZone.Border or ArrayZone.Lines or ArrayZone.Interior) ||
            work == DeviceWork.Cast && spell.Role is not (BasicSpellRole.Attack or BasicSpellRole.Control))) return false;
        if (plan.Zone is ArrayZone.Interior or ArrayZone.Exterior or ArrayZone.Border && d.Nodes.Length < 4) return false;
        if (plan.Spells != null)
        {
            if (plan.Order is ArrayOrder.Centre or ArrayOrder.Nearest || work != DeviceWork.Cycle) return false;
            var known = Arsenal(owner).ToArray();
            foreach (string id in plan.Spells)
            {
                var member = known.FirstOrDefault(s => s.Id == id);
                if (member == null) return false;
                plan.UnitCost = Mathf.Max(plan.UnitCost, member.Cost);
            }
        }
        if (plan.Prepare > 0 && (work is not (DeviceWork.Cast or DeviceWork.Lightning or DeviceWork.Cycle) ||
            plan.Spells == null && spell.Role != BasicSpellRole.Attack)) return false;
        if (plan.Waves > 1 && (work is not (DeviceWork.Cast or DeviceWork.Lightning or DeviceWork.Cycle) || spell.PayOnEffect || spell.Role != BasicSpellRole.Attack || plan.Spells != null)) return false;
        bool resize = d.Pattern != null && d.Work == work && d.Pattern.SameRules(plan) &&
            plan.Layout != ArrayLayout.Free;
        if (resize && (d.Focus != null || d.Remaining > 0 || d.Momentum > 0)) return false;
        var previous = d.Field;
        if (move && plan.Layout != ArrayLayout.Free && plan.Radius > RadiusLimit(d, owner, item) + .001f) return false;
        if (offsets != null)
        {
            if (plan.Layout != ArrayLayout.Free || offsets.Length != d.Nodes.Length || offsets[0].Tile() != Vector2Int.zero) return false;
            var centre = d.Nodes[0].Tile();
            d.Nodes = offsets.Select(n => n.Shift(centre)).ToArray();
            if (d.Nodes.Any(n => !GroundCoverageV4.OpenGround(GroundCoverageV4.At(Center(n))))) return false;
        }
        d = Project(d, plan, work, move);
        if (move && plan.Layout != ArrayLayout.Free && d.Nodes.Select(node => node.Tile()).Distinct().Count() != d.Nodes.Length)
            return false;
        d.Colors = null;
        d.CastMaterial = null;
        d.Marks = null;
        d.RelayPoint = null;
        RefreshNetwork(ref d);
        if (d.Charge > d.Capacity || d.Connected != (1 << d.Nodes.Length) - 1 ||
            plan.Zone is ArrayZone.Interior or ArrayZone.Exterior or ArrayZone.Border && d.Field.Faces == 0) return false;
        if (preview) return true;
        d.Drawing = plan;
        d.DrawingWork = work;
        d.Revision++;
        if (resize)
        {
            // 仅移动旗位，原来的冷却、支出和磨损继续有效，不能用缩放抵消前摇。
            d.SupplyPath = d.ReleasePath = 0;
            d.Contact = null;
            if (previous != null) d.Field.Echoes.AddRange(previous.Echoes);
            if (d.OpensAt > Core.Performance.SimulationTime.Now) d.StartDeployment();
            item.Set(d);
            return true;
        }
        d.ResetFormation();
        d.PoolTurn = 0;
        d.PoolBackward = false;
        d.CounterId = 0;
        d.Turn = d.Outlet = 0;
        d.Backward = false;
        d.AbortWave();
        d.SupplyPath = d.ReleasePath = 0;
        d.Contact = null;
        d.StartDeployment();
        item.Set(d);
        return true;
    }
}
