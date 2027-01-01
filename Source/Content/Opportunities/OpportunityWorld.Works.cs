using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Content.SubWorlds;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.SubWorlds;
using Cultiway.Core.SubWorlds.Generation;
using Cultiway.Core.SubWorlds.Objects;
using Cultiway.Core.SubWorlds.Runtime;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>一份原件只认所在世界、原建筑与落点。转手不改作者，另记最后一次落笔者。</summary>
    internal sealed class Artwork
    {
        /// <summary>原件、本界、载体、作者、持印人、续笔人和内境编号。</summary>
        public long Id, Space, Building, Author, Holder, Scribe, Chamber;
        /// <summary>法门、建筑种类、落款与最近用料批次。</summary>
        public string Method, Asset, Signature, Batch;
        /// <summary>落点、完成度、最高落款境界、地貌与累计题写次数。</summary>
        public int Site, Stage, Realm, Sketch, Editions;
        /// <summary>仍由这件原作负责收回的桥面。</summary>
        public int[] Path = [];
        /// <summary>余墨、供养结算日、断供起日与总用量。</summary>
        public double Supply, Updated, DrySince = -1, Spent;
        /// <summary>可交接、原件已毁和正在撤效。</summary>
        public bool Offered, Destroyed, Fading;
        /// <summary>按法门找回现行规则，不保存运行对象。</summary>
        internal BrushCourse Course => Libraries.Manager.CultivateMethodLibrary.get(Method)?.Course as BrushCourse;
        /// <summary>原件登记的能力。</summary>
        internal bool Has(BrushPower effect) => (Course.Power & effect) != 0;
        /// <summary>已成篇且有墨可用。</summary>
        internal bool Live => Stage == 3 && Supply > 0 && !Destroyed && !Fading;
    }

    /// <summary>各界仍需维护或撤回的真迹。</summary>
    public List<Artwork> Works = new();
    /// <summary>本档已用的最大真迹编号。</summary>
    public long WorkNumber;
    private const int WorkLimit = 128, Piece = 10;
    internal const float StrokePrice = 8;

    internal readonly partial struct OmenSpace
    {
        /// <summary>每格只记陆、水、岩、林之一，不携带原地任何建筑、居民或库存。</summary>
        internal int Sketch(int tile, out int subjects)
        {
            int shape = 0;
            subjects = 0;
            for (int i = 0; i < 16; i++)
            {
                int at = At(tile % Width + (i % 4 - 2) * 2, tile / Width + (i / 4 - 2) * 2);
                if (at < 0) continue;
                var terrain = Surface(at);
                int value = terrain.mountains || terrain.rocks ? 2 :
                    TileTools.IsWaterTerrain(Base(at).id) ? 1 :
                    (room == null ? Main(at).building?.asset.is_vegetation == true :
                        room.Buildings.TryGetAtTile(at, out var tree) &&
                        AssetManager.buildings.get(tree.GetComponent<SubWorldBuilding>().BuildingAssetId)?.is_vegetation == true) ? 3 : 0;
                subjects |= 1 << value;
                shape |= value << (2 * i);
            }
            return shape;
        }

        /// <summary>只认原址的同一栋建筑。</summary>
        internal bool Original(Artwork work) => work.Space == Id && (uint)work.Site < Width * Height &&
            Standing(work.Site, work.Building, work.Asset);

        /// <summary>只找两岸之间连续的一至三格浅水。桥面走已有可通行地形。</summary>
        internal int[] Stroke(int site) => Stroke(site, out _);

        /// <summary>岸口是桥前的第一块干地，可能在画作任一侧。只有实际选中的水段才交付落脚点。</summary>
        internal int[] Stroke(int site, out int approach)
        {
            approach = site;
            int sx = site % Width, sy = site / Width;
            foreach (var (dx, dy) in directions)
                for (int side = -1; side <= 1; side += 2)
                {
                    int x = sx + dy * side, y = sy - dx * side;
                    if (Ground(At(x, y)) != BankCell) continue;
                    for (int j = 1; j <= 4; j++)
                    {
                        int cell = At(x + dx * j, y + dy * j);
                        byte state = Ground(cell);
                        if (state == WaterCell) continue;
                        if (j > 1 && state == BankCell)
                        {
                            approach = At(x, y);
                            int[] tiles = new int[j - 1];
                            for (int n = 1; n < j; n++) tiles[n - 1] = At(x + dx * n, y + dy * n);
                            return tiles;
                        }
                        break;
                    }
                }
            return [];
        }
    }

    /// <summary>优先取访客实际所在地，不能隔界使用停放原身的坐标。</summary>
    internal static bool Station(Actor actor, out OmenSpace land, out int tile)
    {
        land = default; tile = -1;
        if (actor?.data == null || !actor.isAlive() || actor.current_tile == null) return false;
        var worlds = ModClass.I.SubWorldManager;
        if (worlds.IsAway(actor))
        {
            if (!worlds.Locate(actor, out var room, out var foot) || room.Evacuating || room.Clock.IsPaused) return false;
            land = new OmenSpace(room);
            tile = land.At((int)foot.x, (int)foot.y);
        }
        else if (!actor.isInsideSomething()) tile = actor.current_tile.tile_id;
        return tile >= 0;
    }

    /// <summary>只在同一层寻找仍可交互的最近原件。</summary>
    private Artwork Closest(OmenSpace land, int tile, Func<Artwork, bool> allowed, float radius = 4)
    {
        Artwork best = null;
        float distance = radius * radius;
        foreach (var w in Works)
        {
            if (w.Space != land.Id || w.Destroyed || w.Fading) continue;
            float gap = (land.Center(w.Site) - land.Center(tile)).sqrMagnitude;
            if (gap > distance || !allowed(w) || !land.Original(w)) continue;
            distance = gap;
            best = w;
        }
        return best;
    }

    /// <summary>按工坊规则排除被占用或预订的原料。</summary>
    private static Entity Medium(ActorExtend owner, BrushCourse course)
    {
        foreach (var item in owner.GetItems())
            if (MaterialWorkshop.Available(item) && item.TryGetComponent(out MaterialLot lot) &&
                lot.Supports(course.Medium, Piece) && !string.IsNullOrEmpty(lot.Batch)) return item;
        return default;
    }

    /// <summary>优先接本人原笔。未得授权、身份不合、材料已转手或地形被占时，不支付也不写入。</summary>
    internal bool Inscribe(ActorExtend owner, bool commit, bool automatic = false) =>
        WriteWork(owner,commit,automatic);

    /// <summary>对已有原件续笔和落桥各有前提，验过再交原来的工序处理。</summary>
    internal bool WriteWork(ActorExtend owner,bool commit,bool automatic=false,bool bridge=false,bool funded=false,
        Action<Vector2,Vector2?> placed=null)
    {
        if (owner?.Base == null || !owner.HasCultisys<Xian>() || !Station(owner.Base, out var land, out int tile) ||
            owner.GetMainCultibook()==null || CultivateMethods.Active(owner) is not { Course: BrushCourse course } method ||
            BrushCourse.Read(owner) is not { Ready: > 0 } note || note.Method != method.id) return false;
        int level = owner.GetCultisys<Xian>().CurrLevel;
        if (level < 2 || !funded && owner.GetCultisys<Xian>().wakan < StrokePrice) return false;
        long author = owner.Base.id;
        var work = Closest(land, tile, w => w.Holder == author && w.Method == method.id);
        bool create = work == null;
        if (create)
        {
            if (Works.Count >= WorkLimit || Works.Count(w => w.Holder == author && !w.Destroyed) >= (automatic ? 1 : 3)) return false;
            int plot = -1;
            foreach (var (dx, dy) in directions)
            {
                int cell = land.At(tile % land.Width + dx, tile / land.Width + dy);
                if (land.Ground(cell) != BankCell || land.Occupied(cell)) continue;
                if (plot < 0) plot = cell;
                if ((course.Power & BrushPower.Passage) != 0 && land.Stroke(cell).Length > 0) { plot = cell; break; }
            }
            if (plot < 0) return false;
            work = new Artwork
            {
                Space = land.Id,
                Site = plot,
                Author = author,
                Holder = author,
                Signature = owner.Base.getName(),
                Asset = course.Anchor().id,
                Method = method.id,
                Updated = WorldCalendar.DayAt(land.Time)
            };
        }
        else if (work.Live && level <= work.Realm && (automatic || work.Supply > 16) &&
                 (!work.Has(BrushPower.Passage) || work.Path.Length != 0 || land.Stroke(work.Site).Length == 0)) return false;
        if (bridge && (!work.Has(BrushPower.Passage) || work.Path.Length>0 || land.Stroke(work.Site).Length==0))
            return false;
        Entity stock = Medium(owner, course);
        if (stock.IsNull) return false;
        if (!commit) return true;
        // 法术已将落笔费用纳入同一笔实付，失败由外层撤销。日常落笔仍在此处支付。
        using var payment = funded ? null : WakanResourceService.BeginAbility(owner, StrokePrice);
        if (!funded && payment == null) return false;
        if (create)
        {
            work.Building = land.Raise(work.Site, work.Asset);
            if (work.Building <= 0) return false;
            work.Id = ++WorkNumber;
            Works.Add(work);
        }
        work.Batch = stock.GetComponent<MaterialLot>().Batch;
        MaterialWorkshop.Deduct(stock, Piece);
        payment?.Commit();
        note.Used++;
        note.LastWork = work.Id;
        work.Scribe = author;
        work.Editions++;
        work.Realm = Math.Max(work.Realm, level);
        if (work.Stage == 0) work.Updated = WorldCalendar.DayAt(land.Time);
        work.Stage = Math.Min(3, work.Stage + 1);
        work.Supply = Math.Min(32, work.Supply + StrokePrice);
        work.DrySince = -1;
        if (work.Live && SchoolPractice.Read(owner) is { Lost: true } record)
        {
            record.Lost = false;
            ActorChronicle.Add(owner.Base, "RestoreGround", work.Signature);
        }
        if (work.Chamber == 0) work.Sketch = note.Sketch;
        int start = work.Site;
        if (work.Live && work.Has(BrushPower.Passage) && work.Path.Length == 0)
        {
            work.Path = land.Stroke(work.Site, out start);
            foreach (int cell in work.Path) land.Write(cell, WorldboxGame.TileTypes.CrossingBase, TopTileTypes.SpiritCauseway);
        }
        land.Publish();
        // 先记下本次实际落笔的原件和通路，消散和换界后不再追查物主的位置。
        placed?.Invoke(land.Center(start),work.Path.Length>0 ? land.Center(work.Path[work.Path.Length-1]) : null);
        if(placed==null)ResultArt.Show(work.Live ? PracticeArt.SealWork : PracticeArt.Dip, owner.Base, start: (land.Id, land.Center(work.Site), 0));
        ActorChronicle.Add(owner.Base, create ? "StartWork" : "ContinueWork", work.Signature, rank: work.Stage);
        return true;
    }

    /// <summary>持印人可以洗掉自己的一笔。最后一笔撤去由原件原有的收束过程负责。</summary>
    internal bool EraseStroke(ActorExtend owner,bool commit,Action<Vector2,Vector2?> placed=null)
    {
        if (!Station(owner.Base,out var land,out int tile) || BrushCourse.Read(owner) is not { } study) return false;
        var copy=Closest(land,tile,w=>w.Method==study.Method && w.Holder==owner.Base.id && !w.Offered &&
            w.Stage>0 && !w.Fading && w.Has(BrushPower.Shelter));
        if (copy==null) return false;
        if (!commit) return true;
        copy.Supply=Math.Max(0,copy.Supply-StrokePrice);
        copy.Stage--;
        copy.Scribe=owner.Base.id;
        if(copy.Stage==0) copy.Fading=true;
        placed?.Invoke(land.Center(copy.Site),null);
        return true;
    }

    /// <summary>持有者先开放让渡，接手人到原地接印。失主的原件可由同法传人收存。</summary>
    internal bool Title(ActorExtend owner, bool receive, bool commit)
    {
        if (!Station(owner.Base, out var land, out int tile) || !owner.HasCultisys<Xian>()) return false;
        long id = owner.Base.id;
        string method = owner.GetMainCultibook()?.CultivateMethodId;
        var work = Closest(land, tile, w => receive ? w.Holder != id && (w.Offered || w.Holder == 0) &&
            w.Method == method && BrushCourse.Read(owner)?.Method == method : w.Holder == id);
        if (work == null) return false;
        if (!commit) return true;
        if (receive)
        {
            work.Holder = id;
            work.Offered = false;
            BrushCourse.Read(owner).LastWork = work.Id;
            ActorChronicle.Add(owner.Base, "InheritWork", work.Signature);
        }
        else work.Offered = !work.Offered;
        ResultArt.Show(PracticeArt.TeachWay, owner.Base, start: (land.Id, land.Center(work.Site), 0));
        return true;
    }

    /// <summary>人物志跟随最近一次署名或接手的实物。</summary>
    internal Artwork WorkBy(ActorExtend owner, BrushStudy study) =>
        Works.Find(w => w.Id == study.LastWork && !w.Destroyed && (w.Author == owner.Base.id || w.Holder == owner.Base.id));

    /// <summary>从卷外将一份实种交给内境。先确认可到达的空地，再交割母株和养分。</summary>
    internal bool SowWork(ActorExtend owner, bool commit)
    {
        if (!Station(owner.Base, out var land, out int tile) || land.Id != 0) return false;
        var work = Closest(land, tile, w => w.Holder == owner.Base.id && w.Live && w.Realm >= 4 && w.Chamber > 0, 2);
        if (work == null || !ModClass.I.SubWorldManager.TryGet(work.Chamber, out var room) ||
            room.Evacuating || room.Clock.IsPaused || !room.SpawnPoints.TryGet(SubWorldSpawnPointNames.Entry, out int gate))
            return false;

        foreach (var seed in owner.GetItems())
        {
            if (!MaterialWorkshop.Available(seed) || !seed.TryGetComponent(out MaterialLot lot) ||
                string.IsNullOrEmpty(lot.Batch) || !PlantHarvest.CanSow(lot)) continue;
            var form = new NaturalForm(lot.NaturalCode);
            var kind = form.Valid ? PlantHarvest.Describe(form) : PlantHarvest.Find(lot.Part);
            if (kind == null || work.Supply <= kind.Cost) continue;
            if (!commit) return room.Temporary.Count < 8;
            if (!PlantSeason(room, gate, lot, kind, out _)) return false;
            work.Supply -= kind.Cost;
            work.Spent += kind.Cost;
            seed.DeleteEntity();
            return true;
        }
        return false;
    }

    /// <summary>画境引种和访客亲种共用本地花期、地块检查和采收名额。调用者负责不同的供养来源。</summary>
    internal static bool PlantSeason(SubWorldRuntime room, int gate, MaterialLot lot, PlantHarvest.Species kind, out int id)
    {
        id = 0;
        var inside = new OmenSpace(room);
        double ripe = inside.Time + kind.Years * 360 * WorldCalendar.DaySeconds;
        var crop = new SubWorldResourceState
        {
            SeedPart = kind.Part,
            Material = kind.Shape.id,
            Form = lot.NaturalCode,
            SourceBatch = lot.Batch,
            ReadyAt = ripe,
            ExpiresAt = ripe + 360 * WorldCalendar.DaySeconds
        };
        foreach (int cell in room.ReachableGround(gate, 9))
        {
            if (inside.Ground(cell) != BankCell || inside.Occupied(cell) ||
                (id = room.PlaceTemporary(Buildings.SpiritBloom.id, cell, crop)) <= 0) continue;
            return true;
        }
        return false;
    }

    /// <summary>两格内拜访已展开的原件，入口再查访客身份和可用落点。</summary>
    internal bool EnterWork(ActorExtend owner,bool commit) => EnterAt(owner,commit,null);

    /// <summary>进画成功后才报告足迹从何处消失。画内的坐标不投到画外。</summary>
    internal bool EnterAt(ActorExtend owner,bool commit,Action<Vector2,Vector2?> placed)
    {
        if (!Station(owner.Base, out var land, out int tile) || land.Id != 0) return false;
        var work = Closest(land, tile, w => w.Live && w.Chamber > 0, 2);
        if(work==null)return false;
        if(!commit)return true;
        var entry=land.Center(work.Site);
        if(!ModClass.I.SubWorldManager.TryEnter(work.Chamber,owner.Base))return false;
        placed?.Invoke(entry,null);
        return true;
    }
}
