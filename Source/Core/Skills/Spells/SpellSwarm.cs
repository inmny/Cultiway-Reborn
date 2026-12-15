using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

/// <summary>阵位相对于共同锚点的空间排列。</summary>
internal enum SwarmLayout { Ring, Wings, Spiral, Dome, Ranks, Halo, Funnel, Arc }

/// <summary>离阵后的相对位置规则。原有轨迹由各成员独立推进。</summary>
internal enum SwarmBond { Independent, Converge, Train, Enclose, Wheel }

/// <summary>同一群法体的成形、分组和投送数据。阵位数由蓄势窗口与节拍计算。</summary>
internal sealed class SpellSwarm
{
    /// <summary>展开组内各份后，一次最多允许的法体数。</summary>
    internal const int MaxParts = 96;
    /// <summary>起势和离阵时的阵形。</summary>
    public SwarmLayout From = SwarmLayout.Wings, To = SwarmLayout.Ring;
    /// <summary>每份凝聚间隔、总窗口、每组放行间隔和换阵用时，单位毫秒。</summary>
    public int Beat = 120, Window = 960, Spacing = 130, Shift = 600;
    /// <summary>每拍离阵的份数和阵势半径（四分之一格）。</summary>
    public int Wave = 2, Extent = 12;
    /// <summary>将相邻阵位分派到不同敌人。</summary>
    public bool Distribute = true;

    /// <summary>未耗尽的法体还能回阵再出的轮数。零按原投送执行。</summary>
    public int Returns;
    /// <summary>同批成员共用的空间关系。</summary>
    public SwarmBond Bond;
    /// <summary>需要在飞行中继续维护阵位和余力。</summary>
    internal bool Guided => Returns > 0 || Bond != SwarmBond.Independent;
    /// <summary>同一份法体连续穿过的路径段，最后一段可以回到离手位置。</summary>
    public SpellFlightRoute[] Path = [];

    /// <summary>验证后才读取份数。</summary>
    internal int Count => bodyCount > 0 ? bodyCount : 1 + Window / Beat;
    /// <summary>已有器身和投影占用确切阵位，创法资料按窗口计算。</summary>
    private int bodyCount;
    /// <summary>由器物供给的份数跟随实际挂点。</summary>
    internal bool FromBody => bodyCount > 0;
    /// <summary>阵形数据只有值字段，推演时独立修改。</summary>
    internal SpellSwarm Copy()
    {
        var copy = (SpellSwarm)MemberwiseClone();
        copy.Path = (SpellFlightRoute[])Path.Clone();
        return copy;
    }

    /// <summary>外部载体提供已有的实物或投影数，间隔只控制放行，不再生成额外份数。</summary>
    internal static SpellSwarm ForBodies(int count, SwarmLayout from, int wave, int spacing, int shift)
    {
        if (count < 1 || count > MaxParts || wave < 1 || spacing < 0 || shift < 1)
            throw new System.ArgumentOutOfRangeException(nameof(count));
        var swarm = new SpellSwarm
        {
            From = from, To = SwarmLayout.Ring, Wave = wave, Spacing = spacing, Shift = shift,
            bodyCount = count, Distribute = false
        };
        swarm.PrepareSlots(count);
        return swarm;
    }

    /// <summary>将不同种类的单体放入同一次候发。复制配方，保留原运动、接触和结果。</summary>
    internal SpellRecipe Assign(SpellRecipe basis, int? index = null)
    {
        if (!FromBody || basis.Count != 1 || basis.Arrangement != null || index is { } slot && (uint)slot >= (uint)Count)
            throw new System.ArgumentException("混合阵位需要独立的单份法体");
        SpellRecipe recipe = basis.Copy();
        recipe.Swarm = this;
        recipe.Windup = Mathf.Max(recipe.Windup, .15f + Shift * .001f);
        recipe.Count = index.HasValue ? 1 : Count;
        recipe.Arrangement = Timetable(false, index ?? 0, recipe.Count);
        return recipe;
    }

    /// <summary>同拍放行的法体共享相同的偏移时间。</summary>
    internal int Delay(int index) => SpellReleaseCadence.BatchDelay(index, Wave, Spacing);

    /// <summary>独立分组共用原施放时钟，零间隔即齐发。</summary>
    internal SpellArrangement Arrange(bool ground)
    {
        if (Beat is < 50 or > 1500 || Window < Beat || Window > 6000 || Count > MaxParts || Wave is < 1 or > 96 ||
            Spacing is < 0 or > 1200 || (Count - 1) / Wave * Spacing > 6000 || Shift is < 240 or > 2200 ||
            Extent is < 4 or > 40 || (uint)From > (uint)SwarmLayout.Arc || (uint)To > (uint)SwarmLayout.Arc)
            throw new System.IO.InvalidDataException("阵位、变阵或放行时间超限");
        if (Path == null || Path.Length > 4 || ground && Path.Length != 0)
            throw new System.IO.InvalidDataException("地面阵位不使用离手轨迹");
        for (int i = 0; i < Path.Length; i++)
            if ((uint)Path[i] > (uint)SpellFlightRoute.Return || Path[i] == SpellFlightRoute.Return && i != Path.Length - 1)
                throw new System.IO.InvalidDataException("只有末段能回到原位");
        return Timetable(ground, 0, Count);
    }

    /// <summary>同类法体整批排程，异类法体各领取自己的一段。</summary>
    private SpellArrangement Timetable(bool ground, int first, int count)
    {
        var slots = new SpellSlot[count];
        for (int i = 0; i < slots.Length; i++) slots[i] = new SpellSlot(0, 0, 0, Delay(first + i));
        return new SpellArrangement { Slots = slots, FirstSlot = first,
            Mode = ground ? SpellArrangementMode.Spread : SpellArrangementMode.Ring,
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
        PrepareSlots(Count, parallel);
    }

    /// <summary>法术、器身和临时投影按最终实际份数准备两端的坐标。</summary>
    internal void PrepareSlots(int count, bool parallel = false)
    {
        initial = new Vector3[count];
        final = new Vector3[count];
        if (parallel) Parallel.For(0, count, Fill);
        else for (int index = 0; index < count; index++) Fill(index);

        void Fill(int i)
        {
            initial[i] = Slot(From, i, count);
            final[i] = From == To ? initial[i] : Slot(To, i, count);
            // 器物已经提供了真实离地高度，水平环阵直接经过挂点。
            if (FromBody && From == SwarmLayout.Ring) initial[i].z = 0f;
            if (FromBody && To == SwarmLayout.Ring) final[i].z = 0f;
        }
    }

    /// <summary>同一份姿态同时用于候发时的可见模型和实际离手点。</summary>
    internal SpellLaunchPose Sample(Vector3 anchor, Vector3 origin, Vector2 forward, int index, float age,
        float radius)
    {
        float progress = Mathf.SmoothStep(0f, 1f, age / SpellRingFormation.FormSeconds);
        Vector3 offset = Relative(index, age, forward) * radius;
        Vector3 next = Relative(index, age + .01f, forward) * radius;
        return new SpellLaunchPose(Vector3.LerpUnclamped(origin, anchor + offset, progress),
            (next - offset) * (progress * 100f), offset.y > .06f);
    }

    /// <summary>持续阵的回收位置由活动空位决定。成阵时平滑接到同一个实际位置。</summary>
    internal Vector3 Join(Vector3 anchor, Vector3 origin, int index, float age, float radius, Vector3 station)
    {
        float change = Mathf.SmoothStep(0f, 1f, (age - .15f) / (Shift * .001f));
        float open = Mathf.SmoothStep(0f, 1f, age / SpellRingFormation.FormSeconds);
        Vector3 from = From == SwarmLayout.Ring ? station : anchor + initial[index] * radius;
        return Vector3.LerpUnclamped(origin, Vector3.LerpUnclamped(from, station, change), open);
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
        Vector3 offset = Relative(i, age, forward) * (Extent * .25f);
        if (ground) offset.z = 0f;
        return offset;
    }

    /// <summary>以半径为一计算旋转和换阵，不依赖人物与世界。</summary>
    private Vector3 Relative(int i, float age, Vector2 forward)
    {
        float change = Mathf.SmoothStep(0f, 1f, (age - .15f) / (Shift * .001f));
        Vector3 local = change >= 1f || From == To ? Turn(To, final[i]) :
            Vector3.LerpUnclamped(Turn(From, initial[i]), Turn(To, final[i]), change);
        return (Vector3)(forward * local.y + new Vector2(-forward.y, forward.x) * local.x) +
            Vector3.forward * local.z;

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
