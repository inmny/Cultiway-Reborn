#if PIXELFX_LIBRARY
using System;
using System.Collections.Generic;

namespace PixelFx;

/// <summary>同一调用约定下可由作者登记的独立算法。</summary>
public sealed class AlgorithmCatalog<T> where T : class
{
    /// <summary>已生效的稳定编号，现有编号保持原定义。</summary>
    private readonly Dictionary<string, T> entries = new(StringComparer.Ordinal);

    /// <summary>按登记顺序枚举已发布的算法。</summary>
    public IEnumerable<KeyValuePair<string, T>> Entries => entries;

    /// <summary>登记一个带版本的 C# 算法。</summary>
    public void Register(string id, T algorithm)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("算法编号为空", nameof(id));
        if (algorithm == null) throw new ArgumentNullException(nameof(algorithm));
        entries.Add(id, algorithm);
    }

    /// <summary>查找稳定编号对应的当前算法。</summary>
    public bool TryGet(string id, out T algorithm) => entries.TryGetValue(id, out algorithm);
}
#endif
