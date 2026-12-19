using System.Collections.Generic;
using Cultiway.Core.Pathfinding;
using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>按真实世界身份保存上个确认时点。顺序稳定时直接读槽位，增删或重排时按编号寻找。</summary>
internal sealed class ActorMotionHistory
{
    /// <summary>池中同号对象仍需同时核对原始资料。</summary>
    internal readonly struct Sample(long id, ActorData identity, Vector3 foot, float height)
    {
        internal readonly long Id = id;
        internal readonly ActorData Identity = identity;
        internal readonly Vector3 Foot = foot;
        internal readonly float Height = height;
    }
    private readonly List<Sample> entries = new();
    private readonly Dictionary<long, int> slots = new();
    private PathWorldKey owner;
    internal int Count => entries.Count;

    /// <summary>跨世界的历史绝不能形成扫掠。</summary>
    internal void Bind(PathWorldKey world)
    {
        if (owner == world) return;
        Clear();
        owner = world;
    }

    /// <summary>取实际前态，传送和重生不连接到旧人物。</summary>
    internal bool Read(Actor actor, int position, out Sample sample)
    {
        sample = default;
        if ((position >= entries.Count || entries[position].Id != actor.id) &&
            !slots.TryGetValue(actor.id, out position)) return false;
        sample = entries[position];
        return ReferenceEquals(sample.Identity, actor.data);
    }

    /// <summary>顺序改变时只重写受影响编号。删除旧槽时需保留已经前移的条目。</summary>
    internal void Put(int index, Sample sample)
    {
        if (index == entries.Count)
        {
            entries.Add(sample);
            slots[sample.Id] = index;
            return;
        }
        if (entries[index].Id != sample.Id)
        {
            Forget(index);
            slots[sample.Id] = index;
        }
        entries[index] = sample;
    }

    /// <summary>更新瞬移、变形或解除控制后的起始点。</summary>
    internal void ResetPosition(Actor actor)
    {
        if (slots.TryGetValue(actor.id, out int index))
            entries[index] = new Sample(actor.id, actor.data, SpatialActorPose.Foot(actor), SpatialActorPose.Height(actor));
    }

    private void Forget(int index)
    {
        long id = entries[index].Id;
        if (slots.TryGetValue(id, out int found) && found == index) slots.Remove(id);
    }

    internal void Finish(int count)
    {
        for (int i = count; i < entries.Count; i++) Forget(i);
        if (count < entries.Count) entries.RemoveRange(count, entries.Count - count);
    }

    internal void Clear()
    {
        slots.Clear();
        entries.Clear();
    }
}
