using System;
using System.Diagnostics;
using Cultiway.Const;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Performance;
using UnityEngine;

namespace Cultiway.Content.SpiritVeins;

/// <summary>单张灵场一次月结的纯数值输入。场内按稳定下标取回，资源核销始终由持有者按顺序完成。</summary>
internal sealed class FieldDemand : IDisposable
{
    /// <summary>输入为目标、实存、近期消耗和汇聚度，结果为三项权重和缺口。</summary>
    internal Vector4[] Input = Array.Empty<Vector4>(), Output = Array.Empty<Vector4>();
    private ComputeBuffer input, output;
    private double cpuCost, gpuCost;
    private int passes;
    private bool disabled;

    /// <summary>地形重建后旧缓冲不能复用为另一种尺寸。</summary>
    internal void Resize(int count)
    {
        if (Input.Length == count) return;
        Dispose();
        Input = new Vector4[count];
        Output = new Vector4[count];
        passes = 0;
        cpuCost = gpuCost = 0;
    }

    /// <summary>以完整传输成本选路。只有当月快照能参与扣款，未获结果时不提交部分配额。</summary>
    internal bool Calculate(bool compare = false)
    {
        if (Input.Length == 0) return false;
        long start = Stopwatch.GetTimestamp();
        int turn = passes++;
        if (!disabled && (compare || Input.Length >= 65536 && (turn == 1 || turn > 1 && gpuCost < cpuCost)))
        {
            try
            {
                var shader = ScalarMapDiffusion.FieldShader();
                if (shader != null && shader.HasKernel("SupplyDemand"))
                {
                    Dispatch(shader);
                    gpuCost = Observe(gpuCost, start);
                    return true;
                }
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("灵场权重转回处理器计算 " + e.Message);
                Dispose();
            }
            disabled = true;
            start = Stopwatch.GetTimestamp();
        }
        PersonBatch.Compute(Input.Length, 8192, PerformanceSettings.ForegroundParallelism, Compute);
        cpuCost = Observe(cpuCost, start);
        return false;
    }

    private static double Observe(double last, long start)
    {
        double cost = Stopwatch.GetTimestamp() - start;
        return last == 0 ? cost : .75 * last + .25 * cost;
    }

    /// <summary>工作线程不接触世界、人物和脉段。</summary>
    private void Compute(int first, int end)
    {
        for (int i = first; i < end; i++)
        {
            var value = Input[i];
            float need = value.x - value.y;
            if (need <= .001f) { Output[i] = default; continue; }
            float root = (float)Math.Sqrt(need);
            Output[i] = new Vector4(root, (float)Math.Sqrt(Math.Max(0, Math.Min(need, value.z))), root * value.w, need);
        }
    }

    private void Dispatch(ComputeShader shader)
    {
        int kernel = shader.FindKernel("SupplyDemand");
        input ??= new ComputeBuffer(Input.Length, 16);
        output ??= new ComputeBuffer(Output.Length, 16);
        input.SetData(Input);
        shader.SetInt("_Count", Input.Length);
        shader.SetBuffer(kernel, "_Demand", input);
        shader.SetBuffer(kernel, "_Weights", output);
        int groups = (Input.Length + 127) / 128;
        shader.Dispatch(kernel, Math.Min(65535, groups), (groups + 65534) / 65535, 1);
        output.GetData(Output);
    }

    /// <summary>归还本图的显存，不释放共享着色器。</summary>
    public void Dispose()
    {
        input?.Release();
        output?.Release();
        input = output = null;
    }
}
