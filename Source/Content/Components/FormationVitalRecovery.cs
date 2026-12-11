using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>精元回生已经蓄积的生命与恢复进度。</summary>
public struct FormationVitalRecovery : IComponent
{
    /// <summary>待返还的生命量。</summary>
    public float RemainingHealth;

    /// <summary>恢复开始前需要等待的秒数。</summary>
    public float WaitRemaining;

    /// <summary>逐步恢复阶段的剩余秒数。</summary>
    public float RecoveryRemaining;
}
