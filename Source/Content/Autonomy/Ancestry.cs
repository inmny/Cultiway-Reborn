using System.Collections.Generic;

namespace Cultiway.Content.Autonomy;

/// <summary>跨代计算需要的原版出生索引。沿用旧档字段，独立于图鉴的保留预算。</summary>
internal static class Ancestry
{
    /// <summary>父母表：孩子 ActorData id → (父 id, 母 id)。独立于角色存活，可跨死亡回溯。</summary>
    private static readonly Dictionary<long, (long p1, long p2)> parents = new();

    /// <summary>保存已死亡祖先的谱系，后代读档后仍能回溯血脉。</summary>
    internal static Dictionary<long, long[]> CaptureWorldSave()
    {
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
        parents.Clear();
    }

    /// <summary>师门图和骑士血统共用姓名无关的家谱键。</summary>
    internal static bool TryParents(long id, out (long p1, long p2) pair) => parents.TryGetValue(id, out pair);
}
