using System.Collections.Generic;
using Cultiway.Core.Performance;

namespace Cultiway.Core.Chronicles;

public sealed partial class Chronicle
{
    /// <summary>每本史册各自拥有的冻结块。只允许工作线程读其中一块，不访问原版地图。</summary>
    private readonly Queue<(Volume Volume, bool Memory, SimulationWorkerPool.WorkTicket Ticket)> packing = new();
    private int queuedBytes;

    /// <summary>已有编码的读档块直接记账。新块先发布原始证据，再交共享线程池。</summary>
    private void QueueVolume(Volume volume, bool personal)
    {
        var block = volume.Pending;
        if (block == null)
        {
            Account(volume, personal);
            return;
        }
        Collect(false);
        while (packing.Count != 0 && (packing.Count >= 64 || queuedBytes + block.Weight > 8 * 1024 * 1024))
            Collect(true, true);
        var ticket = SimulationWorkerPool.Instance.BeginIndexed(0, 1, _ => block.Compress());
        packing.Enqueue((volume, personal, ticket));
        queuedBytes += block.Weight;
    }

    private void Account(Volume volume, bool personal)
    {
        if (personal) memoryBytes += volume.Size;
        else earlierBytes += volume.Size;
    }

    /// <summary>只处理本实例的票据。失败时仍有原始只读块，可在存档边界重试。</summary>
    private void Collect(bool wait, bool single = false)
    {
        var pool = SimulationWorkerPool.Instance;
        while (packing.Count > 0)
        {
            var (volume, personal, ticket) = packing.Peek();
            if (!pool.IsCompleted(ticket))
            {
                if (!wait) break;
                pool.Wait(ticket);
            }
            var block = volume.Pending;
            try { pool.Complete(ticket); }
            catch
            {
                packing.Dequeue();
                packing.Enqueue((volume, personal, pool.BeginIndexed(0, 1, _ => block.Compress())));
                throw;
            }
            packing.Dequeue();
            queuedBytes -= block.Weight;
            volume.Raw = block.Packed;
            Account(volume, personal);
            volume.Pending = null;
            if (single) break;
        }
    }

    /// <summary>每帧只领取已完成的卷，切换世界时由旧实例回收尚未完成的票据。</summary>
    internal void PublishArchives()
    {
        lock (sync)
        {
            if (packing.Count == 0) return;
            Collect(false);
            Trim();
        }
    }

    /// <summary>手动保存、自动保存和内存导出都要取得同一批已经确认的结果。</summary>
    public void FinishArchives()
    {
        lock (sync)
        {
            Collect(true);
            Trim();
        }
    }

    internal void ReleaseArchives()
    {
        lock (sync)
        {
            while (packing.Count > 0) SimulationWorkerPool.Instance.WaitAndDiscard(packing.Dequeue().Ticket);
            queuedBytes = 0;
            coldFile?.Dispose();
        }
    }
}
