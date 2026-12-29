using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.SubWorlds.Runtime;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>超过三阶的独立升境，在实际立起的场地上凝聚。掌、掌、额各有自己的落点和期限。</summary>
    internal sealed class Effigy
    {
        /// <summary>初次确认的实物。以位标记已成、仍存与已接到地脉的部位。</summary>
        public List<Footing> Pins = new(3);
        public int Made, Live, Reached;
        /// <summary>实际供给、回到地面的清灵、天气和移交出去的批号。</summary>
        public float Paid, Released;
        public long Relic;
        public double Last;
        public bool Ended;

        internal void Validate()
        {
            if (Pins == null || Pins.Count is < 1 or > 3 || Made is < 1 or > 7 ||
                (Live & ~Made) != 0 || (Reached & ~Made) != 0 || !double.IsFinite(Last + Paid + Released) ||
                Paid <= 0 || Released < 0 || Released > Paid + .001f ||
                Pins.Any(p => p == null || p.Cell < 0 || p.Building <= 0 || p.Slot is < 0 or > 2) ||
                Pins.Select(p => p.Slot).Distinct().Count() != Pins.Count ||
                Made != Pins.Sum(p => 1 << p.Slot) || Pins.Select(p => p.Cell).Distinct().Count() != Pins.Count)
                throw new InvalidDataException("法身支点与交割结果不符");
        }
    }

    /// <summary>真实劫程完成一轮后，沿该轮第一股风的来向收拢少量清灵。只转移实收，满格退回。</summary>
    internal static void Wake(Actor actor, Vector2 origin, Vector2 start)
    {
        if (!WorldInfluence.Allows(WorldImpact.Energy) || !WorldWakanService.IsInitialized ||
            ModClass.I.SubWorldManager.IsAway(actor)) return;
        var source = World.world.GetTile(Mathf.FloorToInt(start.x), Mathf.FloorToInt(start.y));
        var target = World.world.GetTile(Mathf.FloorToInt(origin.x), Mathf.FloorToInt(origin.y));
        if (WorldInfluence.Protected(source) || WorldInfluence.Protected(target)) return;
        float taken = WorldWakanService.WithdrawClean(source.tile_id, .16f);
        if (taken <= 0) return;
        float used = WorldWakanService.AddClean(target.tile_id, taken);
        if (used < taken) WorldWakanService.AddClean(source.tile_id, taken - used);
        if (used <= 0 || !WorldInfluence.Allows(WorldImpact.Surface)) return;
        bool wet = WorldInfluence.IsWet(source);
        WorldInfluence.Relieve(source, false, wet);
        SurfaceAftermath.Record(source, SpellV4Decorations.Wind, used * 6, (origin - start).normalized, wet);
    }

    /// <summary>所有来源共用同一笔余额。原有设施优先，按可用空间和余量逐件立起。</summary>
    private float Embody(Sign sign, float left, SubWorldRuntime room = null, float rate = 1)
    {
        float paid = Settle(sign, left, room, rate);
        var src = sign.Source;
        if (paid <= 0 || src.Rank < 4 || src.Level <= 0 || sign.Body != null) return paid;
        var land = new OmenSpace(room);
        var body = new Effigy();
        float price = .16f * rate;
        for (int slot = 0; slot < 3 && left - paid >= price; slot++)
        {
            for (int i = 0; i < 5; i++)
            {
                int x = slot == 2 ? (i + 1) / 2 * (i % 2 == 0 ? 1 : -1) : (slot == 0 ? -1 : 1) * (4 + i / 3);
                int y = slot == 2 ? 4 : 1 - i % 3;
                int cell = land.At((int)src.X + x, (int)src.Y + y);
                if (cell < 0 || Reserved(land.Id, cell) || !Install(land, body.Pins, cell,
                        slot == 2 ? Buildings.BrowSeal : Buildings.PalmSeal, null)) continue;
                body.Pins[body.Pins.Count - 1].Slot = slot;
                body.Made |= 1 << slot;
                body.Paid += price;
                paid += price;
                break;
            }
        }
        if (body.Made == 0) return paid;
        body.Live = body.Made;
        sign.Body = body;
        land.Publish();
        return paid;
    }

    /// <summary>主图和内景取各自的时钟、阵心及建筑编号。心毁全散，断掌不牵连另一侧。</summary>
    private bool BodySpace(Sign sign, out OmenSpace land)
    {
        long id = sign.Source.Space;
        SubWorldRuntime room = null;
        if (id != 0 && !ModClass.I.SubWorldManager.TryGet(id, out room))
        {
            land = default;
            return false;
        }
        land = new OmenSpace(room);
        return true;
    }

    private void CheckBody(Sign sign, float phase)
    {
        if (sign.Body is not { Ended: false } body || !BodySpace(sign, out var land)) return;
        if (phase < body.Last + .009 && phase < 1 && sign.Step >= 5) return;
        body.Last = phase;
        bool heart = false;
        foreach (var c in Crossings)
            if (c.Event == sign.Id) heart = !c.Closed && HasAnchor(land, c) && CrossingPlan.Find(c.Recipe).Enabled();
        foreach (var d in Domains)
            if (d.Event == sign.Id)
            {
                var root = d.Parts[0];
                heart = !d.Closed && d.Plan.Allowed && land.Standing(root.Cell, root.Building, root.Asset);
            }
        if (!heart || land.Closing) { ReleaseBody(sign); return; }
        foreach (var pin in body.Pins)
        {
            if (pin.Gone || land.Standing(pin.Cell, pin.Building, pin.Asset)) continue;
            pin.Gone = true;
            body.Live &= ~(1 << pin.Slot);
        }
    }

    /// <summary>每个部位只响应对应的一轮。双掌各打下一岸堤基，额心留下的材料继续由天地灵物养成。</summary>
    private void ReceiveWave(Sign sign, int band)
    {
        if (sign.Body is not { Ended: false } body || (body.Live & 1 << band) == 0 ||
            !BodySpace(sign, out var land)) return;
        var pin = body.Pins.Find(p => p.Slot == band);
        if (pin == null || !land.Standing(pin.Cell, pin.Building, pin.Asset)) return;
        body.Reached |= 1 << band;
        float share = body.Paid / body.Pins.Count;
        if (band < 2)
        {
            foreach (var c in Crossings)
                if (c.Event == sign.Id) c.Banks |= 1 << band;
        }
        if (land.Id == 0)
        {
            var tile = World.world.tiles_list[pin.Cell];
            if (band == 2 && WorldInfluence.Allows(WorldImpact.Minerals))
            {
                // 只认真实落地的额印。灵物另有成熟期、采收工时与同地限额。
                var lot = SeedTreasure(tile, Prize.Fragment, sign.Source.Element, sign.Source.Seed);
                if (lot != null)
                {
                    lot.SourceFact = sign.FactId;
                    lot.SourceBatch = $"{MapBox.current_world_seed_id}/rise/{sign.Id}";
                    lot.Stored = share;
                    body.Relic = lot.Id;
                    return;
                }
            }
            sign.Field.Record(tile.x, tile.y, Trace.Fed);
        }
        body.Released += land.Return(pin.Cell, share);
    }

    /// <summary>退相不触碰后来重建的物件，也不撤回已经落地的结果。</summary>
    private void ReleaseBody(Sign sign)
    {
        if (sign.Body is not { Ended: false } body || !BodySpace(sign, out var land)) return;
        foreach (var pin in body.Pins) Remove(land, pin);
        body.Ended = true;
        body.Live = 0;
        land.Publish();
    }

    /// <summary>存读只认领同一世界同一件支点，不补破损、不重播地脉。</summary>
    private void RestoreBodies()
    {
        foreach (var sign in Signs)
        {
            if (sign.Body is not { Ended: false } body || !BodySpace(sign, out var land)) continue;
            foreach (var pin in body.Pins)
                if ((uint)pin.Cell >= land.Width * land.Height) { pin.Gone = true; body.Live &= ~(1 << pin.Slot); }
                else if (!pin.Gone && land.Standing(pin.Cell, pin.Building, pin.Asset) && land.Id != 0 &&
                         ModClass.I.SubWorldManager.TryGet(land.Id, out var room))
                    room.Temporary.Add((int)pin.Building);
            CheckBody(sign, (float)body.Last);
        }
    }

    internal readonly partial struct OmenSpace
    {
        /// <summary>转交后的石堤只认实有的地面，后续填挖由原版接管。</summary>
        internal bool Paved(int cell) => Base(cell) == TileLibrary.soil_low && Top(cell) == TopTileTypes.SpiritCauseway;
    }

    /// <summary>有地基、有在场工人、有城库存量才开工。每次铺实一格，剩余叶面照常撤离。</summary>
    private bool Improve(Crossing c, OmenSpace land, double now)
    {
        if (land.Id != 0 || c.Banks != 3 || !WorldInfluence.Allows(WorldImpact.Fill | WorldImpact.Roads |
                WorldImpact.Cities | WorldImpact.Coast)) return false;
        int cell = c.Water[c.Paved];
        var tile = World.world.tiles_list[cell];
        Actor worker = land.User(cell, 2, c.Founder, builder: true);
        if (worker == null || WorldInfluence.Protected(tile) || tile.zone?.city != null && tile.zone.city != worker.city ||
            c.Town != 0 && c.Town != worker.city.id || SettlementStock.Available(worker.city, "wood") < 1 ||
            SettlementStock.Available(worker.city, "stone") < 2)
        {
            c.Hand = 0;
            return false;
        }
        if (worker.id != c.Hand)
        {
            c.Hand = worker.id;
            c.Working = now;
            return false;
        }
        if (now - c.Working < 1 || !HasDeck(land, c, cell) || !SettlementStock.Build(worker.city, 1, 2)) return false;
        land.Write(cell, TileLibrary.soil_low, TopTileTypes.SpiritCauseway);
        c.Town = worker.city.id;
        c.Hand = 0;
        c.Paved++;
        if (c.Paved == c.Water.Length)
        {
            var marker = World.world.buildings.get(c.Anchor);
            marker.data.set("cw.pier.event", c.Event);
            marker.data.set("cw.pier.city", c.Town);
            marker.data.set("cw.pier.founder", c.Founder);
            Announce("StoneFord", marker.current_tile, c.Cause);
        }
        return true;
    }
}
