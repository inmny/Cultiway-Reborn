using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Cultiway.Core.Visuals.ActorActions;

/// <summary>一次正式行动负责整个人物；仅在需要时暂缓原版移动或接管高度。</summary>
internal sealed class ActorActionControl(long actor, bool movement, bool height) : IDisposable
{
    private static readonly ConcurrentDictionary<long, ActorActionControl> active = new();
    private static readonly ICollection<KeyValuePair<long, ActorActionControl>> entries = active;
    private readonly long actorId = actor;
    private readonly bool controlsMovement = movement;
    private readonly bool controlsHeight = height;

    /// <summary>检查这次行动本身仍在运行，供外力、收尾和接触复查。</summary>
    internal bool IsHeld => active.TryGetValue(actorId, out ActorActionControl owner) && owner == this;

    /// <summary>人物能同时有独立的状态和离手效果，每人只有一个在执行的整人动作。</summary>
    internal static ActorActionControl TryStart(long actor, bool stopMovement = true, bool controlsHeight = false)
    {
        if (actor == 0 || active.ContainsKey(actor)) return null;
        var action = new ActorActionControl(actor, stopMovement, controlsHeight);
        return active.TryAdd(actor, action) ? action : null;
    }

    /// <summary>查询人物是否仍有正在执行的主动作。</summary>
    internal static bool IsBusy(long actor) => active.ContainsKey(actor);

    /// <summary>仅在实际动作要求时暂停原版步伐或朝向。</summary>
    internal static bool StopsMovement(long actor) =>
        active.TryGetValue(actor, out ActorActionControl action) && action.controlsMovement;

    /// <summary>在腾跃等正式行动中由对应执行者推进高度。</summary>
    internal static bool ControlsHeight(long actor) =>
        active.TryGetValue(actor, out ActorActionControl action) && action.controlsHeight;

    /// <summary>只交还本次取得的控制。</summary>
    public void Dispose() => entries.Remove(new(actorId, this));

    /// <summary>切换地图时释放全部行动控制。</summary>
    internal static void Clear() => active.Clear();
}
