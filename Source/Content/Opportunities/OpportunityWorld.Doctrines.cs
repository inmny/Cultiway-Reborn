using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using Cultiway.Core.Chronicles;
using Newtonsoft.Json;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>只存版本谱和近期确有修行的地点。法诀、属性和术池仍属于功法库。</summary>
    internal sealed class Edition
    {
        public string Root, Parent, Name;
        public int Depth;
        public long Last;
        public bool Quiet;
        public Dictionary<int, Circle> Circles = new();
    }

    internal sealed class Circle
    {
        public int Tile;
        public double Reach;
        public long Month;
        public bool Established;

        internal double Strength(long now) => Reach * Math.Pow(.5, Math.Max(0, now - Month) / 120d);
    }

    public Dictionary<string, Edition> Editions = new();
    public long LastReview;
    [JsonIgnore] private int[] beacons;
    internal int[] Beacons => beacons ??= Editions.Values.Where(e => !e.Quiet)
        .SelectMany(e => e.Circles.Values).Where(v => v.Established)
        .OrderByDescending(v => v.Reach).Select(v => v.Tile).Distinct().Take(48).ToArray();
    [JsonIgnore] private readonly List<string> retired = new();

    private Edition Register(string key, string title)
    {
        if (!Editions.TryGetValue(key, out var info))
            Editions[key] = info = new Edition { Root = key, Name = title, Last = FortuneWorld.Current.Month };
        return info;
    }

    internal void Revise(Actor author, string key, string title, string parent, string previous)
    {
        var version = Register(key, title);
        if (string.IsNullOrEmpty(parent) || parent == key || version.Parent != null) return;
        var old = Register(parent, previous);
        version.Parent = parent;
        version.Root = old.Root;
        version.Depth = old.Depth + 1;
        Notify(WorldLogs.LogTeaching, "Branch", author.current_tile, author.getName(), previous);
    }

    private void SchoolFact(string key, Edition version, string kind, WorldTile ground, Actor person = null)
    {
        if (!WorldChronicle.Active || ground == null) return;
        var witnesses = new List<Witness>();
        if (person != null) witnesses.Add(WorldChronicle.ActorRef(person));
        witnesses.Add(new Witness("book:" + key, version.Name, "work"));
        witnesses.Add(new Witness("area:" + Cell(ground), "", "place"));
        double time = World.world.getCurWorldTime();
        WorldChronicle.Book.Append(new Fact(new HistoryStamp(time, WorldCalendar.Year(time), x: ground.x, y: ground.y),
            "Lineage", witnesses.ToArray(), kind, major: true));
        Notify(WorldLogs.LogTeaching, kind, ground, person?.getName(), version.Name);
    }

    /// <summary>取得新知识或精进过关才登记。书册本身、读档重建、重复赋值不计传人。</summary>
    internal void Study(Actor actor, CultibookAsset book, float before, float after)
    {
        if (after <= before || before > 0 && (int)(before / 25) == (int)(after / 25) ||
            actor?.current_tile == null || string.IsNullOrEmpty(book.id) || !WorldChronicle.CanWrite(actor) ||
            ModClass.I.WorldSaves.Restoring) return;
        var ground = actor.current_tile;
        if (ModClass.I.SubWorldManager?.TryGetVisitor(actor.id, out var space, out _) == true)
        {
            var gate = Sites.Values.FirstOrDefault(s => s.Space == space);
            if (gate != null) ground = gate.Ground;
            else if (ModClass.I.SubWorldManager.Get(space) is { } runtime)
                ground = World.world.GetTile(runtime.Anchor.X, runtime.Anchor.Y);
            if (ground == null) return;
        }
        long now = FortuneWorld.Current.Month;
        var version = Register(book.id, book.Name);
        int region = Cell(ground);
        if (!version.Circles.TryGetValue(region, out var circle))
            version.Circles[region] = circle = new Circle { Tile = ground.tile_id };
        double strength = circle.Strength(now);
        circle.Reach = Math.Min(20, strength + (before > 0 ? .25 : 1) / (1 + .12 * strength));
        circle.Month = version.Last = now;
        if (version.Quiet)
        {
            version.Quiet = false;
            beacons = null;
            SchoolFact(book.id, version, "Revive", ground, actor);
        }
        if (!circle.Established && circle.Reach >= 3)
        {
            circle.Established = true;
            beacons = null;
            SchoolFact(book.id, version, "School", ground, actor);
            Contribute(actor.GetExtend(), FortuneUse.Study);
        }
    }

    internal float Affinity(WorldTile ground, string key)
    {
        if (ground == null || key == null || !Editions.TryGetValue(key, out var info) || info.Quiet) return 0;
        int area = Cell(ground);
        double Local(Edition e) => e.Circles.TryGetValue(area, out var cell) ? cell.Strength(FortuneWorld.Current.Month) : 0;
        double weight = Local(info);
        if (info.Root != key && Editions.TryGetValue(info.Root, out var root) && !root.Quiet)
            weight += Local(root) * .25;
        return (float)((During(Epoch.Schools) ? 75 : 60) * weight / (4 + weight));
    }

    /// <summary>每年整理近期活动。静默只表示多年未见研习，不推断远方传人已经死亡。</summary>
    private void Review(long month)
    {
        if (month - LastReview < 12) return;
        LastReview = month;
        beacons = null;
        retired.Clear();
        foreach (var pair in Editions)
        {
            var version = pair.Value;
            if (!version.Quiet && month - version.Last >= 360 && version.Circles.Count > 0)
            {
                var center = version.Circles.Values.OrderByDescending(c => c.Strength(month)).First();
                version.Quiet = true;
                SchoolFact(pair.Key, version, "Fade", World.world.tiles_list[center.Tile]);
            }
            foreach (var local in version.Circles.ToArray())
            {
                double reach = local.Value.Strength(month);
                if (reach < 1) local.Value.Established = false;
                if (reach < .05) version.Circles.Remove(local.Key);
            }
            if (month - version.Last >= 600 && Libraries.Manager.CultibookLibrary.get(pair.Key) == null)
                retired.Add(pair.Key);
        }
        foreach (var key in retired) Editions.Remove(key);
    }
}
