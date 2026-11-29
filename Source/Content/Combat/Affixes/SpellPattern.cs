using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cultiway.Content.Combat.Affixes;

/// <summary>决定同组多个位置怎样排在锁定方向上。</summary>
public enum SpellPatternLayout { Line, Across, Arc, Ring, Grid, Zigzag }

/// <summary>决定各位置分到哪一拍。</summary>
public enum SpellPatternOrder { Together, Forward, Reverse, Inward, Outward }

/// <summary>指定时序要对齐的阶段。</summary>
public enum SpellPatternPhase { Release, Effect }

/// <summary>选择基础术、逐段路线或城区尺度。</summary>
public enum SpellPatternDelivery { Native, Route, District }

/// <summary>从施术者、展开的翼位、阵位两侧或阵位本身发出作用。</summary>
public enum SpellPatternOrigin { Caster, Spread, Flanks, Position }

/// <summary>连续前沿沿扇区内的连通地面走，或从中心沿半径推出。</summary>
public enum SpellPatternFront { None, Sector, Radial }

/// <summary>同一对象可由各份独立作用，或在整次施放中只作用一次。</summary>
public enum SpellPatternOverlap { Independent, Once, Merge }

/// <summary>受各基础术实际支持的后续作用。</summary>
public enum SpellPatternFollowup { None, Burn, Jump, WindTrace, FireTrail }

/// <summary>独立选择阵位的受术人，或允许多个阵位选中同一个人。</summary>
public enum SpellPatternSelection { Distinct, Focus }

/// <summary>同类护甲保持原状，或让后续有效施术延长保护。</summary>
public enum SpellPatternStatus { Keep, Extend }

/// <summary>可由配置或创法入口交入的一组词条。主位用从一开始的位置编号。</summary>
public sealed class SpellPattern
{
    /// <summary>稳定配方编号、技能栏显示名称和基础术编号。</summary>
    public string Id, Name, Spell;

    /// <summary>份数、排列、出手次序和对齐的阶段。</summary>
    public int Count = 1;
    public SpellPatternLayout Layout;
    public SpellPatternOrder Order;
    public SpellPatternPhase? Phase;

    /// <summary>相邻间距、侧向偏移，以及相邻两拍的秒数。</summary>
    public float Spacing = 2f, Width, Interval = .24f;

    /// <summary>格阵横向间距使用独立值。环阵可分成多圈径向展开。</summary>
    public float? AcrossSpacing;
    public int Rings = 1;

    /// <summary>普通份和主位的大小。主位也可另用一个作用量倍率。</summary>
    public float Scale = 1f, PrimaryScale = 1f, PrimaryPower = 1f;
    public int[] Primary;

    /// <summary>巨相的外观倍率，以及主位在此基础上的外观倍率。</summary>
    public float VisualScale = 1f, PrimaryVisualScale = 1f;

    /// <summary>从起效到达目标外观的秒数。零表示直接使用目标倍率。</summary>
    public float VisualGrowth;

    /// <summary>是否先显示整组前兆，以及如何投送和结算重叠。</summary>
    public bool Prelude;
    public SpellPatternDelivery Delivery;
    public SpellPatternOverlap Overlap;
    public SpellPatternFollowup Followup;
    /// <summary>一次实际扣血后，将短时灼烧附在人身上。</summary>
    public bool ScorchOnHit;
    public SpellPatternSelection Selection;
    public SpellPatternStatus Status;

    /// <summary>城区发端、地面走法和附加的浅水导通。</summary>
    public SpellPatternOrigin Origin;
    public SpellPatternFront Front;
    public bool Conduct;

    /// <summary>从真实结果接上后续配方，可把仅用于接续的配方从技能栏隐藏。</summary>
    public SpellTrigger[] Triggers;
    public bool Hidden;

    /// <summary>让原本只作用于自己的护甲术选择友军。</summary>
    public bool Transfer;

    /// <summary>各位置搜索敌人的距离。零使用默认距离。</summary>
    public float TargetRadius;

    /// <summary>冻结调用方的配方，避免编辑影响已经登记的施放。</summary>
    internal SpellPattern Copy()
    {
        var copy = (SpellPattern)MemberwiseClone();
        copy.Primary = Primary?.ToArray();
        copy.Triggers = Triggers?.Select(rule => rule.Copy()).ToArray();
        return copy;
    }

    /// <summary>先核对数值和枚举，再交给基础术核对组合。</summary>
    internal bool HasValidParameters() =>
        !string.IsNullOrWhiteSpace(Id) && Id.Length <= 64 &&
        Id.All(character => character is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '.') &&
        !string.IsNullOrWhiteSpace(Name) && Count is >= 1 and <= 16 &&
        Spacing is >= .4f and <= 8f && (!AcrossSpacing.HasValue || AcrossSpacing.Value is >= .4f and <= 8f) &&
        Rings is >= 1 and <= 4 && Width is >= 0f and <= 12f && Interval is >= 0f and <= 1.5f &&
        Scale is >= .5f and <= 2f && PrimaryScale is >= .5f and <= 2f && Scale * PrimaryScale is >= .5f and <= 2f &&
        VisualScale >= 1f && PrimaryVisualScale >= 1f && VisualGrowth >= 0f &&
        !float.IsInfinity(128f * VisualScale * PrimaryVisualScale) && !float.IsInfinity(VisualGrowth) &&
        PrimaryPower is >= .5f and <= 2f && TargetRadius is >= 0f and <= 8f &&
        Enum.IsDefined(typeof(SpellPatternLayout), Layout) && Enum.IsDefined(typeof(SpellPatternOrder), Order) &&
        (!Phase.HasValue || Enum.IsDefined(typeof(SpellPatternPhase), Phase.Value)) &&
        Enum.IsDefined(typeof(SpellPatternDelivery), Delivery) &&
        Enum.IsDefined(typeof(SpellPatternOrigin), Origin) && Enum.IsDefined(typeof(SpellPatternFront), Front) &&
        Enum.IsDefined(typeof(SpellPatternOverlap), Overlap) && Enum.IsDefined(typeof(SpellPatternFollowup), Followup) &&
        Enum.IsDefined(typeof(SpellPatternSelection), Selection) && Enum.IsDefined(typeof(SpellPatternStatus), Status) &&
        (Primary == null || Primary.All(index => index >= 1 && index <= Count) &&
            Primary.Distinct().Count() == Primary.Length);

    /// <summary>按实际阵位决定巨相大小。</summary>
    internal float Appearance(SpellPatternSlot slot) => VisualScale * (slot.Primary ? PrimaryVisualScale : 1f);

    /// <summary>可由已确认的地面接触建立的持续作用。</summary>
    internal GroundHazardAffix GroundHazard => Followup switch
    {
        SpellPatternFollowup.Burn => GroundHazardAffix.Burning,
        SpellPatternFollowup.FireTrail => GroundHazardAffix.FireTrail,
        _ => null
    };

    /// <summary>在世界坐标上排好位置，再独立计算生效拍次并分配主次。</summary>
    internal SpellPatternSlot[] Arrange(Vector2 source, Vector2 anchor, Vector2 forward, bool self = false)
    {
        var result = new SpellPatternSlot[Count];
        Vector2 side = new(-forward.y, forward.x);
        int[] gridRings = Layout == SpellPatternLayout.Grid && Order is SpellPatternOrder.Inward or SpellPatternOrder.Outward
            ? Enumerable.Range(0, Count).Select(GridDistance).Distinct().OrderBy(distance => distance).ToArray()
            : null;
        for (int index = 0; index < Count; index++)
        {
            Vector2 offset = Offset(index);
            Vector2 point = self ? source : anchor + forward * offset.x + side * offset.y;
            if (Delivery == SpellPatternDelivery.Route)
            {
                float progress = (index + 1f) / Count;
                float bend = Layout == SpellPatternLayout.Zigzag && index % 2 != 0 ? -1f : 1f;
                float offsetWidth = Layout == SpellPatternLayout.Line ? 0f : Width;
                point = Vector2.Lerp(source, anchor, progress) + side * (bend * offsetWidth * Mathf.Sin(Mathf.PI * progress));
            }
            bool primary = Primary?.Contains(index + 1) == true;
            result[index] = new SpellPatternSlot(index, point, Beat(index, gridRings) * Interval,
                Scale * (primary ? PrimaryScale : 1f), primary ? PrimaryPower : 1f, primary);
        }
        return result;
    }

    /// <summary>排列从锁定的局部方向计算，间距按相邻位置量。</summary>
    private Vector2 Offset(int index)
    {
        float step = (index - (Count - 1) * .5f) * Spacing;
        if (Count == 1) return Vector2.zero;
        switch (Layout)
        {
            case SpellPatternLayout.Across: return new Vector2(0f, step);
            case SpellPatternLayout.Arc:
                float relative = 2f * index / (Count - 1) - 1f;
                return new Vector2(Width * (1f - relative * relative), step);
            case SpellPatternLayout.Ring:
                int ring = Ring(index, out int at);
                int size = RingSize(ring);
                float angle = at * (2f * Mathf.PI / size);
                float radius = .5f * Spacing / Mathf.Sin(Mathf.PI / RingSize(0)) + ring * Spacing;
                return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            case SpellPatternLayout.Grid:
                int columns = Mathf.CeilToInt(Mathf.Sqrt(Count));
                int rows = Mathf.CeilToInt(Count / (float)columns);
                int row = index / columns;
                int rowLength = Math.Min(columns, Count - row * columns);
                return new Vector2((row - (rows - 1) * .5f) * Spacing,
                    (index % columns - (rowLength - 1) * .5f) * (AcrossSpacing ?? Spacing));
            case SpellPatternLayout.Zigzag:
                return new Vector2(step, Width * Mathf.Sin(index * 1.67f));
            default: return new Vector2(step, 0f);
        }
    }

    /// <summary>格阵按距离分圈，等距位置分在同一拍。</summary>
    private int GridDistance(int index) => Mathf.RoundToInt(100f * Offset(index).sqrMagnitude);

    /// <summary>按圈分配数量，余下的点从最内圈起分配。</summary>
    private int RingSize(int ring) => Count / Rings + (ring < Count % Rings ? 1 : 0);

    /// <summary>取得第几个阵位所在的圈和圈内编号。</summary>
    private int Ring(int index, out int position)
    {
        int ring = 0;
        while (index >= RingSize(ring)) index -= RingSize(ring++);
        position = index;
        return ring;
    }

    /// <summary>两端向中间和从中间扩散对称排拍，偶数列也保持成对。</summary>
    private int Beat(int index, int[] gridRings)
    {
        if (gridRings != null)
        {
            int ring = Array.IndexOf(gridRings, GridDistance(index));
            return Order == SpellPatternOrder.Inward ? gridRings.Length - 1 - ring : ring;
        }
        if (Layout == SpellPatternLayout.Ring && Order is SpellPatternOrder.Inward or SpellPatternOrder.Outward)
        {
            int ring = Ring(index, out _);
            return Order == SpellPatternOrder.Inward ? Rings - 1 - ring : ring;
        }
        int edge = Math.Min(index, Count - 1 - index);
        return Order switch
        {
            SpellPatternOrder.Forward => index,
            SpellPatternOrder.Reverse => Count - 1 - index,
            SpellPatternOrder.Inward => edge,
            SpellPatternOrder.Outward => (Count - 1) / 2 - edge,
            _ => 0
        };
    }
}

/// <summary>同一配方里的一个真实位置及其作用倍率。</summary>
internal readonly struct SpellPatternSlot(int index, Vector2 point, float delay, float scale, float power, bool primary)
{
    internal readonly int Index = index;
    internal readonly Vector2 Point = point;
    internal readonly float Delay = delay, Scale = scale, Power = power;
    internal readonly bool Primary = primary;
}

/// <summary>按整次施放记录已作用对象，并为实际指定的首目标保留位置。</summary>
internal sealed class SpellPatternTargets(IEnumerable<long> reserved)
{
    private readonly HashSet<long> first = new(reserved);
    private readonly HashSet<long> affected = new();

    /// <summary>已受作用的对象不再重复，跳闪也不会抢占已安排的首目标。</summary>
    internal bool CanAffect(long target, bool branch = false) =>
        !affected.Contains(target) && (!branch || !first.Contains(target));

    /// <summary>只在实际作用受理后记入。</summary>
    internal void Mark(long target) => affected.Add(target);
}
