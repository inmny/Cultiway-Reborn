using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace Cultiway.Core.Visuals.Forms;

/// <summary>主线程创建并发布完整目录。结构跨世界共享，施放状态归各场次。</summary>
public static class FormResources
{
    private static FormResourceGeneration current;
    /// <summary>相机可直接取本代共用材质，空场无需加载任意模型。</summary>
    internal static FormResourceGeneration Current => Volatile.Read(ref current) ??
        throw new InvalidOperationException("战斗结构尚未初始化或已卸载");

    /// <summary>在游戏主线程一次性装配结构、动态表面与材质。禁止从工作线程延迟创建 Unity 资产。</summary>
    internal static void Initialize()
    {
        if (current != null) return;
        var catalog = new FormResourceGeneration();
        try
        {
            catalog.CreateReactionForms();
            catalog.CreatePulseForms();
            catalog.CreateSpiritHostGate();
            ActionStructures.Register(catalog);
            catalog.Seal();
            Volatile.Write(ref current, catalog);
        }
        catch
        {
            catalog.Dispose();
            throw;
        }
    }

    /// <summary>运行时曲面与范围反馈沿用原显示管线。</summary>
    internal static FormResource Steam => Current.Steam;
    internal static FormResource ContactVolume => Current.ContactVolume;

    /// <summary>按稳定编号列出已发布的结构。</summary>
    public static IReadOnlyList<string> Ids => Current.Ids;

    /// <summary>查询已有结构，未知编号直接报错。</summary>
    public static FormResource Load(string id) => Current.Load(id);

    /// <summary>只在主线程的编译和绘制边界请求材质。</summary>
    public static Material Surface(string surface, bool native) => Current.Surface(surface, native);

    /// <summary>仅在模组退出时释放共用显示资产。</summary>
    public static void Shutdown() => Interlocked.Exchange(ref current, null)?.Dispose();
}
