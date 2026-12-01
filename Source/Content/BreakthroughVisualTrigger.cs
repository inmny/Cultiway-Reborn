using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Progression;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>
///     触发突破异象的工具类，负责写入状态组件。
/// </summary>
internal static class BreakthroughVisualTrigger
{
    /// <summary>
    ///     只响应仙道大境界提交；其他体系可通过同一生命周期入口注册自己的表现。
    /// </summary>
    public static void OnProgressionCommitted(ProgressionCommittedEvent evt)
    {
        if (evt.Cultisys != Cultisyses.Xian || evt.Kind != ProgressionKind.Major) return;
        TryTriggerXian(evt.Actor, evt.FromLevel, evt.ToLevel);
    }

    /// <summary>在表现系统启用且目标境界存在定义时初始化仙道突破视觉状态。</summary>
    private static void TryTriggerXian(ActorExtend ae, int fromLevel, int toLevel)
    {
        var manager = BreakthroughVisualManager.Instance;
        if (manager == null || !manager.Enabled) return;
        if (toLevel <= fromLevel) return;

        var def = manager.GetDefinition((byte)toLevel);
        if (def == null) return;

        ref var state = ref EnsureState(ae);
        state.last_level = (byte)Mathf.Clamp(fromLevel, 0, byte.MaxValue);
        state.visual_level = (byte)Mathf.Clamp(toLevel, 0, byte.MaxValue);
        state.visual_timer = def.Duration;
        state.rng_seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
        state.flags = 0;
    }

    /// <summary>取得角色的突破状态组件；缺失时先创建默认组件。</summary>
    private static ref XianBreakthroughState EnsureState(ActorExtend ae)
    {
        if (!ae.E.HasComponent<XianBreakthroughState>())
        {
            ae.E.AddComponent(new XianBreakthroughState());
        }

        return ref ae.E.GetComponent<XianBreakthroughState>();
    }
}
