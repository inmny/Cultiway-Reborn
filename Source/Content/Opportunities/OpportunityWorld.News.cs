using System;
using System.Collections.Generic;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Components;
using Friflo.Engine.ECS;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content;

/// <summary>来源跟着唯一原物保存。旧址的得器人是历史身份，不能作为当前产权依据。</summary>
internal struct RelicOrigin : IComponent
{
    public long Site;
}

internal sealed partial class OpportunityWorld
{
    internal sealed partial class Site
    {
        [JsonIgnore] internal Entity Carried;
        public HashSet<string> Announced = new();
        internal bool Holds(ActorExtend actor) => actor != null && !Carried.IsNull &&
            actor.E.TryGetRelation<InventoryRelation, Entity>(Carried, out _);
    }

    // 同类区域消息有全图上限。单个地点的阶段键随存档保存，复原不播放。
    private readonly Dictionary<string, double> nextNotice = new();
    [JsonIgnore] internal int PublishedNotices;
    [JsonIgnore] internal WorldLogMessage LastNotice;

    internal void Notify(WorldLogAsset asset, string kind, WorldTile tile, string who, string where, bool major = false)
    {
        if (asset == null || tile == null || !WorldChronicle.Active) return;
        double now = World.world.getCurWorldTime();
        string bucket = kind.StartsWith("Sky/", StringComparison.Ordinal) ? "Sky/" : kind;
        if (!major && nextNotice.TryGetValue(bucket, out var due) && due > now) return;
        nextNotice[bucket] = now + 8;
        var message = new WorldLogMessage(asset, kind, who ?? "", where ?? "")
        {
            location = new Vector2(tile.x, tile.y)
        };
        message.add();
        LastNotice = message;
        PublishedNotices++;
    }

    internal void PublicEvent(Site site, Actor actor, string kind)
    {
        if (!site.Announced.Add(kind)) return;
        var asset = kind == "Reveal" ? WorldLogs.LogPhenomenon :
            kind == "Succession" ? WorldLogs.LogTeaching : WorldLogs.LogExpedition;
        Notify(asset, site.Lot > 0 ? "Harvest" + kind : kind, site.Ground, actor?.getName(), site.Name, kind is "Reveal" or "Succession");
    }
}
