using System.Collections.Generic;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>每名角色可同时播放各修炼体系的成功演出。</summary>
public struct CultivationBreakthroughState : IComponent
{
    /// <summary>上一拍所属世界与时间。只在本次显示期间有效，读档保留剩余秒数。</summary>
    [System.NonSerialized] internal long Space;
    [System.NonSerialized] internal double? SampledAt;

    /// <summary>每套体系只保留最近一次大境界的演出。</summary>
    public List<CultivationBreakthroughCue> Cues;
}

/// <summary>存档只保存演出的位置来源、阶段和剩余时间所需的稳定数据。</summary>
public struct CultivationBreakthroughCue
{
    /// <summary>修炼体系在进阶服务中的稳定编号。</summary>
    public string SystemId;
    /// <summary>已经实际进入的大境界。</summary>
    public int Level;
    /// <summary>距离退场还剩的秒数。</summary>
    public float Remaining;
    /// <summary>让同一场演出的碎光在读档后接续。</summary>
    public int Seed;
}
