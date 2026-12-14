using System;
using Cultiway.Core.Performance;

namespace Cultiway.Core.ActorAI;

/// <summary>从当前空间提取的个人需求。线程之间只传值，不查实时人物和库存。</summary>
internal readonly struct WorkNeeds(long actor, float reserve, bool diligent, bool injured, bool away, int waiting)
{
    /// <summary>所属空间内的稳定身份。</summary>
    internal readonly long Actor = actor;
    /// <summary>将恢复、成长、传承和生产需要换算成相同尺度，执行时仍复查资格。</summary>
    internal WorkPriorities Evaluate()
    {
        int shortage = (int)(Math.Max(0, Math.Min(1, 1 - reserve)) * 18);
        int rest = injured ? 16 : 0;
        int travel = away ? 6 : 0;
        return new WorkPriorities(40 + shortage + rest + (diligent ? 9 : 0),
            47 + Math.Min(3, waiting) * 12 - rest, 48 - travel - rest, 47 - rest);
    }
}

/// <summary>一次需求评估，可在下次普通空闲时复用。</summary>
internal readonly struct WorkPriorities(int train, int succession, int craft, int service)
{
    /// <summary>修行和恢复。</summary>
    internal readonly int Train = train;
    /// <summary>传承筹备。</summary>
    internal readonly int Succession = succession;
    /// <summary>加工和生产。</summary>
    internal readonly int Craft = craft;
    /// <summary>本地协作。</summary>
    internal readonly int Service = service;
}

/// <summary>集中评价一批到期人物，普通小批本地完成。主线程按原顺序消费所有结果。</summary>
internal sealed class WorkBatch(int capacity)
{
    /// <summary>本批事实。</summary>
    internal readonly WorkNeeds[] Inputs = new WorkNeeds[capacity];
    /// <summary>与输入一一对应的建议。</summary>
    internal readonly WorkPriorities[] Results = new WorkPriorities[capacity];
    /// <summary>按连续小段分工，避免把每个人变成一个线程任务。</summary>
    internal bool Evaluate(int count, bool parallel)
    {
        if (count < 32 || !parallel || SimulationWorkerPool.Instance.Busy)
        {
            for (int i = 0; i < count; i++) Results[i] = Inputs[i].Evaluate();
            return false;
        }
        SimulationWorkerPool.Instance.RunIndexed(0, (count + 15) / 16, chunk =>
        {
            int end = Math.Min(count, (chunk + 1) * 16);
            for (int i = chunk * 16; i < end; i++) Results[i] = Inputs[i].Evaluate();
        });
        return true;
    }
}
