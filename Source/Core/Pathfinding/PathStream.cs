using System;
using System.Collections.Generic;
using System.Threading;

namespace Cultiway.Core.Pathfinding;

public sealed class PathStream : IPathStreamWriter
{
    // 按搜索结果移交整块只读数组。读者只推进下标，长路不拆散为逐格的并发队列节点。
    private readonly Queue<IReadOnlyList<PathStep>> segments = new();
    private int offset;
    private int _status;
    private int _pendingCount;
    private PathFailureReason _failureReason;
    private Exception _error;

    public void AddStep(PathStep step)
    {
        if (!step.HasTile || IsFinalized) return;
        Publish(new[] { step });
    }

    internal void Publish(IReadOnlyList<PathStep> steps)
    {
        if (steps.Count == 0) return;
        lock (segments)
        {
            if (IsFinalized) return;
            segments.Enqueue(steps);
            _pendingCount += steps.Count;
        }
    }

    public bool TryDequeue(out PathStep step) => Read(true, out step);
    public bool TryPeek(out PathStep step) => Read(false, out step);

    private bool Read(bool consume, out PathStep step)
    {
        lock (segments)
        {
            if (segments.Count == 0)
            {
                step = default;
                return false;
            }
            var segment = segments.Peek();
            step = segment[offset];
            if (consume)
            {
                _pendingCount--;
                if (++offset == segment.Count)
                {
                    segments.Dequeue();
                    offset = 0;
                }
            }
            return true;
        }
    }

    public List<PathStep> TryViewAll()
    {
        lock (segments)
        {
            var result = new List<PathStep>(_pendingCount);
            int start = offset;
            foreach (var segment in segments)
            {
                for (int i = start; i < segment.Count; i++) result.Add(segment[i]);
                start = 0;
            }
            return result;
        }
    }

    public void Complete()
    {
        Interlocked.CompareExchange(ref _status, 1, 0);
    }

    public void Cancel(PathFailureReason reason = PathFailureReason.CancelledByNewRequest)
    {
        if (IsFinalized)
        {
            return;
        }

        _failureReason = reason;
        Interlocked.CompareExchange(ref _status, 2, 0);
    }

    public void Fail(PathFailureReason reason, Exception error = null)
    {
        if (IsFinalized)
        {
            return;
        }

        _failureReason = reason == PathFailureReason.None ? PathFailureReason.GeneratorException : reason;
        _error = error;
        Interlocked.CompareExchange(ref _status, 3, 0);
    }

    public void Fail(Exception error)
    {
        Fail(PathFailureReason.GeneratorException, error);
    }

    public void EnsureCompleted()
    {
        if (!IsFinalized)
        {
            Complete();
        }
    }

    public bool HasPendingSteps => PendingCount > 0;
    public int PendingCount => Volatile.Read(ref _pendingCount);
    public PathRequestState State
    {
        get
        {
            var status = Volatile.Read(ref _status);
            return status switch
            {
                0 => HasPendingSteps ? PathRequestState.Streaming : PathRequestState.Pending,
                1 => PathRequestState.Succeeded,
                2 => PathRequestState.Cancelled,
                3 => PathRequestState.Failed,
                _ => PathRequestState.Failed
            };
        }
    }
    public bool IsFinalized => Volatile.Read(ref _status) != 0;
    public bool IsFinished => IsFinalized && PendingCount == 0;
    public bool IsFaulted => Volatile.Read(ref _status) == 3;
    public bool IsCancelled => Volatile.Read(ref _status) == 2;
    public PathFailureReason FailureReason => _failureReason;
    public Exception Error => _error;
}
