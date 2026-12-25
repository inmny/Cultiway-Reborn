using System.Collections.Generic;
using System.Text;

namespace Cultiway.Core.Language;

/// <summary>只在一段内维护上文和出处。传记接受一件事的多笔回执，短文每句也可单独回查。</summary>
internal sealed class PassageBuilder<T>
{
    private readonly StringBuilder text = new();
    private readonly List<T> evidence = new();
    internal int Length => text.Length;
    internal int Count => evidence.Count;
    internal T Last => evidence[evidence.Count - 1];

    /// <summary>分隔符只落在已有文字之间，首句和空句没有前缀。</summary>
    internal void Append(string line, string separator, T basis)
    {
        if (string.IsNullOrEmpty(line)) return;
        if (text.Length > 0) text.Append(separator);
        text.Append(line);
        evidence.Add(basis);
    }

    internal void Cite(T basis) => evidence.Add(basis);

    /// <summary>完成本段后释放引用，下一段继续使用原有空间。</summary>
    internal string Finish(out T[] sources, string ending = "")
    {
        if (text.Length > 0) text.Append(ending);
        string result = text.ToString();
        sources = evidence.ToArray();
        evidence.Clear();
        text.Clear();
        return result;
    }
}
