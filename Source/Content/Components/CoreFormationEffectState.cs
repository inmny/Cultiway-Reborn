using Friflo.Engine.ECS;

namespace Cultiway.Content.Components;

/// <summary>仍由形成状态实体保存的适应、回生、灵气储备和龙威进度。</summary>
public struct CoreFormationEffectState : IComponent
{
    /// <summary>等待精元开始恢复的剩余时间。</summary>
    public float auxiliary_timer;

    /// <summary>适应减伤比例、待回复生命或已储存灵气。</summary>
    public float value;

    /// <summary>精元逐步恢复的剩余时间。</summary>
    public float secondary_value;

    /// <summary>连续命中、适应次数和龙威层数。</summary>
    public int counter;

    /// <summary>元素适应记录的最近元素。</summary>
    public int phase;
}

/// <summary>厚土结界当前还能吸收的伤害。</summary>
public struct CoreFormationWard : IComponent
{
    /// <summary>剩余护盾值。</summary>
    public float Remaining;
}

/// <summary>灵台显神期间可额外触发的回响。</summary>
public struct CoreFormationEchoes : IComponent
{
    /// <summary>尚未消耗的回响次数。</summary>
    public int Remaining;
}

/// <summary>五相轮转正在生效的元素和节拍。</summary>
public struct CoreFormationPhase : IComponent
{
    /// <summary>当前元素编号。</summary>
    public int Element;

    /// <summary>距离换到下一个元素的剩余时间。</summary>
    public float UntilNextElement;

    /// <summary>距离可再次追加伤害的剩余时间。</summary>
    public float HitCooldown;
}
