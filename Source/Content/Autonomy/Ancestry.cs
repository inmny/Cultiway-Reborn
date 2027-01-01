using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Const;

namespace Cultiway.Content.Autonomy;

/// <summary>跨代计算需要的原版出生索引。沿用旧档字段，独立于图鉴的保留预算。</summary>
internal static class Ancestry
{
    /// <summary>父母表：孩子 ActorData id → (父 id, 母 id)。独立于角色存活，可跨死亡回溯。</summary>
    private static readonly Dictionary<long, (long p1, long p2)> parents = new();

    /// <summary>仅压缩已确认死亡的旧链。离境、降层和资料不全的人继续作为追溯起点。</summary>
    private static readonly HashSet<long> retired = new();
    internal static void Retire(long id)
    {
        if (parents.ContainsKey(id)) retired.Add(id);
    }

    internal static long[] Retired() => retired.ToArray();
    internal static void RestoreRetired(long[] ids)
    {
        retired.Clear();
        if (ids != null) foreach (long id in ids) Retire(id);
    }

    /// <summary>从活动与城册身份保留实际需要的父母对。深度是玩法参数，多个后人共享先祖只走一遍。</summary>
    private static void Prune()
    {
        if (retired.Count == 0) return;
        var needed = new HashSet<long>();
        var queue = new Queue<(long Id,int Depth)>();
        foreach (long id in retired.ToArray())
            if (World.world.units.get(id)?.isAlive() == true || PopulationRegister.InDirectory(id)) retired.Remove(id);
        foreach (var id in parents.Keys)
            if (!retired.Contains(id)) queue.Enqueue((id,0));
        var descendants = new PopulationRegister.Descendants();
        foreach (long id in retired)
            if (descendants.Children(id).Any()) queue.Enqueue((id,1));
        while (queue.Count > 0)
        {
            var (id, depth) = queue.Dequeue();
            if (depth >= KnightSetting.BloodlineMaxGenerations || !parents.TryGetValue(id, out var pair) || !needed.Add(id)) continue;
            if (pair.p1 > 0) queue.Enqueue((pair.p1,depth+1));
            if (pair.p2 > 0) queue.Enqueue((pair.p2,depth+1));
        }
        foreach (long id in retired.ToArray())
        {
            if (needed.Contains(id)) continue;
            parents.Remove(id);
            retired.Remove(id);
        }
    }

    /// <summary>保存已死亡祖先的谱系，后代读档后仍能回溯血脉。</summary>
    internal static Dictionary<long, long[]> CaptureWorldSave()
    {
        Prune();
        var data = new Dictionary<long, long[]>();
        foreach (var entry in parents) data.Add(entry.Key, [entry.Value.p1, entry.Value.p2]);
        return data;
    }

    /// <summary>在人物重算属性前恢复血统，不重新触发出生或毕业。</summary>
    /// <param name="data">待保存或恢复的资料。</param>
    internal static void RestoreWorldSave(Dictionary<long, long[]> data)
    {
        foreach (var entry in data)
            if (entry.Key < 0 || entry.Value?.Length != 2) throw new System.IO.InvalidDataException("骑士谱系无效");
        retired.Clear();
        parents.Clear();
        foreach (var entry in data) parents.Add(entry.Key, (entry.Value[0], entry.Value[1]));
    }

    /// <summary>makeBaby Postfix 调用：记录一次出生的父母关系。</summary>
    internal static void RecordBirth(long child_id, Actor pParent1, Actor pParent2)
    {
        parents[child_id] = (pParent1?.data.id ?? -1L, pParent2?.data.id ?? -1L);
    }

    internal static void ClearWorldState()
    {
        retired.Clear();
        parents.Clear();
    }

    /// <summary>师门图和骑士血统共用姓名无关的家谱键。</summary>
    internal static bool TryParents(long id, out (long p1, long p2) pair) => parents.TryGetValue(id, out pair);

    /// <summary>建立跨代家谱时同时读取已故的中间世代，避免只从在场后人向上查找。</summary>
    internal static IEnumerable<KeyValuePair<long, (long p1, long p2)>> Recorded => parents;
}
