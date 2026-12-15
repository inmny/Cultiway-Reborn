using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

/// <summary>一个阵位的相对位置、放招时点和本份作用比例。</summary>
internal readonly struct SpellSlot
{
    /// <summary>沿施放朝向偏移，路线用起终点间的千分数。</summary>
    public readonly int Forward;
    /// <summary>相对施放朝向的横向偏移。</summary>
    public readonly int Side;
    /// <summary>阵位朝向偏转的角度。</summary>
    public readonly int Turn;
    /// <summary>离第一拍出手经过的毫秒数。</summary>
    public readonly int Delay;
    /// <summary>该份法术得到的作用百分比。</summary>
    public readonly int Power;
    /// <summary>运行时已按真实地面确定的位置，存档只保存编排规律。</summary>
    internal readonly Vector2? GroundPoint;

    /// <summary>字段与游戏的存档格式一致，读回时恢复同一份阵位。</summary>
    [JsonConstructor]
    internal SpellSlot(int forward, int side, int turn, int delay, int power = 100)
    {
        Forward = forward;
        Side = side;
        Turn = turn;
        Delay = delay;
        Power = power;
        GroundPoint = null;
    }

    /// <summary>落区确定后只替换位置，原阵位的朝向和节拍照用。</summary>
    internal SpellSlot(in SpellSlot source, Vector2 groundPoint)
        : this(source.Forward, source.Side, source.Turn, source.Delay, source.Power) => GroundPoint = groundPoint;
}

/// <summary>共用排程可以摆独立阵位、分配原地作用或串起实际路线。</summary>
internal enum SpellArrangementMode { Tempo, Spread, Pulse, Route, Ring }

/// <summary>原阵形之外，独立地面术可以按地块或已确认的实伤点来排阵。</summary>
internal enum SpellGroundPattern { Native, Even, Scatter, HitSites }

/// <summary>已定下来的阵位和时点。地面偏移以四分之一格计，时点以毫秒计。</summary>
internal sealed class SpellArrangement
{
    /// <summary>决定阵位坐标和人物归属的方式。</summary>
    public SpellArrangementMode Mode;
    /// <summary>同拍的阵位相邻，第一拍的时点是零。</summary>
    public SpellSlot[] Slots = [];
    /// <summary>混合法体各保留自己的施放与结果，按同一批里的实际序号取位。</summary>
    internal int FirstSlot;
    /// <summary>按出手时间排序后的原始序号。原术每组只有一份时省略。</summary>
    private int[] volleyOrder;
    /// <summary>原术一组的份数。组内时差、扇角和纵深单独保留。</summary>
    internal int VolleySize { get; private set; } = 1;

    /// <summary>外层决定哪几组一起出手。组内沿用原术的时差，交错时按先后再按原序排定。</summary>
    internal void ExpandVolleys(SpellRecipe basis)
    {
        if (basis.Count == 1) return;
        if (basis.Count > SpellSwarm.MaxParts / Slots.Length)
            throw new System.IO.InvalidDataException("展开原术后法体数量超过整阵上限");
        VolleySize = basis.Count;
        int gap = Mathf.RoundToInt(basis.Interval * 1000f);
        int count = Slots.Length * VolleySize;
        volleyOrder = new int[count];
        for (int i = 0; i < count; i++) volleyOrder[i] = i;
        int Time(int i) => Slots[i / VolleySize].Delay + i % VolleySize * gap;
        System.Array.Sort(volleyOrder, (left, right) =>
        {
            int order = Time(left).CompareTo(Time(right));
            return order != 0 ? order : left.CompareTo(right);
        });
        var expanded = new SpellSlot[count];
        for (int i = 0; i < count; i++)
        {
            int at = Time(volleyOrder[i]);
            if (at > 6000) throw new System.IO.InvalidDataException("原术最后一发超过放行时限");
            expanded[i] = new SpellSlot(0, 0, 0, at);
        }
        Slots = expanded;
    }

    /// <summary>不同成员共用时刻表。每个成员的扇角与分叉仍按本术的组内份数计算。</summary>
    internal void UseSchedule(SpellSlot[] slots, int[] indices, int count)
    {
        Slots = slots;
        volleyOrder = indices;
        VolleySize = count;
    }

    /// <summary>原术的组内编号用于读取各份轨迹，阵位编号仍用于接续、绘制和去重。</summary>
    internal int Member(int index) => volleyOrder == null ? 0 : volleyOrder[index] % VolleySize;

    /// <summary>单次术的准备时间调整，以毫秒计。</summary>
    public int Preparation = 0;
    /// <summary>法术脱手后可自行布置后续阵位。</summary>
    public bool Independent;
    /// <summary>环阵普通阵位与人物的最小间隔，实际还会考虑形体宽度。</summary>
    internal float RingRadius;
    /// <summary>按拍均分同一份作用总量。</summary>
    internal bool EvenShares;
    /// <summary>借前招地面时采用的排布方式，由已学编排提供。</summary>
    internal SpellGroundPattern GroundPattern;

    /// <summary>把阵位转换为这一次施放的瞄点和朝向。</summary>
    internal CastAim Aim(in CastAim aim, SpellSlot slot)
    {
        Vector3 target = slot.GroundPoint is { } point ? point : Mode == SpellArrangementMode.Route
            ? Vector3.LerpUnclamped(aim.Source, aim.Target, slot.Forward * .001f) + (Vector3)(aim.Side * (slot.Side * .25f))
            : aim.Target + (Vector3)((aim.Forward * slot.Forward + aim.Side * slot.Side) * .25f);
        if (slot.Turn == 0) return new CastAim(aim.Source, target, aim.Forward, aim.TargetId);
        Quaternion turn = Quaternion.AngleAxis(slot.Turn, Vector3.forward);
        Vector3 turnedTarget = Independent ? target : aim.Source + turn * (target - aim.Source);
        return new CastAim(aim.Source, turnedTarget, turn * (Vector3)aim.Forward, aim.TargetId);
    }
}
