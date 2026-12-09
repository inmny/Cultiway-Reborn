namespace Cultiway.Core.Skills.Spells;

/// <summary>施放编排的释放时点。固定阵位可预排，活动阵位可在到期后提交下一步。</summary>
internal struct SpellReleaseCadence(double start)
{
    internal double Next { get; private set; } = start;
    internal int Sequence { get; private set; }

    /// <summary>固定阵位按预定距离取实际出手时间。</summary>
    internal float At(float delay) => (float)Next + delay;

    internal bool Due(double time) => time >= Next;

    /// <summary>只在一步已经受理时消耗这一拍，保持落后的世界更新可按原节拍补发。</summary>
    internal void Commit(float interval)
    {
        Sequence++;
        Next += interval;
    }

    /// <summary>没有目标或没有空位时，把下次尝试移到新的实际时点。</summary>
    internal void Retry(double time, float interval) => Next = time + interval;
}
