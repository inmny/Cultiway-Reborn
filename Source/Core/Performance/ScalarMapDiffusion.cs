using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Cultiway.Core.Testing;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cultiway.Core.Performance;

/// <summary>一张标量场只有一批在途。计算只接触快照，玩法线程在下一次更新时换入结果。</summary>
internal sealed class ScalarMapDiffusion : IDisposable
{
    internal const double Interval = 10.24;
    private readonly int width, height;
    private readonly Dictionary<int, float?> changes = new();
    private float[] back;
    private ComputeBuffer buffer;
    private static ComputeShader shader;
    private static bool unavailable;
    private bool gpu, disposed, pending;
    private volatile bool ready;
    private Exception failure;
    // 每张地图场分别学习上传与复制成本，偶尔重试以适应负载变化。
    private double gpuCost, cpuCost;
    private int dispatchCount;
    /// <summary>回读等待超过一个扩散间隔时，按积压暂让给后台 CPU。每张场独立试探恢复。</summary>
    private int retryGpu;
    private double sentAt;
    /// <summary>同一快照上依次完成的扩散轮数，未发布前全部留在待办量中。</summary>
    private int passes;
    internal double Elapsed;

    internal ScalarMapDiffusion(int width, int height)
    {
        this.width = width;
        this.height = height;
    }

    /// <summary>发出快照后的所有游戏收支只在这里记差额，付款无需等候计算。</summary>
    internal void Changed(int tile, float? delta)
    {
        if (!pending) return;
        // 直接设值优先于旧快照，后续加减也从这个新值出发。
        changes[tile] = changes.TryGetValue(tile, out var previous) ? previous + delta : delta;
    }

    internal bool Advance(ref float[] front, float seconds, float maximum)
    {
        Elapsed += seconds;
        if (pending && !ready) return false;
        bool published = false;
        if (pending)
        {
            pending = false;
            if (failure != null)
            {
                if (gpu) DisableGpu(failure);
                else ModClass.LogWarningConcurrent("后台扩散失败，将重试 " + failure.Message);
                failure = null;
            }
            else
            {
                double correction = 0;
                foreach (var change in changes)
                {
                    float next = change.Value.HasValue ? back[change.Key] + change.Value.Value : front[change.Key];
                    back[change.Key] = Mathf.Clamp(next, 0, maximum);
                    correction += Math.Abs(back[change.Key] - next);
                }
                (front, back) = (back, front);
                published = true;
                double delayed = (Elapsed - sentAt) / Interval;
                if (gpu && delayed > 1)
                    retryGpu = dispatchCount + (int)Math.Min(512, Math.Ceiling(delayed) * 16);
                Elapsed -= passes * Interval;
                var session = ExperimentSession.Current;
                session?.Add(gpu ? "spread.gpu" : "spread.cpu");
                session?.Add("spread.clamped", correction);
                session?.Add("spread.merged", changes.Count);
                session?.Add("spread.latency", Elapsed + passes * Interval - sentAt);
                session?.Add("spread.passes", passes);
            }
            changes.Clear();
        }
        if (Elapsed + 1e-6 < Interval) return published;
        Elapsed = Math.Max(Elapsed, Interval);
        back ??= new float[front.Length];
        // 限制单次在途工作，不跳过余下周期。保存时按发布前的库存及完整欠量重启。
        passes = (int)Math.Min(8, Math.Floor((Elapsed + 1e-6) / Interval));
        sentAt = Elapsed;
        ready = false;
        pending = true;
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        int turn = dispatchCount++ % 32;
        bool preferGpu = turn == 0 || turn > 1 && (gpuCost <= cpuCost * 1.15 || cpuCost == 0);
        if (preferGpu && dispatchCount >= retryGpu && front.Length >= 65536 && width > 1 && !unavailable)
        {
            try
            {
                if (TryDispatch(front))
                {
                    Observe(ref gpuCost, started);
                    return published;
                }
            }
            catch (Exception error) { DisableGpu(error); }
        }
        gpu = false;
        Array.Copy(front, back, front.Length);
        Task.Run(Calculate);
        Observe(ref cpuCost, started);
        return published;
    }

    private static void Observe(ref double cost, long started)
    {
        long elapsed = System.Diagnostics.Stopwatch.GetTimestamp() - started;
        cost = cost == 0 ? elapsed : .75 * cost + .25 * elapsed;
    }

    /// <summary>地图计算共用一次资源定位。展示环境及不具备计算能力的设备使用 CPU。</summary>
    internal static ComputeShader FieldShader()
    {
        if (unavailable) return null;
        if (shader == null)
        {
            string platform = Application.platform switch
            {
                RuntimePlatform.WindowsPlayer => "windows",
                RuntimePlatform.LinuxPlayer => "linux",
                RuntimePlatform.OSXPlayer => "osx",
                _ => null
            };
            if (platform == null || !SystemInfo.supportsComputeShaders || !SystemInfo.supportsAsyncGPUReadback ||
                SystemInfo.graphicsDeviceName.Contains("llvmpipe"))
            {
                unavailable = true;
                return null;
            }
            string path = Path.Combine(ModClass.I.GetDeclaration().FolderPath, "Content", "AssetBundles", "cultiway_fields_" + platform);
            var bundle = AssetBundle.LoadFromFile(path);
            if (bundle == null) throw new InvalidDataException(path);
            try { shader = bundle.LoadAsset<ComputeShader>("Assets/Cultiway/Shaders/Diffuse.compute"); }
            finally { bundle.Unload(false); }
            if (shader == null || !shader.HasKernel("Diffuse")) throw new InvalidDataException("缺少扩散内核");
        }
        return shader;
    }

    private bool TryDispatch(float[] front)
    {
        if (FieldShader() == null) return false;
        int kernel = shader.FindKernel("Diffuse");
        buffer ??= new ComputeBuffer(front.Length, sizeof(float));
        buffer.SetData(front);
        shader.SetBuffer(kernel, "_Values", buffer);
        shader.SetInt("_Width", width);
        shader.SetInt("_Height", height);
        for (int pass = 0; pass < passes; pass++)
        for (int axis = 0; axis < 2; axis++)
        {
            shader.SetInt("_Stride", axis == 0 ? 1 : width);
            int columns = axis == 0 ? (width + 31) / 32 : (width + 15) / 16;
            int rows = axis == 0 ? (height + 15) / 16 : (height + 31) / 32;
            for (int offset = 0; offset < 2; offset++)
            {
                shader.SetInt("_Offset", offset);
                shader.Dispatch(kernel, columns, rows, 1);
            }
        }
        gpu = true;
        AsyncGPUReadback.Request(buffer, Receive);
        return true;
    }

    private void Receive(AsyncGPUReadbackRequest request)
    {
        if (disposed)
        {
            buffer.Release();
            return;
        }
        try
        {
            if (request.hasError) throw new InvalidOperationException("地图回读失败");
            request.GetData<float>().CopyTo(back);
        }
        catch (Exception error) { failure = error; }
        finally { ready = true; }
    }

    private void DisableGpu(Exception error)
    {
        unavailable = true;
        buffer?.Release();
        buffer = null;
        ModClass.LogWarningConcurrent("地图扩散转入后台 CPU " + error.Message);
    }

    /// <summary>后台 CPU 用与计算着色器相同的横纵奇偶顺序。线程只持有本场自己的数组。</summary>
    private void Calculate()
    {
        try
        {
            for (int pass = 0; pass < passes; pass++) ExchangePlane();
        }
        catch (Exception error) { failure = error; }
        finally { ready = true; }
    }

    /// <summary>一轮先水平再竖直。不同范围的取值不会互相覆盖。</summary>
    private void ExchangePlane()
    {
        // 横向各行独立，纵向各列独立。每一条内部保留奇偶交换的原顺序。
        int lanes = back.Length >= 262144 ? 4 : 1;
        ActorAI.PersonBatch.Compute(height, 64, lanes, (begin, end) =>
        {
            for (int row = begin * width; row < end * width; row += width)
            for (int offset = 0; offset < 2; offset++)
            for (int i = row + offset; i < row + width - 1; i += 2) Exchange(i, i + 1);
        });
        ActorAI.PersonBatch.Compute(width, 128, lanes, (begin, end) =>
        {
            for (int offset = 0; offset < 2; offset++)
            for (int row = offset * width; row < back.Length - width; row += 2 * width)
            for (int i = row + begin; i < row + end; i++) Exchange(i, i + width);
        });
    }

    private void Exchange(int a, int b)
    {
        float flow = (back[a] - back[b]) * .3f;
        back[a] -= flow;
        back[b] += flow;
    }

    public void Dispose()
    {
        disposed = true;
        // 在途回读由回调释放，旧世界的结果没有途径访问新数组。
        if (!pending || ready || !gpu) buffer?.Release();
    }
}
