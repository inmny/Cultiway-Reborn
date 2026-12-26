using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>一笔已发射的降水。只保留到计划时点，按落点序号认领，永不随镜头补发。</summary>
    internal sealed class Delivery(Sky sky, int index, int tile, Matter material)
    {
        internal readonly Sky Source = sky;
        internal readonly int Number = index, Tile = tile;
        internal readonly Matter Material = material;
        internal Drop Body;
        internal long Ticket;
        internal bool Arrived;
        internal double TouchTime;
        internal bool Flying => !Arrived && Body != null && Body.active && Body.getCasterId() == Ticket;
    }

    /// <summary>互不共享的短期飞行登记。持久事实只有已消费序号和天象时钟。</summary>
    [JsonIgnore] internal readonly List<Delivery> Falling = new();
    [JsonIgnore] internal int Dispatched, Received, TimedOut, Misplaced;
    [JsonIgnore] internal double MaxArrivalError;
    [JsonIgnore] private long serial;

    /// <summary>专用的无副作用雨滴资产只向所属世界交还落点，不调用任何天气作用。</summary>
    internal static void Land(Drop drop, WorldTile tile, string asset)
    {
        var world = Current;
        foreach (var row in world.Falling)
        {
            if (!ReferenceEquals(row.Body, drop) || row.Ticket != drop.getCasterId() || row.Arrived) continue;
            if (row.Tile != tile.tile_id) { world.Misplaced++; return; }
            row.Arrived = true;
            row.TouchTime = World.world.getCurWorldTime();
            return;
        }
    }

    /// <summary>消费编号后只允许正式时间线结算。读档、跳帧或池满时使用同一预定格。</summary>
    private WorldTile Claim(Sky sky, int index, WorldTile planned)
    {
        for (int i = Falling.Count - 1; i >= 0; i--)
        {
            var row = Falling[i];
            if (!ReferenceEquals(row.Source, sky) || row.Number != index) continue;
            Falling.RemoveAt(i);
            if (!row.Arrived) { TimedOut++; return planned; }
            Received++;
            MaxArrivalError = Math.Max(MaxArrivalError, World.world.getCurWorldTime() - row.TouchTime);
            return World.world.tiles_list[row.Tile];
        }
        return planned;
    }

    /// <summary>主世界真实主滴数独立于可见性和人口。原版直落在小于一倍尺寸时每秒移动 7.5 倍速度。</summary>
    private void Dispatch(Sky sky, double month)
    {
        var plan = sky.Plan;
        if (plan.Rain < 0 || Falling.Count >= 32 || !ReferenceEquals(this, Current)) return;
        var kind = plan[plan.Rain].Material;
        var asset = WorldboxGame.Drops.WeatherDrop(kind);
        float speed = 7.5f * asset.falling_speed;
        int j = sky.Hits;
        for (; j < sky.Count && Falling.Count < 32; j++)
        {
            double remaining = sky.SecondsUntil(j, month);
            if (remaining > 10f / speed) break;
            if (remaining <= 0 || !sky.Sends(j, Act.Pour)) continue;
            bool sent = false;
            foreach (var pending in Falling)
                if (ReferenceEquals(sky, pending.Source) && pending.Number == j) { sent = true; break; }
            if (sent) continue;
            var p = sky.Landing(j);
            var tile = World.world.GetTile((int)p.x, (int)p.y);
            if (tile == null) continue;
            var row = new Delivery(sky, j, tile.tile_id, kind) { Ticket = -(++serial + 1) };
            row.Body = World.world.drop_manager.spawn(tile, asset, (float)remaining * speed, pCasterId: row.Ticket);
            Falling.Add(row);
            Dispatched++;
        }
    }
}
