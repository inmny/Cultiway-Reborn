using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

internal sealed partial class SpellInkBatch
{
    /// <summary>单场独用。换人、离阵或同一招分裂时，笔画的份数和队列位置都可能改变。</summary>
    private Reuse reuse;

    /// <summary>
    /// 上一拍的长画稿优先借给同一种笔法，避免多个工人在同一拍扩充大列表。
    /// 只移动已经清空的容器。发力、细节、目标和提交次序仍属于本拍原位。
    /// </summary>
    private sealed class Reuse
    {
        private struct Stock
        {
            internal int Head, Marks, Parts, Planes;
        }

        private struct Slot
        {
            internal int Next, Group;
            internal InkLines Free, Chosen;
            internal float Detail;
            internal Stock Size;
        }

        // 只收静态画笔。带实例的委托可能指向战场或某位持有人，绝不跨拍持有。
        private readonly Dictionary<InkPattern, int> previous = new();
        private Slot[] slots = Array.Empty<Slot>();
        private int retained;

        internal void Forget()
        {
            previous.Clear();
            retained = 0;
        }

        /// <summary>按原顺序穿起同笔法的空位。编号从一开始，零表示没有空位。</summary>
        internal void Remember(List<Sample> samples, List<InkLines> results)
        {
            Forget();
            retained = Math.Min(samples.Count, MaxReuse);
            if (slots.Length < retained) slots = new Slot[Mathf.NextPowerOfTwo(retained)];
            for (int i = retained - 1; i >= 0; i--)
            {
                // 短笔也留原位。把它们当成随意替换的空位会挤走临时离场的长笔。
                var pattern = samples[i].Pattern;
                if (pattern == null || pattern.Target != null) continue;
                if (!previous.TryGetValue(pattern, out int group))
                {
                    group = i;
                    previous.Add(pattern, group);
                    slots[group].Size = default;
                }
                var size = results[i].Usage;
                ref var stock = ref slots[group].Size;
                slots[i].Next = stock.Head;
                stock.Head = i + 1;
                stock.Marks = Math.Max(stock.Marks, size.Marks);
                stock.Parts = Math.Max(stock.Parts, size.Parts);
                stock.Planes = Math.Max(stock.Planes, size.Planes);
            }
        }

        /// <summary>只在游戏线程配对。先分给原来的笔法，余下的按旧位置分给新来的笔法。</summary>
        internal void Prepare(List<Sample> samples, List<InkLines> results)
        {
            if (previous.Count == 0) return;
            int count = Math.Min(samples.Count, MaxReuse);
            int span = Math.Max(count, retained);
            if (slots.Length < span) Array.Resize(ref slots, Mathf.NextPowerOfTwo(span));
            try
            {
                for (int i = 0; i < span; i++)
                {
                    slots[i].Free = results[i];
                    slots[i].Detail = results[i].Detail;
                }
                for (int i = 0; i < count; i++)
                {
                    var pattern = samples[i].Pattern;
                    if (pattern == null || !previous.TryGetValue(pattern, out int group)) continue;
                    ref var stock = ref slots[group].Size;
                    if (stock.Marks > InkLines.InitialMarks || stock.Parts != 0) slots[i].Group = group + 1;
                    if (stock.Head == 0) continue;
                    ref var source = ref slots[stock.Head - 1];
                    slots[i].Chosen = source.Free;
                    source.Free = null;
                    stock.Head = source.Next;
                }

                int next = 0;
                for (int i = 0; i < span; i++)
                {
                    ref var slot = ref slots[i];
                    var lines = slot.Chosen;
                    if (lines == null)
                    {
                        while (slots[next].Free == null) next++;
                        lines = slots[next++].Free;
                    }
                    lines.Detail = slot.Detail;
                    results[i] = lines;
                }
                // 先完成全部换位，再扩容。即使出现异常，回收时仍是一格一份。
                for (int i = 0; i < count; i++)
                {
                    int group = slots[i].Group;
                    if (group == 0) continue;
                    ref var size = ref slots[group - 1].Size;
                    results[i].Reserve(size.Marks, size.Parts, size.Planes);
                }
            }
            finally
            {
                Array.Clear(slots, 0, span);
                previous.Clear();
            }
        }
    }
}
