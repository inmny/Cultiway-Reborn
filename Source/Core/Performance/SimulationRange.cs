using System;
using Cultiway.Core.Pathfinding;

namespace Cultiway.Core.Performance;

/// <summary>只在已冻结输入上计算。工作池负责回收和异常传播，调用者在当前世界按下标提交。</summary>
internal static class SimulationRange
{
    /// <summary>按实际工作量切连续片段。已经在工作池内部时沿用池的本地执行规则。</summary>
    internal static void Run(int count, int grain, Action<int> compute)
    {
        if (count <= grain)
        {
            for (int i = 0; i < count; i++) compute(i);
            return;
        }
        SimulationWorkerPool.Instance.RunIndexed(0, (count + grain - 1) / grain, part =>
        {
            int start = part * grain;
            int end = Math.Min(start + grain, count);
            for (int i = start; i < end; i++) compute(i);
        });
    }
}

/// <summary>对象池只保证 Actor 实例暂时可用。跨阶段交还还要检查世界、编号及原始人物数据。</summary>
internal readonly struct SimulationActor(Actor actor)
{
    private readonly ActorData data = actor.data;
    private readonly long id = actor.id;
    private readonly PathWorldKey world = SimulationTime.WorldKey;

    /// <summary>主线程核实这次结果的接收者。</summary>
    internal bool Matches(Actor current) => world == SimulationTime.WorldKey && current?.data != null &&
        current.id == id && ReferenceEquals(current.data, data);
}
