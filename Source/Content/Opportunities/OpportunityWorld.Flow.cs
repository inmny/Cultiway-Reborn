using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Chronicles;
using Cultiway.Content.Components;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    [Flags]
    internal enum Wave { None = 0, Bloom = 1, Wild = 2, Loss = 4, Drought = 8 }

    /// <summary>输入与输出均为纯值。各段独立计算候选量，不读世界或实体。</summary>
    internal readonly struct Transfer(double bloom, double pack, double loss, double pass)
    {
        internal readonly double Bloom = bloom, Pack = pack, Loss = loss, Pass = pass;
        internal Transfer Proposed() => new(Bloom * .12 * Pass, Pack * .08 * Pass, Loss * .06 * Pass, Pass);
    }

    internal static Transfer[] Compute(Transfer[] entries, bool parallel)
    {
        var next = new Transfer[entries.Length];
        Project(entries, next, entries.Length, parallel);
        return next;
    }

    private static void Project(Transfer[] entries, Transfer[] next, int count, bool parallel)
    {
        if (parallel) Parallel.For(0, count, i => next[i] = entries[i].Proposed());
        else for (int i = 0; i < count; i++) next[i] = entries[i].Proposed();
    }

    [JsonIgnore] private readonly List<(Tide from, int tile)> routes = new();
    [JsonIgnore] private readonly List<int> order = new();
    [JsonIgnore] private Transfer[] pending = Array.Empty<Transfer>(), proposals = Array.Empty<Transfer>();

    /// <summary>一处每月向一条实际下游或相邻陆地支路扩散，交换总量按接收能力截断。</summary>
    private void Flow(long month)
    {
        routes.Clear();
        order.Clear();
        if (pending.Length < Regions.Count)
        {
            pending = new Transfer[Regions.Count * 2];
            proposals = new Transfer[pending.Length];
        }
        order.AddRange(Regions.Keys);
        order.Sort();
        var field = WorldboxGame.I.SpiritVeins;
        foreach (int key in order)
        {
            var source = Regions[key];
            source.Downstream = -1;
            if (source.Peak < 6) continue;
            var point = World.world.tiles_list[source.Tile];
            var vein = field.GetSectionAtTile(source.Tile);
            uint index = FortuneSample.Mix(source.Tile, month, 12);
            int target = -1;
            if (vein?.DownstreamSectionIds.Length > 0)
            {
                var next = field.GetSection(vein.DownstreamSectionIds[index % vein.DownstreamSectionIds.Length]);
                if (next != null && Cell(World.world.tiles_list[next.CenterTileId]) != key) target = next.CenterTileId;
            }
            double rate = target >= 0 ? Math.Min(1, Math.Max(0, vein.Patency)) : .36;
            if (target < 0)
            {
                int direction = (int)(index % 4);
                var adjacent = World.world.GetTile(point.x + (direction == 0 ? 32 : direction == 1 ? -32 : 0), point.y + (direction == 2 ? 32 : direction == 3 ? -32 : 0));
                if (adjacent == null || !adjacent.Type.ground) continue;
                target = adjacent.tile_id;
            }
            pending[routes.Count] = new Transfer(source.Bloom, source.Wild, source.Loss, rate);
            routes.Add((source, target));
        }
        if (routes.Count == 0) return;
        Project(pending, proposals, routes.Count, routes.Count >= 128);
        static void Move(ref double from, ref double to, double desired)
        {
            double amount = Math.Min(from, Math.Min(Math.Max(0, 60 - to), desired));
            from -= amount;
            to += amount;
        }
        for (int i = 0; i < routes.Count; i++)
        {
            var (from, tile) = routes[i];
            int key = Cell(World.world.tiles_list[tile]);
            if (!Regions.TryGetValue(key, out var to))
                Regions.Add(key, to = new Tide { Tile = tile, Last = month, Element = from.Element });
            var plan = proposals[i];
            double prior = to.Bloom + to.Wild + to.Loss;
            Move(ref from.Bloom, ref to.Bloom, plan.Bloom);
            Move(ref from.Wild, ref to.Wild, plan.Pack);
            Move(ref from.Loss, ref to.Loss, plan.Loss);
            if (to.Bloom + to.Wild + to.Loss > prior) from.Downstream = to.Tile;
        }
    }

    /// <summary>每个通道独立起落，有两个阈值，避免边界反复触发。</summary>
    private void Waves(Tide t, FortuneWorld.Pool land, long month)
    {
        var ground = World.world.tiles_list[t.Tile];
        void Phase(Wave channel, double level)
        {
            if (level <= 4) { t.Active &= ~channel; return; }
            if (level < 12 || (t.Active & channel) != 0) return;
            t.Active |= channel;
            string kind = channel.ToString();
            if (WorldChronicle.Active)
            {
                var at = new HistoryStamp(World.world.getCurWorldTime(), WorldCalendar.Year(World.world.getCurWorldTime()), x: ground.x, y: ground.y);
                WorldChronicle.Book.Append(new Fact(at, "Phenomenon", new[] { new Witness("area:" + Cell(ground), "", "place") }, kind, major: true));
                Notify(WorldLogs.LogPhenomenon, kind, ground, "", "");
            }
        }
        Phase(Wave.Bloom, t.Bloom);
        Phase(Wave.Wild, t.Wild);
        Phase(Wave.Loss, t.Loss);
        if (land != null)
        {
            t.Dry = Math.Max(0, Math.Min(30, t.Dry + (land.Full < .08 || t.Exhaustion > .74 ? 1 : -2)));
            Phase(Wave.Drought, t.Dry);
            if (t.Dry >= 12) t.Bloom *= .8;
        }
        if (t.Loss >= 12) t.Scar = Math.Min(36, t.Scar + 1);
        else if (t.Scar > 0) t.Scar = Math.Max(0, t.Scar - .25);
        if ((t.Active & Wave.Wild) != 0 && month >= t.MigrateAfter)
        {
            t.MigrateAfter = month + 3;
            int left = 4;
            foreach (var actor in Finder.getUnitsFromChunk(ground, 2, 30))
            {
                if (actor?.current_tile == null || !actor.isAlive() || actor.has_attack_target || actor.isInsideSomething() ||
                    actor.asset.civ || !actor.TryReadExtend(out var owner) ||
                    !(owner.HasCultisys<Yao>() || owner.HasComponent<YaoAwakeningPotential>()) ||
                    ModClass.I.SubWorldManager.IsAway(actor) || ControllableUnit.isControllingUnit(actor) ||
                    MainWorldActorTasks.Instance.Owns(actor) || !actor.current_tile.isSameIsland(ground) ||
                    Math.Abs(actor.current_tile.x - ground.x) + Math.Abs(actor.current_tile.y - ground.y) < 4) continue;
                if (MainWorldActorTasks.Instance.TryJourney(actor, ground, false, _ => { }))
                {
                    t.Migrants++;
                    if (--left == 0) break;
                }
            }
        }
    }
}
