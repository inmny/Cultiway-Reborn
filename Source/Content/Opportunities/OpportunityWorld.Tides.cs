using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Core;
using Newtonsoft.Json;

namespace Cultiway.Content;

/// <summary>地域只登记发生过的变动。修行、妖修与战乱共享积累、消散、共鸣和供给。</summary>
internal sealed partial class OpportunityWorld
{
    public sealed class Tide
    {
        public int Tile, Element;
        /// <summary>有实际正向活动后才展开。旧档和只接受流入的地块保留原主元素。</summary>
        public float[] Roots;

        internal void Nourish(int element, int amount)
        {
            if ((uint)element >= 8 || amount <= 0) return;
            if (Roots == null)
            {
                Roots = new float[8];
                if ((uint)Element < 8) Roots[Element] = 1;
            }
            Roots[element] = Math.Min(60, Roots[element] + amount);
            if ((uint)Element >= 8 || Roots[element] > Roots[Element]) Element = element;
        }

        /// <summary>弱势一脉也可以与当地相合，不以主元素决定取得资格。</summary>
        internal double Affinity(int element) => Roots == null || (uint)element >= 8 || (uint)Element >= 8
            ? element == Element ? 1 : 0 : Math.Min(1, Roots[element] / Math.Max(1, Roots[Element]));

        public double Bloom, Wild, Loss, Dry, Scar, Cultivation, Exhaustion;
        [JsonIgnore] internal double Capacity, Taken;
        public Wave Active;
        public long MigrateAfter;
        public int Migrants;
        public int Downstream = -1;
        public long Last;
        [JsonIgnore] public double Peak => Math.Max(Bloom, Math.Max(Wild, Loss));
    }

    public Dictionary<int, Tide> Regions = new();
    private static int Cell(WorldTile tile) => (tile.x >> 5) | (tile.y >> 5) << 16;

    internal void Record(ActorExtend owner, bool death, int strength)
    {
        var actor = owner.Base;
        if (actor.current_tile == null || ModClass.I.SubWorldManager?.IsAway(actor) == true) return;
        bool wild = owner.HasCultisys<Yao>();
        if (death && !wild && !actor.asset.civ) return;
        WorldTile tile = actor.current_tile;
        int key = Cell(tile);
        if (!Regions.TryGetValue(key, out var tide))
            Regions.Add(key, tide = new Tide { Tile = tile.tile_id, Element = Element(owner) });
        if (!death) tide.Nourish(Element(owner), strength);
        if (death) tide.Loss = Math.Min(60, tide.Loss + strength);
        else if (wild) tide.Wild = Math.Min(60, tide.Wild + strength);
        else tide.Bloom = Math.Min(60, tide.Bloom + strength);
        if (!death && !wild && actor.asset.civ) tide.Cultivation = Math.Min(20, tide.Cultivation + strength);
        tide.Last = FortuneWorld.Current.Month;
    }

    /// <summary>从已累计的地域变化取方向。只使用主图的实际所在地。</summary>
    internal double Resonance(ActorExtend actor, FortuneUse use)
    {
        if (actor.Base.current_tile == null) return 0;
        if (!Regions.TryGetValue(Cell(actor.Base.current_tile), out var t))
            return use == FortuneUse.Craft && During(Epoch.Civil) ? .012 : 0;
        double effect = actor.HasCultisys<Yao>() ? t.Wild : t.Bloom;
        if (use == FortuneUse.Survival || use == FortuneUse.Defense) effect -= t.Loss + t.Scar * .25;
        if (use == FortuneUse.Growth && During(Epoch.Beasts) && actor.HasCultisys<Yao>()) effect += 3;
        if (use == FortuneUse.Breakthrough && During(Epoch.Golden)) effect += 2;
        if (use == FortuneUse.Defense && During(Epoch.Corruption)) effect -= 2;
        return Math.Max(-.16, Math.Min(.16, effect * .008));
    }

    /// <summary>一个月只结算一次。丰饶地脉可以孕育灵潮，损耗和供给取本地账户。</summary>
    internal void Month(FortuneWorld world)
    {
        Expire(world);
        ReviewSponsors(world);
        Review(world.Month);
        if (Evolution.LastMonth < world.Month)
        {
            Maintain(world, ModClass.I.SubWorldManager);
            Seasons(world);
            Nourish(world);
            GatherSky(world);
        }
        Flow(world.Month);
        order.Clear();
        order.AddRange(Regions.Keys);
        foreach (var key in order)
        {
            var t = Regions[key];
            var land = world.Land(World.world.tiles_list[t.Tile]);
            if (t.Roots != null)
                for (int j = 0; j < t.Roots.Length; j++) t.Roots[j] *= .98f;
            t.Cultivation *= .99;
            t.Wild *= .98;
            t.Loss *= .965;
            t.Bloom *= .98;
            if (land != null)
            {
                if (land.Full > .8 && world.Heaven.Element == land.Element)
                    t.Bloom = Math.Min(60, t.Bloom + land.Stock.Take(.4));
                // 实际环境交换走原有地图通道。灵潮消耗蓄势，煞气只污染仍有净灵的地块。
                if (t.Loss > 6)
                {
                    land.Stock.Take(.025 * t.Loss);
                    float taken = WorldWakanService.WithdrawClean(t.Tile, (float)(t.Loss * .02));
                    float accepted = WorldWakanService.Receive(t.Tile, taken, true);
                    if (taken > accepted) WorldWakanService.AddClean(t.Tile, taken - accepted);
                }
                if (t.Bloom > 6)
                {
                    double offer = t.Bloom * .01;
                    double stocked = land.Stock.RefillAndMeasure(offer * .5);
                    t.Bloom -= stocked + WorldWakanService.AddClean(t.Tile, (float)(offer - stocked));
                }
            }
            Waves(t, land, world.Month);
            if (t.Peak < .1 && t.Exhaustion < .001 && t.Cultivation < .02 && t.Dry == 0 && t.Scar == 0 && world.Month - t.Last > 120) Regions.Remove(key);
        }
        foreach (var site in Sites.Values)
        {
            if (site.Remnant || site.Prepared || site.Published || site.Closed || site.Charge >= 1) continue;
            var land = world.Land(site.Ground);
            if (land == null || land.Full <= .05) continue;
            double flow = (.003 + .012 * land.Full) * (site.Element == world.Heaven.Element ? 2 : 1);
            if (land.Element == site.Element) flow *= 1.5;
            if (Regions.TryGetValue(Cell(site.Ground), out var local)) flow *= 1 + local.Peak / 30;
            double paid = land.Stock.Take(Math.Min(1 - site.Charge, flow * .05) * 2);
            site.Charge = Math.Min(1, site.Charge + paid * .5);
            if (site.Charge > .999999) site.Charge = 1;
        }
    }
}
