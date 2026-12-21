using System.Collections.Generic;
using Cultiway.Core.Performance;
using UnityEngine;

namespace Cultiway.Core.Skills;

/// <summary>主线程已经采集好的一个数值步，工作过程不访问人物、器物或显示对象。</summary>
internal struct AbilityStep
{
    /// <summary>本步独占的施放状态，同一批次不能重复放入同一个实例。</summary>
    private readonly AbilityCast cast;
    /// <summary>实际来源及目标的数值位置。</summary>
    private readonly AbilityInputs inputs;
    /// <summary>实际身体输入，没有借用身体时为空。</summary>
    private readonly BodyFrame? body;
    /// <summary>本步追踪的数值目标。</summary>
    private readonly Vector3 target;
    /// <summary>共同世界时间步长。</summary>
    private readonly float seconds;
    /// <summary>只在外部输入改变后重新采样，不推进时间。</summary>
    private readonly bool refresh;
    /// <summary>预测时写入本施放独占的末端形状；实际确认或重采样时为空。</summary>
    private List<AbilityCapsule> endContacts;
    private bool includeMaterials;
    private List<AbilityCapsule> startContacts;
    private AbilityPredictionPaths preparedPaths;
    /// <summary>本次需要处理的形体和身体数，用于避免复杂构造仍被塞进过大的任务份额。</summary>
    internal readonly int WorkSize => cast.Plan.WorkSize;

    /// <summary>复制已经采集的输入，工作计算不回头读取游戏。</summary>
    /// <param name="cast">独占施放。</param>
    /// <param name="inputs">本步连接输入。</param>
    /// <param name="body">本步实际身体。</param>
    /// <param name="target">数值目标。</param>
    /// <param name="seconds">共同步长。</param>
    /// <param name="refresh">是否仅重新采样改变后的输入。</param>
    internal AbilityStep(AbilityCast cast, AbilityInputs inputs, BodyFrame? body, Vector3 target, float seconds, bool refresh = false)
    { this.cast = cast; this.inputs = inputs; this.body = body; this.target = target; this.seconds = seconds; this.refresh = refresh; }

    /// <summary>提交前指定本次独占的末端形状缓冲，推进后的姿态可直接采集。</summary>
    /// <param name="output">实际预测缓冲。</param><param name="materials">是否同时采集反应所需的材料形状。</param>
    internal readonly AbilityStep WithEndContacts(List<AbilityCapsule> output, bool materials)
    {
        var step = this;
        step.endContacts = output;
        step.includeMaterials = materials;
        return step;
    }

    /// <summary>只有含构造部件的动作才需要成对的扫掠路径，纯持械只收末端姿态。</summary>
    internal readonly AbilityStep Collect(List<AbilityCapsule> before, List<AbilityCapsule> after,
        ref AbilityPredictionPaths paths, bool materials) => cast.Plan.FormCount > 0
        ? WithPredictionPaths(before, after, paths ??= new(), materials)
        : WithEndContacts(after, materials);

    /// <summary>在同一独占任务内将前后形状配对并计算路径范围。</summary>
    internal readonly AbilityStep WithPredictionPaths(List<AbilityCapsule> before, List<AbilityCapsule> after,
        AbilityPredictionPaths paths, bool materials)
    {
        var step = WithEndContacts(after, materials);
        step.startContacts = before;
        step.preparedPaths = paths;
        return step;
    }

    /// <summary>只推进独占数值，双方接触及实际伤害仍由主线程有序确认。</summary>
    internal readonly void Execute()
    {
        if (body.HasValue) cast.UpdateBody(body.Value);
        cast.UpdateInputs(in inputs);
        if (refresh) cast.Refresh(target); else cast.Advance(seconds, target);
        if (endContacts == null) return;
        endContacts.Clear();
        cast.AppendPredictionContacts(endContacts, true, includeMaterials);
        preparedPaths?.Capture(cast, startContacts, endContacts);
    }
}

/// <summary>场地给出接触和下一次环境转折。撤回只涉及预测态，外部写入留给确认步骤。</summary>
internal interface IAbilityPrediction<T> where T : struct
{
    T? Sample(double clock, ref float step, out double turn);
    float Fraction(in T contact);
    void Restore(float advance, T? contact);
    void Replay(double until, float advance);
}

/// <summary>使用现有工作池批量推进构造，不创建新的线程池或在工作任务内嵌套调度。</summary>
internal static class AbilityBatch
{
    internal static bool TurnWithin(double clock, double turn, float step)
    {
        float until = (float)(turn - clock);
        return until > 0f && until < step && clock + until > clock;
    }

    /// <summary>所有场地先截到运动转折，再撤回过早接触之后的预测，整批只重算到第一处接触。</summary>
    internal static float Predict<T, TSpace>(TSpace space, double clock, ref float step, out T? contact)
        where T : struct where TSpace : IAbilityPrediction<T>
    {
        while (true)
        {
            contact = space.Sample(clock, ref step, out double turn);
            if (!TurnWithin(clock, turn, step)) break;
            space.Restore(0f, null);
            step = (float)(turn - clock);
            FrameWorkTrace.Count("motion.split");
        }
        if (contact is not { } hit) return step;
        float fraction = Mathf.Clamp01(space.Fraction(in hit));
        if (fraction >= 1f) return step;
        float advance = step * fraction;
        space.Restore(advance, hit);
        space.Replay(clock + advance, advance);
        return advance;
    }

    /// <summary>每份任务连续处理的施放数，沿用先前数值基线的粒度。</summary>
    private const int Grain = 32;

    /// <summary>从主线程调用并等候本批完成；调用者决定小批顺序执行或大批并行。</summary>
    /// <param name="steps">已冻结输入、各自独占状态的共同步，计算期间调用者不修改集合。</param>
    /// <param name="useWorkers">是否复用现有工作池；顺序路径用于小批及结果对照。</param>
    /// <param name="work">调用方已统计的工作量，未给出时从实际部件计算。</param>
    internal static void Advance(IReadOnlyList<AbilityStep> steps, bool useWorkers, int work = 0)
    {
        using var observation = FrameWorkTrace.Measure("combat", useWorkers ? "advance.parallel" : "advance.sequential");
        if (!useWorkers)
        { for (int i = 0; i < steps.Count; i++) steps[i].Execute(); return; }
        if (work == 0)
            for (int i = 0; i < steps.Count; i++) work += steps[i].WorkSize;
        RunIndependent(steps.Count, work, index => steps[index].Execute());
    }

    /// <summary>分批计算各自独占的数值输入或输出，全部完成后才返回。</summary>
    /// <param name="count">互不依赖的实际工作项数量。</param>
    /// <param name="work">本批估计的总计算量。</param>
    /// <param name="execute">按稳定索引处理一项，每项只写自己的状态。</param>
    internal static void RunIndependent(int count, int work, System.Action<int> execute)
    {
        if (count < 2 || work < Grain * 2)
        {
            for (int i = 0; i < count; i++) execute(i);
            return;
        }
        int grain = System.Math.Max(1, Grain / System.Math.Max(1, work / System.Math.Max(1, count)));
        SimulationRange.Run(count, grain, execute);
    }
}
