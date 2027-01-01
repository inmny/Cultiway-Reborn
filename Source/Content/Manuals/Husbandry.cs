using Cultiway.Content.Libraries;
using System;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content;

/// <summary>人的照管手记只记两株、一畦和最近一次交托。兽主由原契约认定。</summary>
public sealed class Husbandry
{
    /// <summary>主株和留给后人的分株。活体用原版人物编号。</summary>
    public long Root, Child;
    /// <summary>原种和留下待播的花果批次。</summary>
    public string Origin, Seed;
    /// <summary>洞天的单季作物使用当地建筑编号。</summary>
    public long Room;
    public int Bed;
    /// <summary>亲手交接与救护的次数。</summary>
    public int Given, Accepted, Rescued;
    /// <summary>经手过的最后一对亲本及幼体、传粉和田租实收。</summary>
    public long Mate, Young;
    public int Broods, Flowers, Sold;
    /// <summary>最近一次托付对象与原照料人。</summary>
    public long Previous, Mentor;
    /// <summary>城册和原人不共享可改写的手记。</summary>
    internal Husbandry Copy() => (Husbandry)MemberwiseClone();
}

/// <summary>共用现场定位、耗气和托付规则。生灵自己的经历随原版身份保存。</summary>
internal abstract class LivingArt : ArtPractice
{
    /// <summary>照料和愿意接手都用护生心。</summary>
    internal override ActorTrait Consent => ActorTraits.Nurture;

    /// <summary>活体的实收次数，换主不清零。</summary>
    internal static int Lessons(Actor life)
    {
        if (life?.data == null) return 0;
        life.data.get("cw.living.care", out int count, 0);
        return count;
    }

    /// <summary>三次实收一重，不能超过照料者的境界。</summary>
    public static int Potency(int visits, int rank) => 1 + Math.Min(Math.Min(4, rank), visits / 3);

    /// <summary>每一回由活体和本人各记一笔。未发生变化时不调用。</summary>
    protected static void Received(ActorExtend owner, ArtStudy note, Actor life, float value, float cost, ResultArt.Cue cue)
    {
        life.data.set("cw.living.care", Math.Min(1000000, Lessons(life) + 1));
        note.Reviewed++;
        note.Paid += cost;
        note.Last = value;
        note.Benefit += value;
        note.Next = note.Days + 3;
        ResultArt.Show(cue, life, owner.Base);
    }

    /// <summary>从双方所在的真实格网取距离，不碰访客停放位置。</summary>
    protected static bool Close(Actor actor, Actor life, float reach) =>
        life?.data != null && life.isAlive() && !life.isInMagnet() && !life.is_unconscious &&
        FormationSpace.Together(actor, life, out var room, out var here, out var there) &&
        (room == null ? !life.isInsideSomething() : !room.Clock.IsPaused && !room.Evacuating) &&
        (here - there).sqrMagnitude <= reach * reach;

    /// <summary>按所学篇查本人确实照料过的活物，再核对双方所在格网。只读不建档。</summary>
    internal static Actor Nearby(ActorExtend owner,CultivateMethodAsset method,float reach)
    {
        if (method.Course is not ArtCourse {Tradition:LivingArt job} ||
            ArtCourse.Read(owner,method.id)?.Care is not { } care || job.Charge(owner,care) is not { } life ||
            !Close(owner.Base,life,reach))return null;
        return life;
    }

    /// <summary>不同生灵由各自的实际权属选出。</summary>
    protected abstract Actor Charge(ActorExtend owner, Husbandry garden);
    /// <summary>活体验证与更换归属一次完成。</summary>
    protected abstract bool Move(ActorExtend owner, ActorExtend pupil, Actor life, Husbandry before, Husbandry after, bool commit);

    /// <summary>只托付原件，保留双方自己的工课、真气与收获。</summary>
    internal override bool Entrust(ActorExtend owner, ArtCourse course, bool commit)
    {
        if (ArtCourse.Read(owner, course.Key)?.Care is not { } book) return false;
        var life = Charge(owner, book);
        if (!Close(owner.Base, life, 5)) return false;
        var pupil = Successor(owner, course, p => Close(p.Base, life, 5) && ArtCourse.Read(p, course.Key) is { Target: 0 } page &&
            Move(owner, p, life, book, page.Care, false));
        if (pupil == null) return false;
        if (!commit) return true;
        var ledger = ArtCourse.Read(pupil, course.Key);
        var next = ledger.Care ?? new Husbandry();
        if (!Move(owner, pupil, life, book, next, true)) return false;
        ledger.Care = next;
        next.Accepted++;
        next.Mentor = owner.Base.id;
        book.Given++;
        book.Previous = life.id;
        ActorChronicle.Add(pupil.Base, "ReceiveLife", life.getName(), person: owner.Base);
        ActorChronicle.Add(owner.Base, "PassLife", life.getName(), person: pupil.Base);
        ResultArt.Show(course.Gesture.Trust, pupil.Base, owner.Base);
        return true;
    }
}

/// <summary>从同一份种材出发。主界栽成可多年采收的活株，洞天栽成按当地岁月成熟的季作。</summary>
internal sealed class OrchardPractice : LivingArt
{
    /// <summary>同一人只认自己亲种或正式接手的植株。</summary>
    private static Actor Tree(long id)
    {
        var plant = id > 0 ? World.world.units.get(id) : null;
        return plant?.data != null && plant.isAlive() && plant.asset == Actors.Plant ? plant : null;
    }

    /// <summary>优先分株，无分株时将母株一并托付。</summary>
    protected override Actor Charge(ActorExtend owner, Husbandry garden) => Tree(garden.Child) ?? Tree(garden.Root);

    /// <summary>不复制、移栽或刷新花期。交接后旧主手中已有的果实不会跟着树走。</summary>
    protected override bool Move(ActorExtend owner, ActorExtend pupil, Actor life, Husbandry before, Husbandry after, bool commit)
    {
        if (Tree(after?.Root ?? 0) != null || Tree(after?.Child ?? 0) != null) return false;
        if (!commit) return true;
        after.Root = life.id;
        after.Origin = PlantHarvest.ParentOf(life);
        after.Seed = null;
        if (before.Child == life.id) before.Child = 0;
        else { before.Root = 0; before.Seed = null; }
        return true;
    }

    /// <summary>只读背包中未被别人占用、可播种的原批。</summary>
    private static Entity Seed(ActorExtend owner, string batch = null)
    {
        foreach (var item in owner.GetItems())
            if (MaterialWorkshop.Available(item) && !Autonomy.SupplyOrders.Reserved(item) &&
                !item.HasComponent<SectTreasureLoan>() && item.TryGetComponent(out MaterialLot lot) &&
                !string.IsNullOrEmpty(lot.Batch) && (batch == null || lot.Batch == batch) && PlantHarvest.CanSow(lot))
                return item;
        return default;
    }

    /// <summary>仍取原批和原来的六处落点。根株在时，第二株必须来自这株已留的种。</summary>
    internal static bool StartBed(ActorExtend owner,bool commit,Action<UnityEngine.Vector2,UnityEngine.Vector2?> place=null)
    {
        if (ModClass.I.SubWorldManager.IsAway(owner.Base) || ArtCourse.Read(owner,CultivateMethods.SpringWay.id) is not { } page)
            return false;
        var book=page.Care;
        bool second=Tree(book?.Root??0)!=null;
        if(second && (book.Seed==null || Tree(book.Child)!=null))return false;
        return Plant(owner,page,Seed(owner,second?book.Seed:null),second,commit,place);
    }

    /// <summary>只尝试近身的六个落点，原生间距检查仍由播种入口处理。</summary>
    private static bool Plant(ActorExtend owner, ArtStudy page, Entity seed, bool second, bool commit,
        Action<UnityEngine.Vector2,UnityEngine.Vector2?> place=null)
    {
        if (seed.IsNull || owner.GetCultisys<Xian>().wakan < 3) return false;
        if (!commit) return true;
        var lot = seed.GetComponent<MaterialLot>();
        var actor = owner.Base;
        var at = actor.current_tile;
        using var price = WakanResourceService.BeginAbility(owner, 3);
        if (price == null) return false;
        foreach (var (dx, dy) in Beds)
        {
            var bed = World.world.GetTile(at.x + dx, at.y + dy);
            if (bed == null || bed.isOnFire() || !PlantHarvest.SowAt(actor, seed, bed, out long planted)) continue;
            price.Commit();
            var book = page.Care ??= new();
            if (second) { book.Child = planted; book.Seed = null; }
            else { book.Root = planted; book.Origin = lot.Batch; book.Child = 0; book.Seed = null; }
            page.Begun++;
            page.Completed++;
            page.Paid += 3;
            page.Subject = lot.Part;
            if(place==null)ResultArt.Show(PracticeArt.Sprout, Tree(planted), actor);
            else place(new UnityEngine.Vector2(bed.x+.5f,bed.y+.5f),null);
            return true;
        }
        return false;
    }

    private static readonly (int, int)[] Beds = [(1, 0), (-2, 0), (0, -2), (0, 2), (-1, -1), (1, 1)];

    /// <summary>洞天只在可达土岸下种，沿用画境的上限、实物采收和到期撤场。</summary>
    private static bool InRoom(ActorExtend owner, ArtStudy note, long roomId, int cell, bool commit)
    {
        if (!ModClass.I.SubWorldManager.TryGet(roomId, out var room) || room.Temporary.Count >= 8) return false;
        if (note.Care is { Room: > 0 } old && ModClass.I.SubWorldManager.TryGet(old.Room, out var last) && last.Resources.ContainsKey(old.Bed)) return false;
        var seed = Seed(owner);
        if (seed.IsNull) return false;
        var lot = seed.GetComponent<MaterialLot>();
        var form = new NaturalForm(lot.NaturalCode);
        var kind = form.Valid ? PlantHarvest.Describe(form) : PlantHarvest.Find(lot.Part);
        if (kind == null || owner.GetCultisys<Xian>().wakan < kind.Cost + 3) return false;
        if (!commit) return true;
        using var price = WakanResourceService.BeginAbility(owner, kind.Cost + 3);
        if (price == null || !OpportunityWorld.PlantSeason(room, cell, lot, kind, out int local)) return false;
        seed.DeleteEntity();
        price.Commit();
        var book = note.Care ??= new();
        book.Room = roomId; book.Bed = local;
        note.Paid += kind.Cost + 3;
        note.Begun++; note.Completed++;
        ResultArt.Show(PracticeArt.Sprout, owner.Base);
        return true;
    }

    /// <summary>按实收行功。先留一份可以再种的花果，分株已活才在后季兼取枝叶。</summary>
    internal bool Work(ActorExtend owner, ArtStudy page, int rank, bool commit)
    {
        var actor = owner.Base;
        if (!OpportunityWorld.Station(actor, out var land, out int at)) return false;
        if (land.Id != 0) return InRoom(owner, page, land.Id, at, commit);
        var garden = page.Care;
        var plant = Tree(garden?.Root ?? 0);
        if (plant == null)
        {
            if (Tree(garden?.Child ?? 0) is { } heir)
            {
                if (!commit) return true;
                garden.Root = heir.id; garden.Child = 0; garden.Origin = PlantHarvest.ParentOf(heir);
                garden.Seed = null; page.Missed++;
                ResultArt.Show(PracticeArt.Sprout.Proven, actor);
                return true;
            }
            if (commit && garden?.Root > 0) { garden.Root = 0; page.Missed++; }
            return Plant(owner, page, Seed(owner), false, commit);
        }
        if (!Close(actor, plant, 2.5f)) return false;
        if (rank >= 1 && garden.Seed != null && Tree(garden.Child) == null)
        {
            var cutting = Seed(owner, garden.Seed);
            if (!cutting.IsNull && Plant(owner, page, cutting, true, commit)) return true;
            if (commit && cutting.IsNull) garden.Seed = null;
        }
        bool farm = actor.hasTrait(ActorTraits.KeepShop.id);
        if (farm && Tree(garden.Child) is { } sibling && Close(actor,sibling,3) &&
            PlantHarvest.Ready(sibling) && !PlantHarvest.Ready(plant))
        {
            if (!commit) return true;
            if (!PlantHarvest.Gather(actor,sibling,false,out string crop)) return false;
            Farmstead.Market(owner,garden,crop);
            page.Effective++;
            ResultArt.Show(PracticeArt.YieldFruit,actor,sibling);
            return true;
        }
        if (PlantHarvest.Ready(plant))
        {
            bool side = !farm && rank >= 2 && Tree(garden.Child) != null && PlantHarvest.SideAvailable(plant);
            if (!commit) return true;
            if (!PlantHarvest.Gather(actor, plant, side, out string batch)) return false;
            if (!side && Tree(garden.Child) == null) garden.Seed = batch;
            else if (farm) Farmstead.Market(owner,garden,batch);
            page.Effective++;
            ResultArt.Show(PracticeArt.YieldFruit, actor, plant);
            return true;
        }
        var kind = PlantHarvest.Kind(plant);
        if (kind == null) return false;
        if (farm && Tree(garden.Child) is { } daughter && Close(actor,daughter,3) && PlantHarvest.Kind(daughter) is { } second &&
            PlantHarvest.GrowthFrame(daughter) < PlantHarvest.GrowthFrame(plant) && PlantHarvest.Need(daughter,second)>0)
        {
            plant = daughter;
            kind = second;
        }
        float dose = Math.Min(PlantHarvest.Need(plant, kind), .05f * Potency(Lessons(plant), rank));
        if (dose <= 0 || owner.GetCultisys<Xian>().wakan < dose * 4) return false;
        if (!commit) return true;
        using var pay = WakanResourceService.BeginAbility(owner, dose * 4);
        if (pay == null) return false;
        float growth = PlantHarvest.Feed(plant, kind, dose);
        if (growth <= 0) return false;
        pay.Commit();
        Received(owner, page, plant, growth, dose * 4, PracticeArt.Sprout);
        return true;
    }

    /// <summary>人物志展示的是当前活株，采后回到零。</summary>
    internal override string Describe(ActorExtend owner, string key)
    {
        var book = ArtCourse.Read(owner, key)?.Care;
        if (book?.Room > 0 && ModClass.I.SubWorldManager.TryGet(book.Room, out var room) &&
            room.Resources.TryGetValue(book.Bed, out var crop) && !crop.Depleted && ModClass.I.SubWorldManager.Locate(owner.Base,out var current,out _) && current==room)
            return string.Format("Cultiway.Grove.Season".Localize(), Math.Max(0, (crop.ReadyAt - room.Clock.LocalTime) / WorldCalendar.DaySeconds));
        var plant = Tree(book?.Root ?? 0);
        return plant == null ? "Cultiway.Grove.Wait".Localize() :
            string.Format("Cultiway.Grove.Root".Localize(), PlantHarvest.Kind(plant)?.Name, PlantHarvest.GrowthFrame(plant),
                Tree(book.Child) != null ? 1 : 0, book.Given, book.Accepted) + (book.Sold>0 ? " · 入市"+book.Sold+"批" : "");
    }
}
