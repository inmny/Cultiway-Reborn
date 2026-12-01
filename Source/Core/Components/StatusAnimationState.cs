using Friflo.Engine.ECS;
using Friflo.Json.Fliox;
using UnityEngine;

namespace Cultiway.Core.Components;

/// <summary>保存状态空间标记的缩放；类型和存档编号保留，以读取正式第一版资料。</summary>
public struct StatusAnimationState : IComponent
{
    /// <summary>相对状态资产基础尺寸的实例缩放倍率。</summary>
    public float ScaleMultiplier;

    /// <summary>刚施加的状态需要播放成形。读档直接进入持续段。</summary>
    [Ignore] public bool HasStart;

    /// <summary>本次状态成形开始的世界时间。</summary>
    [Ignore] public double StartTime;

    /// <summary>已有真实触点时取它的来向。</summary>
    [Ignore] public Vector2 ContactDirection;

    /// <summary>命中点相对当时脚点的位置，只用于成形阶段。</summary>
    [Ignore] public Vector3 ContactOffset;

    /// <summary>最近一次实际扣血或回复发生的时间。</summary>
    [Ignore] public double PulseTime;
}
