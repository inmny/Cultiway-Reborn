using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Core;
using Cultiway.Core.Persistence;

namespace Cultiway.Content.Persistence;

/// <summary>由技能确实施加的原版限时状态。原版仍负责免疫、属性、每跳作用和移除。</summary>
internal static class NativeStatusTimers
{
    /// <summary>按原版时钟记绝对终点。进城册后不会因为反复调回人物而重得时长。</summary>
    internal sealed class Timer
    {
        /// <summary>游戏秒。</summary>
        public double Until;
        /// <summary>周期状态距离下次作用的游戏秒。</summary>
        public float Next;
    }

    /// <summary>只追踪被认可的实例。换图清表，死亡时不阻止人物资料回收。</summary>
    private static ConditionalWeakTable<ActorData, Dictionary<string, Status>> applied = new();

    /// <summary>用人物的公共存档分区，未携带这些状态时不产生记录。</summary>
    internal static void Initialize()
    {
        var saves = ModClass.I.WorldSaves;
        saves.WorldCleared += () => applied = new();
        saves.Actors.Register(new SaveSection<ActorExtend, Dictionary<string, Timer>>(
            "native_timers", "限时状态", 1, Capture, Restore));
    }

    /// <summary>只记录成功取得的原版实例，不能由一次尝试续期。</summary>
    /// <param name="actor">真实受术者。</param>
    /// <param name="status">原版已接纳的状态。</param>
    internal static void Remember(Actor actor, Status status) =>
        applied.GetOrCreateValue(actor.data)[status.asset.id] = status;

    /// <summary>读原件当前的倒计时，已净化、已消失或已替换的状态不再写入。</summary>
    private static Dictionary<string, Timer> Capture(ActorExtend owner)
    {
        var actor = owner.Base;
        if (actor?.data == null || !applied.TryGetValue(actor.data, out var list)) return null;
        Dictionary<string, Timer> result = null;
        foreach (var pair in list)
        {
            var status = pair.Value;
            if (!actor.getStatusesDict().TryGetValue(pair.Key, out var current) || current != status ||
                status.is_finished || status.sim_object != actor) continue;
            double remaining = status.getRemainingTime();
            if (!(remaining > 0 && remaining < double.PositiveInfinity)) continue;
            (result ??= new())[pair.Key] = new Timer
            {
                Until = World.world.getCurWorldTime() + remaining, Next = status._action_timer
            };
        }
        return result;
    }

    /// <summary>只续存仍有效的时段，不再执行获得时的受击、声音和任务取消。</summary>
    private static void Restore(ActorExtend owner, Dictionary<string, Timer> records)
    {
        var actor = owner.Base;
        foreach (var pair in records)
        {
            var asset = AssetManager.status.get(pair.Key);
            double remaining = pair.Value.Until - World.world.getCurWorldTime();
            if (asset == null || !(remaining > 0 && remaining <= float.MaxValue)) continue;
            var status = Resume(actor, asset, (float)remaining);
            if (asset.action != null) status._action_timer = pair.Value.Next;
            Remember(actor, status);
        }
    }

    /// <summary>读档和城册交接都只恢复一份实际状态。</summary>
    /// <param name="actor">恢复身份的人物。</param>
    /// <param name="asset">原版状态资料。</param>
    /// <param name="duration">剩余时长。</param>
    internal static Status Resume(Actor actor, StatusAsset asset, float duration)
    {
        if (!actor.getStatusesDict().TryGetValue(asset.id, out var status))
        {
            status = World.world.statuses.newStatus(actor, asset, duration);
            actor._active_status_dict.Add(asset.id, status);
            actor._has_any_status_cached = true;
            actor.setStatsDirty();
        }
        else if (status.getRemainingTime() < duration) status.setDuration(duration);
        return status;
    }
}
