using System;
using Cultiway.Core.Progression;

namespace Cultiway.Content;

/// <summary>随修炼组件存储的本阶有效练习月数。授予、降阶或旧档缺字段时从零开始。</summary>
public struct Practice
{
    /// <summary>积累对应等级，切换等级不会借用旧进度。</summary>
    public int Stage;
    public float Months;

    /// <summary>前期只需短期练习，后期逐渐需要数年积累。</summary>
    public static int Required(int stage) => 4 + stage * stage;
    public readonly float Earned(int stage) => Stage == stage ? Months : 0;
    public readonly bool Ready(int stage) => Earned(stage) >= Required(stage);
    public readonly ProgressionGateResult Check(int stage) => Ready(stage)
        ? ProgressionGateResult.Satisfied : ProgressionGateResult.NotReady("practice.insufficient");

    /// <summary>只由实际完成的活动写入，不能提前囤积下一阶经历。</summary>
    public void Record(int stage, float months)
    {
        if (!(months > 0)) return;
        Months = Math.Min(Required(stage), Earned(stage) + months);
        Stage = stage;
    }
}
