using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

/// <summary>阵位相对于共同锚点的空间排列。</summary>
internal enum SwarmLayout { Ring, Wings, Spiral, Dome, Ranks, Halo, Funnel, Arc }

/// <summary>同一群法体的成形、分组和投送数据。阵位数由蓄势窗口与节拍计算。</summary>
internal sealed class SpellSwarm
{
    /// <summary>起势和离阵时的阵形。</summary>
    public SwarmLayout From = SwarmLayout.Wings, To = SwarmLayout.Ring;
    /// <summary>每份凝聚间隔、总窗口、每组放行间隔和换阵用时，单位毫秒。</summary>
    public int Beat = 120, Window = 960, Spacing = 130, Shift = 600;
    /// <summary>每拍离阵的份数和阵势半径（四分之一格）。</summary>
    public int Wave = 2, Extent = 12;
    /// <summary>将相邻阵位分派到不同敌人。</summary>
    public bool Distribute = true;

    /// <summary>同一份法体连续穿过的路径段，最后一段可以回到离手位置。</summary>
    public SpellFlightRoute[] Path = [];

    /// <summary>验证后才读取份数。</summary>
    internal int Count => 1 + Window / Beat;
    /// <summary>阵形数据只有值字段，推演时独立修改。</summary>
    internal SpellSwarm Copy()
    {
        var copy = (SpellSwarm)MemberwiseClone();
        copy.Path = (SpellFlightRoute[])Path.Clone();
        return copy;
    }

    /// <summary>独立分组共用原施放时钟，零间隔即齐发。</summary>
    internal SpellArrangement Arrange(bool ground)
    {
        if (Beat is < 50 or > 1500 || Window < Beat || Window > 6000 || Count > 96 || Wave is < 1 or > 96 ||
            Spacing is < 0 or > 1200 || (Count - 1) / Wave * Spacing > 6000 || Shift is < 240 or > 2200 ||
            Extent is < 4 or > 40 || (uint)From > (uint)SwarmLayout.Arc || (uint)To > (uint)SwarmLayout.Arc)
            throw new System.IO.InvalidDataException("阵位、变阵或放行时间超限");
        if (Path == null || Path.Length > 4 || ground && Path.Length != 0)
            throw new System.IO.InvalidDataException("地面阵位不使用离手轨迹");
        for (int i = 0; i < Path.Length; i++)
            if ((uint)Path[i] > (uint)SpellFlightRoute.Return || Path[i] == SpellFlightRoute.Return && i != Path.Length - 1)
                throw new System.IO.InvalidDataException("只有末段能回到原位");
        var slots = new SpellSlot[Count];
        for (int i = 0; i < slots.Length; i++)
        {
            int delay = i / Wave * Spacing;
            slots[i] = new SpellSlot(0, 0, 0, delay);
        }
        return new SpellArrangement { Slots = slots, Mode = ground ? SpellArrangementMode.Spread : SpellArrangementMode.Ring,
            RingRadius = Extent * .25f, Independent = ground };
    }

    /// <summary>按归一化时间找到当前段，分段交接共用同一位置，往返段在终点回收。</summary>
    internal Vector3 Travel(in CastStep step, float age, float duration, float side)
    {
        float portion = duration / Path.Length;
        int index = Mathf.Min(Path.Length - 1, (int)(age / portion));
        float local = age - portion * index;
        Vector3 start = step.Origin;
        Vector3 end = step.Aim;
        if (Path[index] == SpellFlightRoute.Return && index > 0)
            return SpellFlight.At(SpellFlightRoute.Flank, end, start, default, -step.Forward, local, portion, side);
        int legs = Path.Length > 1 && Path[Path.Length - 1] == SpellFlightRoute.Return ? Path.Length - 1 : Path.Length;
        Vector3 a = Vector3.Lerp(start, end, index / (float)legs);
        Vector3 b = Vector3.Lerp(start, end, (index + 1f) / legs);
        if (Path[index] == SpellFlightRoute.Native) return Vector3.Lerp(a, b, local / portion);
        return SpellFlight.At(Path[index], a, b, default, step.Forward, local, portion, index % 2 == 0 ? side : -side);
    }

    // 只在编译配方时计算，战斗中只读。草稿不保存阵位数组。
    private Vector3[] initial, final;

    internal void Prepare(bool parallel)
    {
        int count = Count;
        initial = new Vector3[count];
        final = new Vector3[count];
        if (parallel) Parallel.For(0, count, Fill);
        else for (int index = 0; index < count; index++) Fill(index);

        void Fill(int i)
        {
            initial[i] = Slot(From, i, count);
            final[i] = From == To ? initial[i] : Slot(To, i, count);
        }
    }

    private static Vector3 Slot(SwarmLayout layout, int i, int count)
    {
        float t = (i + .5f) / count;
        float side = (i % 2 == 0 ? -1f : 1f) * ((i / 2 + .5f) / ((count + 1) / 2));
        float turn = layout is SwarmLayout.Ring or SwarmLayout.Halo ? t * 2f * Mathf.PI : i * 2.399963f;
        float radius = Mathf.Sqrt(t);
        float x = Mathf.Cos(turn), y = Mathf.Sin(turn);
        switch (layout)
        {
            case SwarmLayout.Wings: return new(side, -.25f - Mathf.Abs(side) * .6f, Mathf.Abs(side) * .7f);
            case SwarmLayout.Spiral: return new(x * radius, y * radius, t * .6f);
            case SwarmLayout.Dome: return new(x * radius, y * radius, Mathf.Sqrt(1f - t));
            case SwarmLayout.Ranks:
                int columns = Mathf.CeilToInt(Mathf.Sqrt(count));
                return new((i % columns + .5f) * 2f / columns - 1f, (i / columns + .5f) * 2f / columns - 1f, .2f);
            case SwarmLayout.Halo: return new(x, y, 0f);
            case SwarmLayout.Funnel: return new(t * x, t * y, t);
            case SwarmLayout.Arc: return new(Mathf.Cos(t * Mathf.PI), -Mathf.Sin(t * Mathf.PI), .25f);
            default: return new(x, y, .12f);
        }
    }

    /// <summary>位置只与本次施放的时间和方向有关，同一配方可以跨场景同时使用。</summary>
    internal Vector3 Offset(int i, float age, Vector2 forward, bool ground = false)
    {
        float change = Mathf.SmoothStep(0f, 1f, (age - .15f) / (Shift * .001f));
        Vector3 local = change >= 1f || From == To ? Turn(To, final[i]) :
            Vector3.LerpUnclamped(Turn(From, initial[i]), Turn(To, final[i]), change);
        local *= Extent * .25f;
        return (Vector3)(forward * local.y + new Vector2(-forward.y, forward.x) * local.x) +
            Vector3.forward * (ground ? 0f : local.z);

        Vector3 Turn(SwarmLayout layout, Vector3 point)
        {
            if (layout is SwarmLayout.Wings or SwarmLayout.Ranks or SwarmLayout.Arc) return point;
            float phase = layout is SwarmLayout.Ring or SwarmLayout.Halo ? age * SpellRingFormation.AngularSpeed : age;
            float sin = Mathf.Sin(phase), cos = Mathf.Cos(phase);
            float x = point.x * cos - point.y * sin, y = point.y * cos + point.x * sin;
            return layout == SwarmLayout.Halo ? new(x, -.45f + y * .35f, .63f + .58f * y) : new(x, y, point.z);
        }
    }
}
