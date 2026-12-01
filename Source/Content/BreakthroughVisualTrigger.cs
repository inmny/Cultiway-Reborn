using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Content.Systems.Render;
using Cultiway.Core.Progression;

namespace Cultiway.Content;

/// <summary>所有修炼体系从同一个成功提交入口获得演出。</summary>
internal static class BreakthroughVisualTrigger
{
    /// <summary>大境界播放完整异象。自然修成的小境界只给一次轻量反馈。</summary>
    /// <param name="evt">已提交的进阶结果。</param>
    public static void OnProgressionCommitted(ProgressionCommittedEvent evt)
    {
        var manager = BreakthroughVisualManager.Instance;
        if (manager?.Enabled != true) return;
        if (evt.Kind == ProgressionKind.Minor)
        {
            if (evt.Mode == ProgressionMode.Natural)
                CultivationPulseRenderSystem.ShowPractice(evt.Actor.Base, evt.Cultisys);
            return;
        }
        if (evt.ToLevel <= evt.FromLevel) return;

        float duration = manager.GetDuration(evt.Cultisys, evt.ToLevel);
        var cue = new CultivationBreakthroughCue
        {
            SystemId = evt.Cultisys.id,
            Level = evt.ToLevel,
            Remaining = duration,
            Seed = unchecked(evt.Actor.Base.data.id.GetHashCode() * 31 + evt.ToLevel * 397 +
                (int)(World.world.getCurWorldTime() * 1000d))
        };
        ref var state = ref evt.Actor.GetOrAddComponent<CultivationBreakthroughState>();
        List<CultivationBreakthroughCue> cues = state.Cues ??= new();
        for (int i = 0; i < cues.Count; i++)
        {
            if (cues[i].SystemId != cue.SystemId) continue;
            cues[i] = cue;
            return;
        }
        cues.Add(cue);
    }
}
