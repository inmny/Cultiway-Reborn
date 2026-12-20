using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Visuals.PixelFx;

namespace Cultiway.Content.Combat;

/// <summary>一个世界独占一组施放、地面法域和本步快照。只有逻辑线程可以登记和确认。</summary>
internal sealed class CombatCastBatch
{
    /// <summary>所有仍有动作或余势的施放。结束由施放自身摘除。</summary>
    internal readonly List<PixelWorldCast> Active = new();
    /// <summary>法域和前一拍脚点只在当前世界有效。</summary>
    internal readonly SpellFieldIndex Fields = new();
    /// <summary>接触中允许产生后招和撤销其他行动，固定本次推进成员。</summary>
    private readonly List<PixelWorldCast> scheduled = new();
    /// <summary>先计算全部动作，再发布画面，回调中新加入的施放留到下一步。</summary>
    internal void AdvanceTo(double now)
    {
        Fields.BeginFrame(now);
        scheduled.AddRange(Active);
        try
        {
            foreach (var cast in scheduled)
            {
                try { cast.StepPart(now); }
                catch (Exception error) { UnityEngine.Debug.LogException(error); }
            }
            foreach (var cast in scheduled)
            {
                try { cast.PublishPart(); }
                catch (Exception error) { UnityEngine.Debug.LogException(error); }
            }
        }
        finally { scheduled.Clear(); }
    }

    /// <summary>关场时释放每个借用和未决状态，其他世界继续推进。</summary>
    internal void Clear()
    {
        while (Active.Count > 0) Active[Active.Count - 1].Cancel();
        Fields.Clear();
    }
}
