using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Crafting;

internal sealed partial class ArrayPattern
{
    /// <summary>推演预览与真正落位使用相同的格心和小数偏移。</summary>
    internal InscribedNode[] Place(InscribedNode[] source)
    {
        var nodes = (InscribedNode[])source.Clone();
        if (Layout == ArrayLayout.Free) return nodes;
        var centre = InscribedDevices.Center(nodes[0]);
        for (int i = 1; i < nodes.Length; i++)
            nodes[i] = InscribedNode.At(centre + Offset(i - 1, nodes.Length - 1));
        return nodes;
    }

    /// <summary>组合约束看实际装上的能力。没有对应部件时不接受空转的参数。</summary>
    internal bool Compatible(DeviceWork work, int nodes)
    {
        bool ward = Guard || work == DeviceWork.Ward;
        bool gather = Pool || work == DeviceWork.Gather;
        if (gather && Order == ArrayOrder.Centre && !Parallel || Pool && work == DeviceWork.Gather || Guard && work == DeviceWork.Ward ||
            Parallel && !ward && !gather || Layers > 0 && !gather ||
            ward && (Parallel || Height > 0) && Zone != ArrayZone.Interior ||
            Height > 0 && !Parallel || Signal == ArraySignal.Counter && (!ward || work != DeviceWork.Cast) ||
            Targets > 0 && work != DeviceWork.Cast ||
            Steps > 0 && (BurstRadius <= 0 || work is not (DeviceWork.Cast or DeviceWork.Cycle or DeviceWork.Lightning)))
            return false;
        if (LinkHits && (Spells == null || Steps != Spells.Length || Order != ArrayOrder.Rotate)) return false;
        if (Combines && (Mount != ArrayMount.Fixed || Waves != 1 || Zone != ArrayZone.Interior ||
            Failure != ArrayBreak.Closed || Signal != ArraySignal.Pulse || Order != ArrayOrder.Rotate ||
            Spells.Any(string.IsNullOrEmpty) || !ArrayFocus.Accepts(this))) return false;
        if (Targets > 0 && (Zone != ArrayZone.Interior || Signal != ArraySignal.Pulse || Mount != ArrayMount.Fixed))
            return false;
        if (Parallel && Layers > 0 && nodes - 1 < 2 * (Layers + 1)) return false;
        if (Height > 0 && nodes < 5 || Targets > 0 && nodes - 1 < 2 * Targets) return false;
        return true;
    }

    /// <summary>大小不改变组合本身。换术、换阵务和改动发力节奏都要重新布阵。</summary>
    internal bool SameRules(ArrayPattern other) =>
        Layout == other.Layout && Links == other.Links && Zone == other.Zone && Order == other.Order &&
        Signal == other.Signal && Failure == other.Failure && Mount == other.Mount && Pool == other.Pool &&
        Guard == other.Guard && LinkHits == other.LinkHits && Waves == other.Waves && Parallel == other.Parallel && Layers == other.Layers &&
        Height == other.Height && Targets == other.Targets && Steps == other.Steps && BurstRadius == other.BurstRadius &&
        Prepare == other.Prepare && Interval == other.Interval &&
        (Responses == null ? other.Responses == null : other.Responses != null && Responses.SequenceEqual(other.Responses)) &&
        (Spells == null ? other.Spells == null : other.Spells != null && Spells.SequenceEqual(other.Spells));
}

internal sealed partial class ArrayDesign
{
    /// <summary>由组合反查图名，只用于说明，换大小与同类术不改名称。判断不参与付费或施法。</summary>
    internal static ArrayDesign Identify(DeviceWork work, ArrayPattern plan, int flags, string material)
    {
        foreach (var design in Library)
        {
            if (design.Work != work || flags < design.Flags || design.Required != null && design.Required != material)
                continue;
            var sample = design.Pattern.Copy();
            if (design.Materials != null)
            {
                if (plan.Spells == null || plan.Spells.Where((id, i) => id == null ||
                    SpellV4Catalog.RecipeFor(id)?.Material != design.Materials[i % design.Materials.Length]).Any()) continue;
                sample.Spells = plan.Spells;
            }
            if (sample.SameRules(plan)) return design;
        }
        return null;
    }
}

internal static partial class InscribedDevices
{
    /// <summary>在副本上布点并检查真实阵路。预览与确认都从这里得到旗位和连线。</summary>
    internal static InscribedDevice Project(InscribedDevice d, ArrayPattern plan, DeviceWork work, bool move = true)
    {
        d.Pattern = plan;
        d.Work = work;
        if (move) d.Nodes = plan.Place(d.Nodes);
        d.Parents = new int[d.Nodes.Length];
        d.Field = new ArrayField(d.Nodes);
        d.Connected = Network(d);
        return d;
    }

    /// <summary>沿用旧阵的二十四格可用范围。向外扩展时看实装导灵能力、刻印品质与阵主修为。</summary>
    internal static float RadiusLimit(InscribedDevice d, ActorExtend owner, Entity item)
    {
        float capacity = Reach;
        for (int i = 1; i < d.Nodes.Length; i++)
        {
            var part = d.Conductor(i);
            capacity += part.Conduction * Mathf.Sqrt(part.Units);
        }
        float skill = 1 + Mathf.Clamp(owner.GetPowerLevel(), 0, 10) * .1f;
        return Mathf.Clamp(capacity * skill * MaterialWorkshop.InscriptionScale(item), 24, ArrayPattern.MaxRadius);
    }

    /// <summary>供能与聚灵共用每一跳的路损。十六格之内依旧损耗一成，长线按实际长度继续衰减。</summary>
    internal static float Efficiency(in InscribedDevice d, int index)
    {
        float result = 1f;
        for (int i = index; i > 0; i = d.Parents[i])
        {
            float length = d.Field == null ? 0 : Vector2.Distance(d.Field.Points[i], d.Field.Points[d.Parents[i]]);
            result *= SpiritFlow.Efficiency(length);
        }
        return result;
    }

    /// <summary>副阵务共用储灵、实际磨损与反应记录，不能挤掉主术的冷却和轮转位置。</summary>
    private static void AssistBranch(ref InscribedDevice d, int flag, float cost, double now)
    {
        var before = d;
        Commit(ref d, flag, cost, now);
        if (d.Work == DeviceWork.Ward && cost > 0) return;
        if (cost == 0)
        {
            d.PoolTurn = flag;
            d.PoolBackward = flag == d.Nodes.Length - 1 || flag != 1 && before.PoolBackward;
        }
        d.NextAt = before.NextAt;
        d.Turn = before.Turn;
        d.Backward = before.Backward;
        if (cost > 0) return;
        d.LastRelease = before.LastRelease;
        d.ReleasePath = before.ReleasePath;
        d.Outlet = before.Outlet;
        d.Contact = before.Contact;
    }

    /// <summary>同一次真实承压只记录一个来源。反击仍受原术射程、储灵和阵路限制。</summary>
    private static void RespondTo(ref InscribedDevice d, long attacker, double now)
    {
        if (attacker <= 0 || attacker == d.Owner || d.Pattern?.Signal != ArraySignal.Counter || d.Remaining != 0) return;
        d.CounterId = attacker;
        d.CounterUntil = now + 2;
    }
}
