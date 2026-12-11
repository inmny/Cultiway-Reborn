using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>人物当前生效的形成能力清单，读取存档后从形成成果重建。</summary>
public struct CoreFormationGrantRuntime : IComponent
{
    /// <summary>解析结果上限，防止异常形成快照产生无界授予列表。</summary>
    public const int MaxEffects = 12;

    /// <summary>最近一次同步的形成组合签名。</summary>
    public string signature;

    /// <summary>最近一次同步的金丹或元婴显化阶段。</summary>
    public int stage;

    /// <summary>按效果族稳定排序的当前授予定义编号。</summary>
    public string[] effects;
}
