using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Content.Autonomy;

/// <summary>统计和地图使用同一份归属。原版对象仍按自身单位列表执行模拟。</summary>
internal static partial class PopulationRegister
{
    private static readonly Dictionary<IMetaObject, int> residentsByOwner = new();
    private static bool countsDirty;
    private static int countsFrame = -1;

    /// <summary>原版编号表即时改变，枚举表在下一次批处理才更新。只对正在交接的人修正这个时间差。</summary>
    private static readonly List<(Actor Actor, ActorData Data, bool Enter)> handoffs = new();

    /// <summary>世界人数按原版实际枚举集合补差，统计窗口按原版编号表补差。</summary>
    internal static int PendingChange(bool enumerated)
    {
        int delta = 0;
        for (int i = handoffs.Count - 1; i >= 0; i--)
        {
            var (actor, data, enter) = handoffs[i];
            bool same = actor.data == data;
            bool registered = same && World.world.units.get(data.id) == actor;
            bool listed = same && World.world.units.getSimpleList().Contains(actor);
            if (!same || enter && !registered || listed == enter && registered == enter)
            {
                handoffs.RemoveAt(i);
                continue;
            }
            if ((enumerated ? listed : registered) != enter) delta += enter ? 1 : -1;
        }
        return delta;
    }

    internal static void BindStatistics()
    {
        var total = AssetManager.statistics_library.get("world_statistics_population_total");
        var readUnits = total.long_action;
        total.long_action = asset => readUnits(asset) + WithResidents(0) + PendingChange(false);
    }

    private static void ClearCounts()
    {
        residentsByOwner.Clear();
        handoffs.Clear();
        countsFrame = -1;
        countsDirty = true;
    }

    internal static int WithResidents(int active)
    {
        if (World.world?.cities == null || World.world.map_stats == null) return active;
        // 载入过程中原版会在城市恢复前查询世界总数。此处直接读各城已经汇总的人数。
        long total = active + DisplacedCount() + DomainCount();
        foreach (var town in World.world.cities.list)
            if (town?.data != null && town.isAlive()) total += Count(town);
        return (int)Math.Min(int.MaxValue, total);
    }

    internal static int DisplayedCount(IMetaObject owner)
    {
        if (owner is City city) return Residents(city);
        if (owner is WorldObject world) return WithResidents(world.countUnits());
        RefreshCounts();
        return owner.countUnits() + residentsByOwner.GetValueOrDefault(owner);
    }

    // 地图绘制会按成员数量反复排序。同一帧复用同一份归属，居民交接时立即失效。
    private static void RefreshCounts()
    {
        if (!countsDirty && countsFrame == Time.frameCount) return;
        countsFrame = Time.frameCount;
        countsDirty = false;
        residentsByOwner.Clear();
        foreach (var town in World.world.cities.list)
        {
            if (town?.data == null || !town.isAlive()) continue;
            var book = Local(town);
            if (book.Count == 0) continue;
            Add(town.kingdom, book.Count);
            Add(town.kingdom?.getAlliance(), book.Count);
            Add(town.culture, book.Count);
            Add(town.language, book.Count);
            Add(town.religion, book.Count);
            if (book.MembershipRevision != book.Revision)
            {
                book.Membership.Clear();
                foreach (var row in book.Residents)
                {
                    Include(MetaType.Subspecies, row.Subspecies, row.People);
                    Include(MetaType.Clan, row.Clan, row.People);
                    Include(MetaType.Family, row.Home, row.People);
                }
                book.MembershipRevision = book.Revision;
            }
            foreach (var pair in book.Membership)
                Add(pair.Key.Type.getAsset().get(pair.Key.Id) as IMetaObject, pair.Value);

            void Include(MetaType type, long id, int count)
            {
                if (id > 0) book.Membership[(type, id)] = book.Membership.GetValueOrDefault((type, id)) + count;
            }
        }

        static void Add(IMetaObject group, int count)
        {
            if (group != null) residentsByOwner[group] = residentsByOwner.GetValueOrDefault(group) + count;
        }
    }

    private sealed partial class Census
    {
        [Newtonsoft.Json.JsonIgnore] public long MembershipRevision = -1;
        [Newtonsoft.Json.JsonIgnore] public readonly Dictionary<(MetaType Type, long Id), int> Membership = new();
    }
}
