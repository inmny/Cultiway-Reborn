using System;
using System.Collections.Generic;

namespace Cultiway.UI;

/// <summary>按调用方提供的分类路径建立目录。叶子保留原下标和操作，搜索只展开命中分支。</summary>
internal sealed class UiOptionTree
{
    internal sealed class Node
    {
        internal string Label;
        internal int Index = -1, Depth, Total;
        internal bool Folded;
        internal readonly List<Node> Children = new();
        internal bool Group => Index < 0;
    }

    private readonly Node root = new() { Depth = -1 };
    internal readonly List<Node> Rows = new();
    internal bool Grouped { get; private set; }

    internal void Build(IReadOnlyList<UiOptionMenuOption> options)
    {
        Clear();
        for (int i = 0; i < options.Count; i++)
        {
            Node parent = root;
            var path = options[i].Groups;
            if (path != null)
            {
                foreach (string label in path)
                {
                    if (string.IsNullOrWhiteSpace(label)) continue;
                    Grouped = true;
                    var child = parent.Children.Find(n => n.Group && n.Label == label);
                    if (child == null)
                    {
                        child = new Node { Label = label, Depth = parent.Depth + 1 };
                        parent.Children.Add(child);
                    }
                    parent = child;
                    parent.Total++;
                }
            }
            parent.Children.Add(new Node { Index = i, Depth = parent.Depth + 1, Label = options[i].SearchText ?? options[i].Label });
        }
        // 只有一个子类时父子计数完全相同，保留有意义的上级标题。
        foreach (var group in root.Children)
        {
            if (group.Children.Count != 1 || !group.Children[0].Group) continue;
            var nested = group.Children[0];
            group.Children.Clear();
            foreach (var leaf in nested.Children)
            {
                leaf.Depth--;
                group.Children.Add(leaf);
            }
        }
    }

    internal void Clear()
    {
        root.Children.Clear();
        Rows.Clear();
        Grouped = false;
    }

    internal void Filter(string query)
    {
        Rows.Clear();
        Append(root, query, false);
    }

    private void Append(Node parent, string query, bool matchingParent)
    {
        foreach (var child in parent.Children)
        {
            bool match = matchingParent || query.Length == 0 || child.Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            if (!child.Group)
            {
                if (match) Rows.Add(child);
                continue;
            }
            int start = Rows.Count;
            Rows.Add(child);
            if (child.Folded && query.Length == 0) continue;
            Append(child, query, match);
            if (Rows.Count == start + 1) Rows.RemoveAt(start);
        }
    }
}
