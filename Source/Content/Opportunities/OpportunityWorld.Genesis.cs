using System;
using System.Collections.Generic;
using Cultiway.Core;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>只记最近六次发生地和部位，不把测试统计或完整配方历史放入存档。</summary>
    public List<int> RecentCells = new();
    public List<string> RecentSkies = new();

    private static double Affinity(Trait part, SkyRegion b, Trends e, int element, string era)
    {
        double wet = b.Water + b.Wood * .5;
        double rift = b.Rift + e.Pressure;
        double bright = b.Spirit + e.Abundance;
        double dark = b.Taint + e.Pollution;
        double nurture = e.Wildlife + b.Wild + b.Wood;
        double human = b.Society + b.Study + e.Activity;
        double weight = part.Action switch
        {
            Act.Sphere => part.Material switch
            {
                Matter.Sun => .65 + 2 * b.Heat + e.Depletion + (era == "age_sun" ? 1 : 0),
                Matter.Moon => .6 + wet + nurture + (era == "age_moon" ? 1 : 0),
                _ => .12 + 2.4 * dark + b.Wild
            },
            Act.Mist => .45 + 1.4 * human + wet,
            Act.Ribbon => .55 + bright + b.Study,
            Act.Align => .6 + b.Rock + human + e.Society,
            Act.Split => .13 + rift * 2 + .55 * b.Rock,
            Act.Occlude => .45 + dark + e.Depletion,
            Act.Cloud => .85 + 3 * wet + b.Heat,
            Act.Scatter => .6 + rift + b.Rock * 2,
            Act.Arc => .65 + b.Heat + wet + dark + b.Rock,
            Act.Pour when part.Material == Matter.Water => .22 + 3 * wet,
            Act.Pour when part.Material == Matter.Ice => .18 + 2 * b.Rock + wet,
            _ => .18 + bright * .5 + 2 * nurture
        };
        var favor = Epoch.None;
        if ((part.Effect & Gift.Insight) != 0) favor |= Epoch.Schools | Epoch.Civil;
        if ((part.Effect & Gift.Clean) != 0) favor |= Epoch.Renewal | Epoch.Golden;
        if ((part.Effect & Gift.Wild) != 0) favor |= Epoch.Beasts;
        if ((part.Effect & Gift.Dirty) != 0) favor |= Epoch.Corruption | Epoch.Decline;
        if ((part.Effect & Gift.Hot) != 0) favor |= Epoch.Famine;
        if ((part.Effect & Gift.Opening) != 0) favor |= Epoch.Fracture;
        return Math.Min(6, weight) * (part.Element == b.Element ? 1.55 : 1) *
            (part.Element == element ? 1.65 : 1) * ((e.Age & favor) != 0 ? 1.6 : 1);
    }

    /// <summary>从可接的部位中加权抽取，每个动作只占一个名额，独立第二天体允许并列。</summary>
    internal static Score GrowSky(SkyRegion b, Trends e, int element, string era, int limit, string last)
    {
        var roll = new FortuneSample(b.Seed, 0, b.Tile, b.Cell, 244, 0);
        var parts = new List<Cue>(limit);
        int used = 0;
        for (int n = 0; n < limit; n++)
        {
            // 收束也参加竞赛。越接近预算上限越倾向停止，只有空云仍需一个实效出口。
            double end = .8 + n * .55;
            bool required = n == 0 || n == 1 && parts[0].Action == Act.Cloud;
            double best = required ? double.NegativeInfinity : Math.Log(roll.Unit(500 + n)) / end;
            int selected = -1, from = -1;
            for (int i = 0; i < Traits.Length; i++)
            {
                var trait = Traits[i];
                bool twin = n == 1 && parts[0].Action == Act.Sphere && trait.Action == Act.Sphere &&
                    (parts[0].Material == Matter.Sun) != (trait.Material == Matter.Sun);
                if ((used & (1 << (int)trait.Action)) != 0 && !twin) continue;
                int parent = n - 1;
                if (twin) parent = -1;
                else
                {
                    while (parent >= 0 && !Score.Allows(trait.Action, parts[parent].Action)) parent--;
                    if (parent < 0 && (n > 0 || !Score.Allows(trait.Action, null))) continue;
                }
                if (trait.Action == Act.Pour && parent >= 0 && parts[parent].Material == Matter.Sun) continue;
                if (trait.Material == Matter.Ice && b.Heat > .25) continue;
                double weight = Affinity(trait, b, e, element, era);
                if (n == 0 && last != null && last.StartsWith("Sky/" + trait.Token + "/", StringComparison.Ordinal)) weight *= .2;
                if (trait.Emits && n == 0) weight *= .4;
                if (n > 0 && trait.Action == Act.Split) weight *= .55;
                // 指数竞赛，候选遍历次序不消耗随机流。
                double merit = Math.Log(roll.Unit(40 * n + i)) / weight;
                if (merit <= best) continue;
                best = merit;
                selected = i;
                from = parent;
            }
            if (selected < 0) break;
            var p = Traits[selected];
            bool pair = n > 0 && from < 0;
            if (pair) parts[0] = new Cue(parts[0].Action, parts[0].Material, scale:.85f, offset:-.6f);
            parts.Add(new Cue(p.Action, p.Material, from, pair ? .8f : .88f + .23f * (float)roll.Unit(300 + n), pair ? .6f : 0));
            used |= 1 << (int)p.Action;
        }
        return new Score(parts.ToArray());
    }

    internal static string SkyName(Score plan)
    {
        string key = "Sky/";
        for (int i = 0; i < plan.Count; i++)
            key += (plan[i].Material == Matter.None ? plan[i].Action.ToString() : plan[i].Material.ToString()) + "/";
        return key;
    }

    private void GatherSky(FortuneWorld world)
    {
        var e = Evolution;
        var heaven = world.Heaven;
        e.Charge = Math.Min(2, e.Charge + .012 + .024 * heaven.Full + .01 * e.Activity);
        if (e.Charge < 1 || Skies.Count >= 3 || world.Month - e.LastSky < 18 || heaven.Available < 4) return;
        var candidates = Prospects(world, true);
        var era = World.world.era_manager?.getCurrentAge()?.id;
        string last = RecentSkies.Count == 0 ? null : RecentSkies[RecentSkies.Count - 1];
        double best = double.NegativeInfinity;
        Pattern chosen = null;
        Weave mix = null;
        var origin = default(SkyRegion);
        foreach (var b in candidates)
        {
            if (!b.Ready) continue;
            var rng = new FortuneSample(b.Seed, 0, b.Tile, world.Month, 245, heaven.Full + b.Land - 1);
            int months = Math.Min((int)(heaven.Available / 2), 2 + (int)rng.Range(0, 3, 2, 3, out _));
            int limit = Math.Min(5, 2 + (int)(rng.Unit(7) * (2 + heaven.Full + b.Land)));
            limit = Math.Min(limit, 2 + (int)((b.Stock - 1) * 2));
            double score = b.Merit + .19 * rng.Unit(8) - (RecentCells.Contains(b.Cell) ? .38 : 0);
            if (score <= best) continue;
            var plan = GrowSky(b, e, heaven.Element, era, limit, last);
            if (plan.Count == 1 && plan[0].Action == Act.Cloud) continue;
            string key = SkyName(plan);
            if (RecentSkies.Contains(key)) score -= .64;
            if (score <= best) continue;
            best = score;
            origin = b;
            mix = Weave.Compile(plan, months, 6 + (int)(b.Land * 3), 15 + (int)(8 * rng.Unit(9)), (uint)b.Seed);
            chosen = mix.Bind(key, plan);
        }
        if (chosen == null || !ReferenceEquals(this, Current) || !ReferenceEquals(world, FortuneWorld.Current)) return;
        // 记录得选地域最显著的实际条件，供复盘，不能据此断言单一因果。
        double peak = 0;
        void Observe(string field, double value)
        {
            if (value <= peak) return;
            peak = value;
            mix.Cause = field;
        }
        Observe("Water", origin.Water);
        Observe("Rock", origin.Rock);
        Observe("Wood", origin.Wood);
        Observe("Heat", origin.Heat);
        Observe("Study", origin.Study);
        Observe("Society", origin.Society);
        Observe("Wild", origin.Wild);
        Observe("Taint", origin.Taint);
        Observe("Spirit", origin.Spirit);
        Observe("Rift", origin.Rift);
        var at = World.world.tiles_list[origin.Tile];
        if (!at.Type.ground || at.Type.block || at.Type.damage_units || !TryBegin(chosen, at, world, mix)) return;
        e.Charge -= 1;
        if (Regions.TryGetValue(origin.Cell, out var tide))
        {
            if (chosen.Has(Gift.Dirty)) tide.Loss = Math.Max(0, tide.Loss - 4);
            if (chosen.Has(Gift.Opening)) tide.Scar = Math.Max(0, tide.Scar - 3);
            if (chosen.Has(Gift.Clean)) tide.Bloom = Math.Max(0, tide.Bloom - 3);
        }
        RecentCells.Add(origin.Cell);
        RecentSkies.Add(chosen.Key);
        if (RecentCells.Count > 6) RecentCells.RemoveAt(0);
        if (RecentSkies.Count > 6) RecentSkies.RemoveAt(0);
    }
}
