using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Content.Semantics;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Components;
using Cultiway.Core.ControlledTasks;
using Cultiway.Core.Performance;
using Cultiway.Utils;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using Newtonsoft.Json;
using UnityEngine;
using static Cultiway.Content.Components.MaterialStructure;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>一份可采的天然构造。整件不拆，分份的果实按次扣除。</summary>
    internal sealed class DepositLot
    {
        public long Id, Since, Estate;
        public int Tile, Code, Left, Need, Element;
        public Prize Kind;
        public float Stored;
        public bool Ripe;
        public Dictionary<long, int> Helpers = new();
        [JsonIgnore] internal WorldTile Ground => World.world.tiles_list[Tile];
        [JsonIgnore] internal NaturalForm Form => new(Code);
        [JsonIgnore] internal double Next;
        [JsonIgnore] internal readonly HashSet<long> Travelling = new();
        [JsonIgnore] internal double Signal;
        public double Decide;
        [JsonIgnore] private string part;
        /// <summary>批次使用的部位键。不会因语言、头像或库存顺序变化而改变。</summary>
        [JsonIgnore] internal string Part => part ??= "sky." + Kind;
    }
    public List<DepositLot> Finds = new();

    /// <summary>成熟灵物形成的局部生境。只在生成、成熟、采收和读档时重建稀疏索引。</summary>
    [JsonIgnore] private Dictionary<int, SpiritVeins.SiteBenefit> sources;
    internal float TreasureBenefit(WorldTile tile, SpiritVeins.SiteBenefit benefit)
    {
        if (Finds.Count == 0 || tile == null || benefit == SpiritVeins.SiteBenefit.Mountain) return 0;
        if (sources == null)
        {
            var index = new Dictionary<int, SpiritVeins.SiteBenefit>();
            foreach (var f in Finds)
            {
                if (!f.Ripe || f.Left <= 0 || f.Kind is not (Prize.Flame or Prize.Spring or Prize.Dew)) continue;
                var at = f.Ground;
                for (int x = -3; x <= 3; x++) for (int y = -3; y <= 3; y++)
                    if (x * x + y * y <= 9 && World.world.GetTile(at.x + x, at.y + y) is { } near)
                        index[near.tile_id] = f.Kind == Prize.Flame ? SpiritVeins.SiteBenefit.Heat : SpiritVeins.SiteBenefit.Growth;
            }
            sources = index;
        }
        return sources.TryGetValue(tile.tile_id, out var source) && source == benefit ? .72f : 0;
    }
    [JsonIgnore] private readonly List<Actor> seekers = new();
    [JsonIgnore] private readonly List<long> workers = new(24);

    /// <summary>落点直接进入地表。额外作用沿用原版雷击、灵脉、材料和修炼入口。</summary>
    private void Fall(Sky sky, WorldTile tile)
    {
        var effects = sky.EffectsAt(Math.Max(0, sky.Hits - 1));
        bool Has(Gift mask) => (effects & mask) != 0;
        var log = sky.Receipt;
        if (log != null) log.Delivered++;
        Trace contact = tile.Type.liquid && !tile.Type.lava ? Trace.Water : Trace.None;
        if (Has(Gift.Impact) && tile.Type.ground && !tile.Type.block && !tile.hasBuilding() &&
           MineralDeposits.Available(tile) && WorldLawLibrary.world_law_disasters_nature.isEnabled())
        {
            var rock = World.world.buildings.addBuilding("mineral_adamantine", tile, pCheckForBuild: false);
            if (rock != null)
            {
                MineralDeposits.FormDeposit(rock);
                contact |= Trace.Ore;
            }
        }
        if (Has(Gift.Bolt) && WorldLawLibrary.world_law_disasters_nature.isEnabled())
        {
            MapBox.spawnLightningSmall(tile, .25f, null);
            contact |= Trace.Bolt;
        }
        int radius = Mathf.Clamp(Mathf.RoundToInt(sky.Radius * .105f), 2, 7);
        for (int y = -radius; y <= radius; y++)
            for (int x = -radius; x <= radius; x++)
            {
                if (x * x + y * y > radius * radius) continue;
                var ground = World.world.GetTile(tile.x + x, tile.y + y);
                if (ground == null) continue;
                int id = ground.tile_id;
                float clean = Has(Gift.Clean) ? WorldWakanService.AddClean(id, .12f) : 0;
                float dirty = Has(Gift.Dirty) ? WorldWakanService.AddDirty(id, .09f) : 0;
                float spent = Has(Gift.Hot) ? WorldWakanService.WithdrawClean(id, .1f) : 0;
                if (log != null)
                {
                    log.Clean += clean;
                    log.Dirty += dirty;
                    log.Spent += spent;
                }
                if (Has(Gift.Wet))
                {
                    if (ground.isOnFire())
                    {
                        ground.stopFire();
                        if (!ground.isOnFire()) Remember(sky, ground, Trace.Quenched);
                    }
                    float used = WorldWakanService.WithdrawDirty(id, .15f);
                    float converted = WorldWakanService.AddClean(id, used);
                    if (log != null) log.Rinsed += converted;
                }
                Temper(ground, Has(Gift.Charge), Has(Gift.Hot), Has(Gift.Wet));
            }
        // 只看局部实际在场者。先取小批次再提交变化，避免生灵转换改写遍历中的集合。
        if (Has(Gift.Growth | Gift.Wild | Gift.Insight))
        {
            foreach (var person in Finder.getUnitsFromChunk(tile, 1, 4).Take(32).ToArray())
            {
                if (person?.current_tile == null || !person.isAlive() || ModClass.I.SubWorldManager.IsAway(person)) continue;
                if (person.asset == Actors.Plant && Has(Gift.Growth))
                {
                    var kind = PlantHarvest.Kind(person);
                    if (kind == null) continue;
                    float gain = WorldWakanService.WithdrawClean(person.current_tile.tile_id, PlantHarvest.Need(person, kind));
                    if (FeedPlant(person, kind, gain) > 0) Remember(sky, person.current_tile, Trace.Fed);
                    continue;
                }
                if (!person.TryReadExtend(out var owner)) continue;
                if (Has(Gift.Insight | Gift.Growth) && owner.HasCultisys<Xian>())
                {
                    int id = person.current_tile.tile_id;
                    float received = WorldWakanService.WithdrawClean(id, .4f);
                    float spent = WakanResourceService.Gain(owner, ref owner.GetCultisys<Xian>(), received);
                    if (received > spent) WorldWakanService.AddClean(id, received - spent);
                    if (spent > 0) Remember(sky, person.current_tile, Trace.Fed);
                }
                if (Has(Gift.Wild) && !person.asset.civ && person.asset != Actors.Plant &&
                    owner.HasComponent<YaoAwakeningPotential>() && !owner.HasCultisys<Yao>() &&
                    Fortune.Chance(owner, FortuneUse.Growth, .08))
                    YaoBeasts.YaoAwakeningService.TryAwakenByRain(owner);
            }
        }
        int cell = Cell(tile);
        if (!Regions.TryGetValue(cell, out var tide)) Regions[cell] = tide = new Tide { Tile = tile.tile_id, Element = sky.Rule.Element };
        tide.Last = FortuneWorld.Current.Month;
        if (Has(Gift.Clean | Gift.Insight)) tide.Bloom = Math.Min(60, tide.Bloom + .75);
        if (Has(Gift.Wild)) tide.Wild = Math.Min(60, tide.Wild + .85);
        if (Has(Gift.Dirty)) tide.Loss = Math.Min(60, tide.Loss + .75);
        Remember(sky, tile, contact);
        Evolution.Delivered++;
    }

    private static float FeedPlant(Actor plant, PlantHarvest.Species kind, float gained)
    {
        if (gained <= 0) return 0;
        PlantHarvest.Feed(plant, kind, gained);
        PlantEvolution.Record(plant, 12);
        return gained;
    }

    /// <summary>天象与局地异象共用矿脉的实际演化规则。</summary>
    private static void Temper(WorldTile ground, bool charge, bool hot, bool wet)
    {
        if (charge) MineralDeposits.ChargeCell(ground);
        if (MineralDeposits.CanMine(ground.building))
        {
            var form = MineralDeposits.Read(ground.building);
            int mark = hot ? 3 : wet ? 1 : 0;
            if (form.Valid && mark != 0 && form.Latest != mark)
                ground.building.data.set(NaturalForm.Key, form.Evolve(mark).Code);
        }
    }

    /// <summary>本体在孕育时确定，受环境二次分化。物性、画稿及后续采收读取同一个构造码。</summary>
    internal DepositLot SeedTreasure(WorldTile tile, Prize kind, int element, int seed)
    {
        if (kind == Prize.None || tile == null || Finds.Count >= 64 || Finds.Any(f => f.Tile == tile.tile_id)) return null;
        var rng = new System.Random(seed & int.MaxValue);
        bool mineral = kind is Prize.Blank or Prize.Fragment or Prize.Stone or Prize.Flame;
        var form = NaturalForm.Create(mineral, rng.Next(5), rng.Next(5), rng.Next(5), rng.Next(5), rng.Next(5), rng.Next(16));
        int imprint = kind switch { Prize.Flame => 3, Prize.Spring => 1, Prize.Blank => 2, _ => 1 + rng.Next(3) };
        var lot = new DepositLot
        {
            Id = ++Evolution.Sequence,
            Since = FortuneWorld.Current.Month,
            Tile = tile.tile_id,
            Kind = kind,
            Element = element,
            Code = form.Evolve(imprint).Code,
            Left = kind is Prize.Dew or Prize.Fruit or Prize.Spring ? 2 + rng.Next(4) : 1,
            Need = 3 + rng.Next(5)
        };
        Finds.Add(lot);
        return lot;
    }

    private void Ripen(Sky sky)
    {
        if (sky.Rule.Prize == Prize.None) return;
        // 沉降确有落点时，按实际轨迹选择可以孕育的地块。
        var at = sky.Composition == null ? sky.Origin : null;
        for (int i = 0; i < sky.Hits; i++)
        {
            int index = (i + sky.Hits / 2) % sky.Hits;
            if (sky.Composition is { Producer: >= 0 } mix && index % mix.Releases.Length != mix.Producer) continue;
            var p = sky.Point(index);
            var t = World.world.GetTile((int)p.x, (int)p.y);
            if (t == null || !t.Type.ground || t.Type.block || t.Type.damage_units || t.hasBuilding()) continue;
            at = t;
            break;
        }
        if (at == null || !at.Type.ground || at.Type.block) return;
        var lot = SeedTreasure(at, sky.Rule.Prize, sky.Rule.Element, sky.Seed);
        if (lot != null && sky.Receipt != null) sky.Receipt.Deposit = lot.Kind.ToString();
    }

    private void Nourish(FortuneWorld world)
    {
        for (int i = Finds.Count - 1; i >= 0; i--)
        {
            var f = Finds[i];
            if (f.Left <= 0 || f.Estate == 0 && world.Month - f.Since > 360)
            {
                if (f.Left > 0) WorldWakanService.AddClean(f.Tile, f.Stored * .2f);
                sources = null;
                Finds.RemoveAt(i);
                continue;
            }
            if (f.Ripe) continue;
            float remaining = f.Need - f.Stored;
            float amount = WorldWakanService.WithdrawClean(f.Tile, Math.Min(.65f, remaining));
            f.Stored += amount;
            if (f.Stored < f.Need - .0001f) continue;
            var at = f.Ground;
            int mark = at.isFrozen() || at.neighbours.Any(t => t.Type.ocean) ? 1 : at.isOnFire() || at.neighbours.Any(t => t.Type.lava) ? 3 : 0;
            if (mark != 0 && f.Form.Latest != mark) f.Code = f.Form.Evolve(mark).Code;
            sources = null;
            f.Ripe = true; Evolution.Awakened++;
            Announce(f.Kind.ToString(), at);
        }
    }

    /// <summary>在场、仍有实物且工时有效才允许领取，沿用原有材料消耗与实物历史。</summary>
    internal bool Claim(DepositLot f, Actor actor) => Collect(f, actor, null);

    private bool Collect(DepositLot f, Actor actor, List<Actor> participants)
    {
        if (!f.Ripe || f.Left <= 0 || !Finds.Contains(f) || !Near(f, actor) || actor.has_attack_target) return false;
        long id = actor.id;
        if (!f.Helpers.TryGetValue(id, out int work) || work < 2) return false;
        if (f.Estate > 0)
        {
            if (!Sites.TryGetValue(f.Estate, out var remnant) || !remnant.Remnant) return false;
            var owner = actor.GetExtend();
            bool recovered = remnant.HasItem;
            if (recovered)
            {
                Take(remnant, owner, "Loot");
                RecordSite(remnant, actor, "Spoils");
            }
            if (remnant.Heir == 0 && Teach(remnant, owner))
            {
                recovered = true;
                RecordSite(remnant, actor, "Succession");
            }
            if (!recovered) return false;
            Sites.Remove(remnant.Id);
            f.Left = 0;
            Evolution.Gathered++;
            return true;
        }
        var form = f.Form;
        var shape = form.Ore ? ItemShapes.Crystal : f.Kind == Prize.Fruit ? ItemShapes.Fruit : ItemShapes.Liquid;
        var lot = MaterialFacts.Harvest(shape, $"{MapBox.current_world_seed_id}/sky/{f.Id}/{f.Left}", f.Part);
        lot.Structure = form.Ore ? Mineral | CrystalLattice : Living;
        lot.Structure |= f.Kind switch
        {
            Prize.Flame => MaterialStructure.Heat,
            Prize.Spring => Cold,
            Prize.Fragment => Writable,
            Prize.Blank => Metal,
            Prize.Dew => Absorbent,
            _ => Grain
        };
        lot.Activity = .78f; lot.Conduction = .8f; lot.Impurity = .04f;
        form.Apply(ref lot);
        // 植物来源与原有采收品同寿。稳定矿体不因采收年份而直接删除。
        var piece = SpecialItemUtils.StartBuild(shape, SimulationTime.Now, actor.getName(), form.Ore ? 1e6f : 100)
            .AddTag<TagIngredient>().AddComponent(lot).AddComponent(ItemLevel.FromValue(18 + form.Count))
            .AddComponent(new EntityName(("Cultiway.Bounty." + f.Kind).Localize() + " · " + form.Name)).Build();
        IngredientColorService.Apply(piece);
        actor.GetExtend().AddSpecialItem(piece);
        sources = null;
        f.Left--; f.Helpers[id] = -1;
        Evolution.Gathered++;
        HistoryFacts.Item(actor, piece, "Gather");
        if (participants == null || participants.Count == 1 || !Convene(f, actor, piece, participants))
            Autonomy.SupplyOrders.Offer(actor, piece);
        return true;
    }

    // 每个世界只保留一份有界的候选缓冲，不跨世界持有任务。
    [JsonIgnore] private readonly List<FortuneBid> tickets = new(10);
    [JsonIgnore] private readonly List<Fortune> chances = new(10);
    private static bool Near(DepositLot f, Actor a) => a?.current_tile != null && a.isAlive() && a.hasHealth() &&
        !ModClass.I.SubWorldManager.IsAway(a) && Math.Abs(a.current_tile.x - f.Ground.x) + Math.Abs(a.current_tile.y - f.Ground.y) <= 2;

    /// <summary>按现有背包和本城真实订单判断边际需求。已加工、已预约及封存原物不占用余量。</summary>
    internal static bool Needs(ActorExtend owner, DepositLot f)
    {
        if (f.Estate > 0) return true;
        var inventory = owner.E.GetRelations<InventoryRelation>();
        int held = 0;
        for (int i = 0; i < inventory.Length; i++)
        {
            var item = inventory[i].item;
            if (item.IsNull || !item.TryGetComponent(out MaterialLot lot) || lot.Part != f.Part ||
                lot.Form != "Whole" || Autonomy.SupplyOrders.Reserved(item)) continue;
            held += lot.Units;
            if (held >= 300) return false;
        }
        return held < 100 || owner.Base.city is { } city && Autonomy.SupplyOrders.WantsMaterial(city.id, f.Form.Ore);
    }

    /// <summary>远行计划已经包含四秒采集。完成回执按原人物编号计入，不再要求他站在原地等两次扫描。</summary>
    private bool Visit(DepositLot lot, Actor person)
    {
        long id = person.id;
        if (lot.Travelling.Count >= 4 || lot.Travelling.Contains(id) ||
            !SubWorlds.SubWorldSimulation.CanTravel(ModClass.I.SubWorldManager, person, lot.Ground)) return false;
        if (!MainWorldActorTasks.Instance.TryJourney(person, lot.Ground, true, result =>
        {
            lot.Travelling.Remove(id);
            if (result != ActorTaskResult.Completed || !ReferenceEquals(this, Current) || lot.Left <= 0 ||
                person?.data == null || person.id != id || !Near(lot, person) ||
                lot.Helpers.Count >= 24 && !lot.Helpers.ContainsKey(id) || lot.Helpers.GetValueOrDefault(id) < 0) return;
            lot.Helpers[id] = Math.Max(2, lot.Helpers.GetValueOrDefault(id));
            lot.Next = 0;
            Evolution.Arrived++;
        })) return false;
        lot.Travelling.Add(id);
        Evolution.Dispatched++;
        return true;
    }

    /// <summary>先看实际在场者，再低频看周围。消息能传多远取决于成熟与否和剩余份额。</summary>
    private IEnumerable<Actor> Participants(DepositLot lot, double now)
    {
        workers.Clear();
        workers.AddRange(lot.Helpers.Keys);
        foreach (long id in workers)
            if (World.world.units.get(id) is { } member && Near(lot, member)) yield return member;
        if (now < lot.Signal) yield break;
        lot.Signal = now + (lot.Ripe ? 8 : 16);
        int radius = lot.Ripe ? (lot.Left == 1 ? 56 : 38) : 23;
        int read = 0;
        foreach (var candidate in Finder.getUnitsFromChunk(lot.Ground, 4, radius))
        {
            if (++read > 192) break;
            if (candidate?.data == null || !candidate.asset.civ ||
                lot.Helpers.ContainsKey(candidate.id) && Near(lot, candidate)) continue;
            yield return candidate;
        }
    }

    /// <summary>由原有远行任务抵达。实到者做工，按出力与个人气运排定首取；每个身份一份。</summary>
    internal void Seek(double now)
    {
        ResolveFields(now);
        foreach (var f in Finds)
        {
            if (f.Left <= 0 || f.Next > now || f.Stored < f.Need * .7f) continue;
            f.Next = now + 8;
            seekers.Clear();
            int free = 4;
            foreach (var actor in Participants(f, now))
            {
                if (actor?.data == null || sides.ContainsKey(actor.id) || !actor.asset.civ || actor.has_attack_target || !actor.isAdult() ||
                    ControllableUnit.isControllingUnit(actor) || ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _) ||
                    !actor.TryReadExtend(out var owner) || !owner.HasCultisys<Xian>() || f.Helpers.GetValueOrDefault(actor.id) < 0 || !Needs(owner, f)) continue;
                f.Next = now + 2;
                if (Near(f, actor))
                {
                    if (f.Helpers.Count >= 24 && !f.Helpers.ContainsKey(actor.id)) continue;
                    int done = f.Helpers.GetValueOrDefault(actor.id);
                    if (done >= 0) f.Helpers[actor.id] = Math.Min(12, done + 1);
                    if (f.Helpers[actor.id] >= 2) seekers.Add(actor);
                }
                else if (free > 0 && Visit(f, actor)) free--;
                if (seekers.Count >= 10) break;
            }
            if (!f.Ripe || seekers.Count == 0) { seekers.Clear(); continue; }
            if (seekers.Count == 1 && f.Travelling.Count > 0)
            {
                if (f.Decide <= 0) f.Decide = now + 4;
                if (now < f.Decide) continue;
            }
            chances.Clear(); tickets.Clear();
            foreach (var actor in seekers)
            {
                var chance = new Fortune(actor.GetExtend(), FortuneUse.Discovery);
                chances.Add(chance);
                tickets.Add(new FortuneBid(actor.id, 1 + f.Helpers[actor.id] * .1 + (actor.city != null && Autonomy.SupplyOrders.WantsMaterial(actor.city.id, f.Form.Ore) ? .4 : 0), chance.Influence));
            }
            AwardIndex(tickets, chances, 0, f.Id, f.Left, i => Collect(f, seekers[i], seekers), out _);
            chances.Clear(); seekers.Clear();
        }
    }
}
