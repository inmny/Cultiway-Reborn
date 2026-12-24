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

    /// <summary>落点直接进入地表。额外作用沿用原版雷击、灵脉、材料和修炼入口。</summary>
    private void Fall(Sky sky, WorldTile tile)
    {
        var rule = sky.Rule;
        if (rule.Has(Gift.Impact) && tile.Type.ground && !tile.Type.block && !tile.hasBuilding() &&
           MineralDeposits.Available(tile) && WorldLawLibrary.world_law_disasters_nature.isEnabled())
        {
            var rock = World.world.buildings.addBuilding("mineral_adamantine", tile, pCheckForBuild: false);
            if (rock != null) MineralDeposits.FormDeposit(rock);
        }
        if (rule.Draw(Figure.Fork) && rule.Has(Gift.Charge) && WorldLawLibrary.world_law_disasters_nature.isEnabled())
            MapBox.spawnLightningSmall(tile, .25f, null);
        for (int y = -2; y <= 2; y++)
            for (int x = -2; x <= 2; x++)
            {
                if (x * x + y * y > 4) continue;
                var ground = World.world.GetTile(tile.x + x, tile.y + y);
                if (ground == null) continue;
                int id = ground.tile_id;
                if (rule.Has(Gift.Clean)) WorldWakanService.AddClean(id, .12f);
                if (rule.Has(Gift.Dirty)) WorldWakanService.AddDirty(id, .09f);
                if (rule.Has(Gift.Hot)) WorldWakanService.WithdrawClean(id, .1f);
                if (rule.Has(Gift.Wet))
                {
                    if (ground.isOnFire()) ground.stopFire();
                    float used = WorldWakanService.WithdrawDirty(id, .15f);
                    WorldWakanService.AddClean(id, used);
                }
                if (rule.Has(Gift.Charge)) MineralDeposits.ChargeCell(ground);
                if (MineralDeposits.CanMine(ground.building))
                {
                    var form = MineralDeposits.Read(ground.building);
                    int mark = rule.Has(Gift.Hot) ? 3 : rule.Has(Gift.Wet) ? 1 : 0;
                    if (form.Valid && mark != 0 && form.Latest != mark)
                        ground.building.data.set(NaturalForm.Key, form.Evolve(mark).Code);
                }
            }
        // 只看局部实际在场者。先取小批次再提交变化，避免生灵转换改写遍历中的集合。
        if (rule.Has(Gift.Growth | Gift.Wild | Gift.Insight))
        {
            foreach (var person in Finder.getUnitsFromChunk(tile, 1, 4).Take(32).ToArray())
            {
                if (person?.current_tile == null || !person.isAlive() || ModClass.I.SubWorldManager.IsAway(person)) continue;
                if (person.asset == Actors.Plant && rule.Has(Gift.Growth))
                {
                    var kind = PlantHarvest.Kind(person);
                    if (kind == null) continue;
                    float gain = WorldWakanService.WithdrawClean(person.current_tile.tile_id, PlantHarvest.Need(person, kind));
                    PlantHarvest.Feed(person, kind, gain);
                    if (gain > 0) PlantEvolution.Record(person, 12);
                    continue;
                }
                if (!person.TryReadExtend(out var owner)) continue;
                if (rule.Has(Gift.Insight | Gift.Growth) && owner.HasCultisys<Xian>())
                {
                    int id = person.current_tile.tile_id;
                    float received = WorldWakanService.WithdrawClean(id, .4f);
                    float spent = WakanResourceService.Gain(owner, ref owner.GetCultisys<Xian>(), received);
                    if (received > spent) WorldWakanService.AddClean(id, received - spent);
                }
                if (rule.Has(Gift.Wild) && !person.asset.civ && person.asset != Actors.Plant &&
                    owner.HasComponent<YaoAwakeningPotential>() && !owner.HasCultisys<Yao>() &&
                    Fortune.Chance(owner, FortuneUse.Growth, .08))
                    YaoBeasts.YaoAwakeningService.TryAwakenByRain(owner);
            }
        }
        if (rule.Has(Gift.Opening))
        {
            foreach (var site in Sites.Values)
                if (!site.Prepared && !site.Closed && !site.Published && sky.Cover(site.Ground) > 0)
                    site.Charge = Math.Min(1, site.Charge + .08);
            SubWorlds.SubWorldSimulation.ConnectRifts(ModClass.I.SubWorldManager);
        }
        int cell = Cell(tile);
        if (!Regions.TryGetValue(cell, out var tide)) Regions[cell] = tide = new Tide { Tile = tile.tile_id, Element = rule.Element };
        tide.Last = FortuneWorld.Current.Month;
        if (rule.Has(Gift.Clean | Gift.Insight)) tide.Bloom = Math.Min(60, tide.Bloom + .75);
        if (rule.Has(Gift.Wild)) tide.Wild = Math.Min(60, tide.Wild + .85);
        if (rule.Has(Gift.Dirty)) tide.Loss = Math.Min(60, tide.Loss + .75);
        Evolution.Delivered++;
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
        var at = sky.Origin;
        if (at.Type.ground && !at.Type.block) SeedTreasure(at, sky.Rule.Prize, sky.Rule.Element, sky.Seed);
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
    internal bool Claim(DepositLot f, Actor actor)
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

    /// <summary>由原有远行任务抵达。实到者做工，按出力与个人气运排定首取；每个身份一份。</summary>
    internal void Seek(double now)
    {
        foreach (var f in Finds)
        {
            if (f.Left <= 0 || f.Next > now || f.Stored < f.Need * .7f) continue;
            f.Next = now + 8;
            seekers.Clear();
            int free = 4;
            foreach (var actor in Finder.getUnitsFromChunk(f.Ground, 2, 23).Take(96))
            {
                if (actor?.data == null || !actor.asset.civ || actor.has_attack_target || !actor.isAdult() ||
                    ControllableUnit.isControllingUnit(actor) || ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _) ||
                    !actor.TryReadExtend(out var owner) || !owner.HasCultisys<Xian>() || f.Helpers.GetValueOrDefault(actor.id) < 0 || !Needs(owner, f)) continue;
                f.Next = now + 2;
                if (Near(f, actor))
                {
                    if (f.Helpers.Count >= 24 && !f.Helpers.ContainsKey(actor.id)) continue;
                    f.Helpers[actor.id] = Math.Min(12, f.Helpers.GetValueOrDefault(actor.id) + 1);
                    if (f.Helpers[actor.id] >= 2) seekers.Add(actor);
                }
                else if (free > 0 && SubWorlds.SubWorldSimulation.CanTravel(ModClass.I.SubWorldManager, actor, f.Ground) &&
                    MainWorldActorTasks.Instance.TryJourney(actor, f.Ground, true, _ => { })) free--;
                if (seekers.Count >= 10) break;
            }
            if (!f.Ripe || seekers.Count == 0) { seekers.Clear(); continue; }
            chances.Clear(); tickets.Clear();
            foreach (var actor in seekers)
            {
                var chance = new Fortune(actor.GetExtend(), FortuneUse.Discovery);
                chances.Add(chance);
                tickets.Add(new FortuneBid(actor.id, 1 + f.Helpers[actor.id] * .1, chance.Influence));
            }
            AwardIndex(tickets, chances, 0, f.Id, f.Left, i => Claim(f, seekers[i]), out _);
            chances.Clear(); seekers.Clear();
        }
    }
}
