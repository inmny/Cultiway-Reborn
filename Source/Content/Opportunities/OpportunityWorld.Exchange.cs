using Friflo.Engine.ECS;
using System;
using System.Collections.Generic;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Artifacts.ArtifactStorageOperations;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>一次实际响应的收支。未接纳的部分归还原地，不让异象长期持有灵气。</summary>
    internal sealed class Exchange
    {
        public float Request, Draw, Given, Returned, Vein, Devices, Storage, Herbs, People;
        public int Touches, Changed, Branches;
        public long Last;
        /// <summary>三轮触地的实测格数与成功作用数。洞天沿用当地泉眼，不伪造主图触点。</summary>
        [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
        public int[] Waves;
        internal bool Valid => (Waves == null || Waves.Length == 6) && float.IsFinite(Request + Draw + Given + Returned + Vein + Devices + Storage + Herbs + People)
            && Request >= 0 && Draw >= 0 && Given >= 0 && Returned >= 0 &&
            Draw <= Request + .001f && Math.Abs(Draw - Given - Returned) < .001f;
    }

    /// <summary>仅为需要自然形体的构造留下一份真实的采样，后续采走植株也能重现。</summary>
    private static void ObserveNature(Sign sign)
    {
        bool ore = false, green = false;
        foreach (var part in sign.Parts)
        {
            ore |= part.Form == Icon.Peak;
            green |= part.Form is Icon.Tree or Icon.Flower;
        }
        if (!ore && !green) return;
        var src = sign.Source;
        foreach (var touch in sign.Field.Samples)
        {
            var tile = World.world.GetTile(touch.Cell.x, touch.Cell.y);
            if (tile == null) continue;
            if (ore && MineralDeposits.CanMine(tile.building) && MineralDeposits.Read(tile.building) is { Valid: true } crystal)
            {
                src.NaturalCode = crystal.Code;
                src.Growth = 7;
                return;
            }
            if (!green) continue;
            int checkedHere = 0;
            tile.doUnits(a =>
            {
                if (a.asset != Actors.Plant || a.current_tile != tile) return ++checkedHere < 16;
                src.NaturalCode = PlantHarvest.Form(a).Code;
                src.Growth = PlantHarvest.GrowthFrame(a);
                return false;
            });
            if (src.NaturalCode != 0) return;
        }
    }

    /// <summary>元素来自实际来源。辅助件换色不会改变世界作用。</summary>
    private static Gift Affinity(Origin source) => source.Ink switch
    {
        "fire" => Gift.Hot,
        "water" or "ice" => Gift.Wet,
        "lightning" => Gift.Charge,
        "wood" => Gift.Growth,
        _ => source.Element switch
        {
            0 => Gift.Charge,
            1 => Gift.Growth,
            2 => Gift.Wet,
            3 => Gift.Hot,
            _ => Gift.Insight
        }
    };

    /// <summary>按当地时间顺序交割。一次大步与分段推进使用相同的波次和触点。</summary>
    private void AdvanceExchange(Sign sign, float phase)
    {
        CheckBody(sign, phase);
        float ready = sign.Timeline[0].Ready;
        while (sign.Step < 5)
        {
            int k = sign.Step;
            float due = k == 0 ? ready * .48f : k == 1 ? .4f : Math.Max(.4f, ready) + .32f * (k - 1) / 3;
            if (phase < due) return;
            sign.Step++;
            if (k == 1)
            {
                if (!sign.Answered) Answer(sign);
                continue;
            }
            var log = sign.Budget ??= new Exchange();
            if (k >= 2) ReceiveWave(sign, k - 2);
            if (sign.Source.Space != 0)
            {
                if (k == 0 && WorldInfluence.Allows(WorldImpact.Energy)) Spring(sign, log);
                continue;
            }
            if (k == 0) Distribute(sign, log);
            else
            {
                int before = log.Touches, changed = log.Changed;
                Contact(sign, log, k - 2);
                log.Waves ??= new int[6];
                log.Waves[(k - 2) * 2] = log.Touches - before;
                log.Waves[(k - 2) * 2 + 1] = log.Changed - changed;
            }
        }
        if (phase >= 1 && sign.Body != null) ReleaseBody(sign);
    }

    /// <summary>泉眼先按原规则供给本人。天然内景只动用本层已有的清灵，按当地小额储量计价。</summary>
    private void Spring(Sign sign, Exchange log)
    {
        var manager = ModClass.I.SubWorldManager;
        var src = sign.Source;
        if (!manager.TryGet(src.Space, out var space) || space.Evacuating) return;
        if (space.Settlement == null)
        {
            if (space.Layer == null || sign.Settlement == null && src.Level <= 0) return;
            const float localRate = .0625f;
            log.Request = 2 * localRate;
            log.Draw = log.Given = WorldboxGame.I.SpiritVeins.Wonders.Offer(space, log.Request,
                available => Embody(sign, available, space, localRate));
            return;
        }
        var start = new Vector2(src.X, src.Y);
        if (!space.SpawnPoints.TryGet(SubWorldSpawnPointNames.Spring, out int tile) ||
            ((Vector2)space.GetTileCenter(tile) - start).magnitude > sign.Field.Radius) return;
        log.Request = sign.Strength;
        if (space.CultivateAtSpring != null && manager.TryGetVisitor(src.Owner, out long id, out long local) &&
            id == src.Space && space.TryGetActor(local, out var body) &&
            (body.GetComponent<Position>().v2 - start).magnitude <= sign.Field.Radius &&
            World.world.units.get(src.Owner) is { } actor && actor.isAlive())
        {
            log.People = space.CultivateAtSpring(actor, Math.Min(log.Request, space.Settlement.SpringWakan));
            space.Settlement.SpringWakan -= log.People;
            if (log.People > 0) log.Last = actor.id;
        }
        float expense = Embody(sign, Math.Min(log.Request - log.People, space.Settlement.SpringWakan), space);
        space.Settlement.SpringWakan -= expense;
        log.Draw = log.Given = log.People + expense;
    }

    /// <summary>沿有限落点从当地游离灵气取用。灵脉只提高导通量，不再额外扣一次脉库存。</summary>
    private void Distribute(Sign sign, Exchange log)
    {
        if (!WorldInfluence.Allows(WorldImpact.Energy) || !WorldWakanService.IsInitialized) return;
        var src = sign.Source;
        var samples = sign.Field.Samples;
        log.Request = sign.Strength * 1.6f;
        var supply = new List<(int tile, float value)>(24);
        foreach (var hit in samples)
        {
            if (log.Draw >= log.Request || supply.Count >= 24) break;
            int tile = WorldWakanService.GetTileId(hit.Cell.x, hit.Cell.y);
            if (tile < 0) continue;
            float rate = Mathf.Clamp01(WorldboxGame.I.SpiritVeins.GetLongTermSupplyScore(tile));
            float value = WorldWakanService.WithdrawClean(tile, Math.Min(.25f + .5f * rate, log.Request - log.Draw));
            if (value <= 0) continue;
            supply.Add((tile, value));
            log.Draw += value;
            log.Vein += Math.Max(0, value - .25f);
        }
        if (log.Draw <= 0) return;
        float left = log.Draw;
        var seen = new HashSet<long>();
        void Share(Actor person)
        {
            if (left <= 0 || seen.Count >= 32 || person?.current_tile == null || !person.isAlive() ||
                ModClass.I.SubWorldManager.IsAway(person) || !seen.Add(person.id)) return;
            if (person.asset == Actors.Plant)
            {
                if (!WorldInfluence.Allows(WorldImpact.Herbs) || PlantHarvest.Kind(person) is not { } kind) return;
                float used = FeedPlant(person, kind, Math.Min(left, PlantHarvest.Need(person, kind)));
                if (used > 0) sign.Field.Record(person.current_tile.x, person.current_tile.y, Trace.Fed);
                log.Herbs += used;
                left -= used;
                return;
            }
            if (!person.TryReadExtend(out var owner)) return;
            if (owner.HasCultisys<Xian>())
            {
                float gain = WakanResourceService.Gain(owner, ref owner.GetCultisys<Xian>(), Math.Min(.4f, left));
                log.People += gain;
                left -= gain;
                if (gain > 0)
                {
                    log.Last = person.id;
                    sign.Field.Record(person.current_tile.x, person.current_tile.y, Trace.Fed);
                }
            }
            if (left <= 0 || !WorldInfluence.Allows(WorldImpact.Devices)) return;
            foreach (var artifact in owner.GetEquippedArtifacts())
            {
                if (artifact.IsNull || !artifact.TryGetComponent(out ArtifactStorageState storage) ||
                    storage.resources == null || GetCapacity(storage, Wakan) <= 0) continue;
                float accepted = Store(ref storage, Wakan, Math.Min(left, .35f));
                if (accepted <= 0) continue;
                artifact.Set(storage);
                sign.Field.Record(person.current_tile.x, person.current_tile.y, Trace.Fed);
                log.Storage += accepted;
                left -= accepted;
                break;
            }
        }

        foreach (var hit in samples)
        {
            if (left <= 0 || seen.Count >= 32) break;
            var tile = World.world.GetTile(hit.Cell.x, hit.Cell.y);
            tile?.doUnits(a =>
            {
                if (a.current_tile == tile) Share(a);
                return left > 0 && seen.Count < 32;
            });
        }
        if (left > 0 && WorldInfluence.Allows(WorldImpact.Devices))
        {
            foreach (var item in InscribedDevices.Active)
            {
                if (left <= 0) break;
                if (item.IsNull || !item.TryGetComponent(out InscribedDevice device) || device.Mobile ||
                    device.Owner <= 0 || device.Nodes == null || device.Nodes.Length == 0 ||
                    (device.Connected & 1) == 0 || !device.Standing(0)) continue;
                var point = device.Nodes[0];
                if (!sign.Field.Contains(point.x, point.y)) continue;
                var master = World.world.units.get(device.Owner);
                if (master == null || !master.isAlive() || ModClass.I.SubWorldManager.IsAway(master)) continue;
                float value = Math.Min(.5f, Math.Min(left, device.Capacity - device.Charge));
                if (value <= 0) continue;
                InscribedDevices.Receive(ref device, 0, World.world.getCurWorldTime(), value, 1);
                item.Set(device);
                sign.Field.Record(point.x, point.y, Trace.Fed);
                log.Devices += value;
                left -= value;
            }
        }

        // 余量沿真实驻地回流，退场中的旧驻地和失效的建筑不再分配。
        if (src.Connections != null && src.Reason != Change.Fall && WorldInfluence.Allows(WorldImpact.Sects))
        {
            var delivered = new HashSet<int>();
            foreach (var node in src.Connections)
            {
                if (left <= 0) break;
                var tile = World.world.GetTile(node.x, node.y);
                if (tile?.building?.isAlive() != true || tile.building.current_tile != tile || !tile.building.asset.IsSectBuilding()) continue;
                tile.building.data.get(Cultiway.Const.BuildingDataKeys.SectID_Long, out long sect, -1L);
                if (sect < 0 || sect != -src.Owner || !delivered.Add(tile.tile_id)) continue;
                float amount = WorldWakanService.AddClean(tile.tile_id, Math.Min(.36f, left));
                if (amount > 0)
                {
                    log.Branches++;
                    sign.Field.Record(node.x, node.y, Trace.Fed);
                }
                left -= amount;
            }
        }
        // 原有受益者分完以后，只有真正建成的支座才占用待归还的余量。
        if (sign.Settlement != null || src.Level > 0) left -= Embody(sign, left);
        log.Given = log.Draw - left;
        foreach (var parcel in supply)
        {
            if (left <= 0) break;
            float amount = WorldWakanService.AddClean(parcel.tile, Math.Min(left, parcel.value));
            log.Returned += amount;
            left -= amount;
        }
    }

    /// <summary>一格只落在一个波段。受保护格和不相容的环境不产生虚假改格回执。</summary>
    private static void Contact(Sign sign, Exchange log, int band)
    {
        var gift = Affinity(sign.Source);
        foreach (var hit in sign.Field.Samples)
        {
            if (Math.Min(2, (int)(3 * hit.Fraction)) != band) continue;
            var tile = World.world.GetTile(hit.Cell.x, hit.Cell.y);
            if (tile == null) continue;
            log.Touches++;
            if (log.Draw <= 0 || !WorldInfluence.Allows(WorldImpact.Surface | WorldImpact.Energy) ||
                hit.Fraction * log.Request > log.Draw + .001f) continue;
            bool wet = gift == Gift.Wet || WorldInfluence.IsWet(tile);
            bool hot = gift == Gift.Hot;
            if (WorldInfluence.Relieve(tile, hot, wet))
            {
                log.Changed++;
                sign.Field.Record(tile.x, tile.y, Trace.Quenched);
            }
            if (!WorldInfluence.Allows(WorldImpact.Minerals) || !MineralDeposits.CanMine(tile.building)) continue;
            var origin = MineralDeposits.Read(tile.building);
            Temper(tile, gift == Gift.Charge, hot, wet);
            if (origin.Code != MineralDeposits.Read(tile.building).Code)
            {
                log.Changed++;
                sign.Field.Record(tile.x, tile.y, Trace.Ore);
            }
        }
    }
}
