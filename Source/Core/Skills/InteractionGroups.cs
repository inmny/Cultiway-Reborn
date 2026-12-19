using System;
using System.Collections.Generic;

namespace Cultiway.Core.Skills;

/// <summary>将同一预测区间内会读写同一对象的任务连在一起。编号只在所属世界的本批内有效。</summary>
internal sealed class InteractionGroups
{
    /// <summary>同号人物、施放、地块和材料各有自己的编号空间。</summary>
    internal enum Resource : byte { Cast, Actor, Tile, Material }

    private readonly Dictionary<(Resource, long), int> first = new();
    private int[] parent = Array.Empty<int>();
    private int[] next = Array.Empty<int>();
    private int[] roots = Array.Empty<int>();
    internal int Count { get; private set; }
    internal int Largest { get; private set; }

    /// <summary>一次可撤销的求解结束后即重建连通性，分离的战团自然拆开。</summary>
    internal void Begin(int count)
    {
        first.Clear();
        if (parent.Length < count)
        {
            int size = Math.Max(count, parent.Length * 2);
            parent = new int[size];
            next = new int[size];
            roots = new int[size];
        }
        for (int i = 0; i < count; i++) parent[i] = i;
        Count = Largest = 0;
    }

    /// <summary>空间粗筛已经找出可能相遇的双方。共享可变对象即使相距很远也要相连。</summary>
    internal void Include(int item, Resource kind, long id)
    {
        if (kind == Resource.Actor && id <= 0) return;
        if (first.TryGetValue((kind, id), out int earlier)) Join(item, earlier);
        else first.Add((kind, id), item);
    }

    internal void Join(int a, int b)
    {
        int left = Root(a), right = Root(b);
        if (left != right) parent[Math.Max(left, right)] = Math.Min(left, right);
    }

    private int Root(int i)
    {
        while (parent[i] != i)
        {
            parent[i] = parent[parent[i]];
            i = parent[i];
        }
        return i;
    }

    /// <summary>按输入顺序串起同组编号，工作线程只读已经完成的链。</summary>
    internal void Seal(int count)
    {
        for (int i = 0; i < count; i++) next[i] = -1;
        for (int i = count - 1; i >= 0; i--)
        {
            int root = Root(i);
            if (root == i) continue;
            next[i] = next[root];
            next[root] = i;
        }
        for (int i = 0; i < count; i++)
        {
            if (parent[i] != i) continue;
            roots[Count++] = i;
            int size = 1;
            for (int j = next[i]; j >= 0; j = next[j]) size++;
            Largest = Math.Max(Largest, size);
        }
    }

    internal int First(int group) => roots[group];
    internal int Next(int index) => next[index];
}
