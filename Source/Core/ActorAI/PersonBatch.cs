using System;
using Cultiway.Core.Performance;

namespace Cultiway.Core.ActorAI;

/// <summary>按固定输入位置写回。主线程领取计算额度，所有写世界操作在返回后执行。</summary>
internal static class PersonBatch
{
    /// <summary>各段独立计算。线程池被主循环占用时在调用线程完成，不另开线程抢占。</summary>
    internal static void Compute(int count, int size, int lanes, Action<int, int> evaluate)
    {
        if (count <= 0) return;
        if (size < 1 || lanes < 1) throw new ArgumentOutOfRangeException();
        int blocks = 1 + (count - 1) / size;
        int workers = Math.Min(blocks, lanes);
        if (workers == 1 || SimulationWorkerPool.Instance.Busy)
        {
            evaluate(0, count);
            return;
        }
        SimulationWorkerPool.Instance.RunIndexed(0, workers, lane =>
        {
            for (int block = lane; block < blocks; block += workers)
            {
                int start = block * size;
                evaluate(start, start + Math.Min(size, count - start));
            }
        });
    }
}

/// <summary>对永久编号作等距抽样。每期改变相位，拆页、换城或更换工作线程都不重新抽签。</summary>
internal readonly struct MemberSample
{
    /// <summary>每个周期只选一个编号。</summary>
    private readonly int period;
    /// <summary>由事件和时段固定的编号余数。</summary>
    private readonly int residue;

    /// <summary>调用者提供带事件类别的散列。</summary>
    internal MemberSample(int period, uint phase)
    {
        if (period < 1) throw new ArgumentOutOfRangeException(nameof(period));
        this.period = period;
        residue = (int)(phase % period);
    }

    /// <summary>当前区间第一个命中的偏移，无命中时越过末尾。</summary>
    internal int Offset(long first)
    {
        int delta = residue - (int)(first % period);
        return delta < 0 ? delta + period : delta;
    }

    /// <summary>累加连续区间的命中数，无须逐人展开。</summary>
    internal int Count(long first, int length)
    {
        int remaining = length - Offset(first);
        return remaining <= 0 ? 0 : 1 + (remaining - 1) / period;
    }
}
