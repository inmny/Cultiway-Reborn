using Friflo.Engine.ECS;
using System.Collections.Generic;
using Cultiway.Abstract;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Content.Crafting;

/// <summary>每个有未结药力的空间一张到期表。登记、换界、伤害和结算都在主线程，后台不接触人物。</summary>
internal sealed class ElixirCourseSystem : BaseSystem, IWorldStateClearable
{
    /// <summary>空间没有剩余疗程时回收，零号为主图。</summary>
    private static readonly SortedDictionary<long, (SubWorldRuntime Space, DecisionSpace Queue)> queues = new();
    /// <summary>跨界通知发生在原归属解除前，下一次结算前统一按真实归属重挂。</summary>
    private static readonly Dictionary<long, ActorExtend> moving = new();
    /// <summary>法术命中可能还在遍历法体，提交反击推迟至安全位置。</summary>
    private static readonly SortedDictionary<long, (ActorExtend Owner, Actor Attacker, long Id)> hits = new();
    private static readonly List<long> consumed = new();
    private static readonly List<(ActorExtend Owner, Actor Attacker, long Id)> pending = new();

    /// <summary>全局只安装一次，无逐人委托。</summary>
    internal ElixirCourseSystem()
    {
        SubWorldRuntime.StepCompleted += UpdateSpace;
        SubWorldManager.PersonalClockShifted += DoseTrack.Shift;
        MedicineEvents.Attach();
        ActorExtend.DamageSettled += (owner, source, lost, _, _) =>
        {
            if (lost <= 0 || !owner.E.HasComponent<ElixirCourse>()) return;
            var attacker = source as Actor;
            hits[owner.Base.id] = (owner, attacker, attacker?.data?.id ?? 0);
        };
    }

    /// <summary>只在已知人物完成装载后使用所在世界。</summary>
    internal static void Rebind(ActorExtend owner)
    {
        long id = owner.Base.id;
        foreach (var entry in queues.Values) entry.Queue.Remove(id);
        hits.Remove(id);
        moving[id] = owner;
    }

    /// <summary>末丸结束时只取消本人的预约。</summary>
    internal static void Unschedule(ActorExtend owner)
    {
        foreach (var slot in queues.Values) slot.Queue.Remove(owner.Base.id);
        moving.Remove(owner.Base.id);
        hits.Remove(owner.Base.id);
    }

    /// <summary>一次只预约下一次到期，不按层数建立事件。</summary>
    internal static void Schedule(ActorExtend owner, double at)
    {
        ModClass.I.SubWorldManager.Locate(owner.Base, out var space, out _);
        long key = space?.InstanceId ?? 0;
        if (!queues.TryGetValue(key, out var slot) || slot.Space != space)
            queues[key] = slot = (space, new DecisionSpace());
        slot.Queue.Schedule(owner.Base.id, at);
    }

    /// <summary>只处理真实受击和到期者。登记人口休眠时另由人口册到期唤醒。</summary>
    protected override void OnUpdateGroup()
    {
        base.OnUpdateGroup();
        UpdateSpace(null);
    }

    /// <summary>主图暂停时洞天仍可单独走时。只读取本空间队首和已经发生的受击。</summary>
    private static void UpdateSpace(SubWorldRuntime space)
    {
        if (queues.Count == 0 && moving.Count == 0 && hits.Count == 0) return;
        foreach (var owner in moving.Values)
            if (!owner.E.IsNull && owner.E.TryGetComponent(out ElixirCourse state) && owner.Base?.data != null)
                Schedule(owner, state.NextAt);
        moving.Clear();
        foreach (var pair in hits)
        {
            if (!pair.Value.Owner.E.IsNull && pair.Value.Owner.Base?.data != null)
            {
                ModClass.I.SubWorldManager.Locate(pair.Value.Owner.Base, out var place, out _);
                if (place != space) continue;
                pending.Add(pair.Value);
            }
            consumed.Add(pair.Key);
        }
        foreach (long id in consumed) hits.Remove(id);
        consumed.Clear();
        foreach (var hit in pending)
            if (!hit.Owner.E.IsNull && hit.Owner.Base?.data != null)
                Run(hit.Owner, true, hit.Attacker?.data?.id == hit.Id ? hit.Attacker : null);
        pending.Clear();
        long key = space?.InstanceId ?? 0;
        if (!queues.TryGetValue(key, out var slot) || slot.Space != space) return;
        var queue = slot.Queue;
        double now = space?.Clock.LocalTime ?? World.world.getCurWorldTime();
        while (queue.Take(now, out long id))
        {
            var actor = World.world.units.get(id);
            if (actor?.data == null || !actor.isAlive() || !actor.TryGetExtend(out var owner)) continue;
            ModClass.I.SubWorldManager.Locate(actor, out var actual, out _);
            if (space != actual) { Rebind(owner); continue; }
            Run(owner, false, null);
        }
        if (queue.Empty) queues.Remove(key);
    }

    /// <summary>先撤销旧预约，末段先移除状态再结算反噬。</summary>
    private static void Run(ActorExtend owner, bool hurt, Actor attacker)
    {
        if (!owner.E.TryGetComponent(out ElixirCourse course) || !owner.Base.isAlive()) return;
        if (hurt)
            foreach (var slot in queues.Values) slot.Queue.Remove(owner.Base.id);
        course.Settle(owner, hurt, attacker);
    }

    /// <summary>切图时释放人物和本地时钟引用。</summary>
    void IWorldStateClearable.ClearWorldState()
    {
        queues.Clear();
        pending.Clear();
        hits.Clear();
        moving.Clear();
        consumed.Clear();
    }
}
