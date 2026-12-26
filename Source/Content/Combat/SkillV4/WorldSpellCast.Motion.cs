using System;
using System.Collections.Generic;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>阵位的真实动作随战斗开始和结束。画层的创建、隐藏、回收都不改变这些资料。</summary>
internal sealed partial class WorldSpellCast
{
    /// <summary>本次施放中需要跨拍保存的运动、接触和屏障。</summary>
    private Dictionary<int, object> motions;

    /// <summary>查本次动作或身体控制器，编号只在本次施放内有效。</summary>
    internal T Motion<T>(int slot) where T : class
    {
        if (motions != null && motions.TryGetValue(slot, out var motion)) return (T)motion;
        return controls != null && controls.TryGetValue(slot, out var body) ? body as T : null;
    }

    /// <summary>首次采样时登记实际动作。一个阵位只有一个主体。</summary>
    internal T StartMotion<T>(int slot, T motion) where T : class
    {
        (motions ??= new()).Add(slot, motion);
        return motion;
    }

    /// <summary>收回阵位独占的外部订阅和屏障。中断和正常结束走同一路径。</summary>
    private void EndMotion(int slot)
    {
        if (motions == null || !motions.TryGetValue(slot, out var motion)) return;
        motions.Remove(slot);
        (motion as IDisposable)?.Dispose();
    }

    /// <summary>已离手的屏障可以在施术者退场后继续工作。</summary>
    private bool MaintainsSurface()
    {
        if (motions != null)
            foreach (var motion in motions.Values)
                if (motion is IWorldSpellSurface { IsPresent: true }) return true;
        return false;
    }
}
