using System;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Extensions;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>守田人、虫师和御兽师共用的现场照料。只操作本界实物与生灵。</summary>
internal static class Farmstead
{
    /// <summary>同城缺这一味才收一批。卖不出的果实仍在本人手里。</summary>
    /// <param name="owner">亲自行艺的人。</param>
    /// <param name="garden">照料手记。</param>
    /// <param name="batch">原物批号。</param>
    internal static void Market(ActorExtend owner, Husbandry garden, string batch)
    {
        var actor = owner.Base;
        var town = actor.city;
        if (town == null || actor.current_tile?.zone?.city != town || actor.money >= 99999 ||
            ModClass.I.SubWorldManager.IsAway(actor)) return;
        var item = owner.GetItems().FirstOrDefault(x => x.TryGetComponent(out MaterialLot v) && v.Batch == batch);
        if (item.IsNull || !MaterialWorkshop.Available(item)) return;
        var lot = item.GetComponent<MaterialLot>();
        var store = town.GetExtend();
        if (store.GetItems().Any(x => x.TryGetComponent(out MaterialLot v) && v.Form == "Whole" && v.Part == lot.Part) ||
            SettlementStock.Withdraw(town, "gold", 1) != 1) return;
        item.GetComponent<MaterialLot>().ConsignedCity = town.id;
        store.AddSpecialItem(item);
        actor.addMoney(1);
        garden.Sold++;
        ResultArt.Show(PracticeArt.Receipt, actor);
    }

    /// <summary>选择附近合适的另一亲本。未成年幼体未出师前，不反复催生。</summary>
    /// <param name="owner">亲自行艺的人。</param>
    /// <param name="page">本门实修记录。</param>
    /// <param name="parent">本人照看的亲本。</param>
    /// <param name="commit">为假时只检查能否操作。</param>
    internal static bool Pair(ActorExtend owner, ArtStudy page, Actor parent, bool commit) =>
        PairAt(owner,page,parent,commit,null);

    /// <summary>分巢成功时报告新生者的真实落点。日常繁育和法术共用一次结算。</summary>
    internal static bool PairAt(ActorExtend owner, ArtStudy page, Actor parent, bool commit,
        Action<UnityEngine.Vector2,UnityEngine.Vector2?> born)
    {
        if (page.Care is not { } book || ModClass.I.SubWorldManager.IsAway(owner.Base) ||
            ModClass.I.SubWorldManager.IsAway(parent) || !Pasture.Parent(parent) ||
            book.Young > 0 && World.world.units.get(book.Young) is { } last && last.isAlive() && !last.isAdult() ||
            owner.GetCultisys<Xian>().wakan < 8) return false;
        Actor mate = null;
        float best = float.MinValue;
        int left = 40;
        foreach (var other in Finder.getUnitsFromChunk(parent.current_tile, 1, 6))
        {
            if (--left < 0) break;
            if (!other.isAlive() || other == parent || !other.isSameSpecies(parent) || other.isInsideSomething() ||
                other.isInMagnet() || other.isFighting() || ControllableUnit.isControllingUnit(other) || ModClass.I.SubWorldManager.IsAway(other) ||
                Pasture.HomeOf(other) > 0 || SpiritBond.Bound(other) || !Pasture.Parent(other) ||
                !Pasture.Pair(parent, other) || SwarmPractice.Keeper(other) > 0) continue;
            float score = Pasture.Score(other);
            if (score > best || score == best && other.id < mate.id) { mate = other; best = score; }
        }
        if (mate == null) return false;
        if (!commit) return true;
        using var payment = WakanResourceService.BeginAbility(owner, 8);
        if (payment == null || Pasture.Newborn(parent, mate, parent.current_tile) is not { } child) return false;
        payment.Commit();
        book.Young = child.id;
        book.Mate = mate.id;
        book.Broods++;
        page.Effective++;
        page.Paid += 8;
        page.Next = page.Days + 30;
        if(born==null)ResultArt.Show(PracticeArt.Shelter,child,owner.Base);
        else born(parent.current_position,child.current_position);
        return true;
    }
}

/// <summary>虫师以一只本命虫为媒。花期相遇，两株得其一，留种要舍去一成收获。</summary>
internal sealed class SwarmPractice : LivingArt
{
    private const string Key = "cw.hive.keeper";

    /// <summary>只认原生虫类，不夺牧场和契约灵兽。</summary>
    /// <param name="insect">现场活虫。</param>
    internal static long Keeper(Actor insect)
    {
        insect.data.get(Key, out long id, 0);
        if (id <= 0 || World.world.units.get(id)?.isAlive() == true) return id;
        return PopulationRegister.InDirectory(id) ? id : 0;
    }

    /// <summary>托付的是同一只活虫。</summary>
    /// <param name="owner">亲自行艺的人。</param>
    /// <param name="garden">照料手记。</param>
    protected override Actor Charge(ActorExtend owner, Husbandry garden) =>
        World.world.units.get(garden.Root) is { } bug && bug.isAlive() && Keeper(bug) == owner.Base.id ? bug : null;

    /// <summary>交出本命虫后旧主不再控制它。</summary>
    /// <param name="owner">亲自行艺的人。</param>
    /// <param name="pupil">接手的同门。</param>
    /// <param name="life">交托的本命虫。</param>
    /// <param name="before">原主的照料记录。</param>
    /// <param name="after">接手人的照料记录。</param>
    /// <param name="commit">为假时只检查能否操作。</param>
    protected override bool Move(ActorExtend owner, ActorExtend pupil, Actor life, Husbandry before, Husbandry after, bool commit)
    {
        if (after != null && Charge(pupil, after) != null) return false;
        if (!commit) return true;
        life.data.set(Key, pupil.Base.id);
        after.Root = life.id;
        before.Root = 0;
        return true;
    }

    /// <summary>按真株等级选择下一代，最多四代。</summary>
    /// <param name="mother">受粉株品阶。</param>
    /// <param name="father">供粉株品阶。</param>
    /// <param name="rank">修行境界。</param>
    internal static int Cross(int mother, int father, int rank) =>
        Math.Max(mother, Math.Min(4, Math.Min(rank + 1, 1 + Math.Max(mother, father))));

    /// <summary>先领虫，再引虫传粉。无花期时以气护养，合适的虫类沿用双亲入口。</summary>
    /// <param name="owner">亲自行艺的人。</param>
    /// <param name="page">本门实修记录。</param>
    /// <param name="rank">修行境界。</param>
    /// <param name="commit">为假时只检查能否操作。</param>
    internal bool Work(ActorExtend owner, ArtStudy page, int rank, bool commit)
    {
        var actor = owner.Base;
        if (ModClass.I.SubWorldManager.IsAway(actor) || owner.GetCultisys<Xian>().wakan < 3) return false;
        var insect = page.Care == null ? null : Charge(owner, page.Care);
        if (insect == null)
        {
            int left = 40;
            foreach (var bug in Finder.getUnitsFromChunk(actor.current_tile, 1, 6))
            {
                if (left-- == 0) break;
                if (!Close(actor, bug, 5) || bug.isSapient() || bug.isBaby() || bug.isFighting() ||
                    !(bug.asset.source_meat_insect || bug.asset.name_taxonomic_class == "insecta") ||
                    Pasture.HomeOf(bug) > 0 || SpiritBond.Bound(bug) || Keeper(bug) > 0 || ControllableUnit.isControllingUnit(bug)) continue;
                if (!commit) return true;
                if (!WakanResourceService.TrySpend(owner, 3)) return false;
                (page.Care ??= new()).Root = bug.id;
                bug.data.set(Key, actor.id);
                page.Completed++;
                page.Begun++;
                Received(owner, page, bug, 1, 3, PracticeArt.ReturnHive);
                return true;
            }
            return false;
        }
        if (!Close(actor, insect, 6)) return false;
        if (VisitFlowers(owner,page,insect,rank,commit)) return true;
        if (rank >= 2 && Lessons(insect) >= 3 && Farmstead.Pair(owner, page, insect, commit)) return true;
        if (Lessons(insect) >= 3) return false;
        if (!commit) return true;
        if (!WakanResourceService.TrySpend(owner, 3)) return false;
        Received(owner, page, insect, 1, 3, PracticeArt.ReturnHive);
        return true;
    }

    /// <summary>定向授粉与日常侍弄走同样的择花、去重和跨株结算，不在缺花时偷换成繁殖。</summary>
    internal static bool VisitFlowers(ActorExtend owner,ArtStudy page,Actor insect,int rank,bool commit,
        Action<UnityEngine.Vector2,UnityEngine.Vector2?> pollenRoute=null)
    {
        if(page?.Care==null || insect==null || !Close(owner.Base,insect,6) || Keeper(insect)!=owner.Base.id ||
            ModClass.I.SubWorldManager.IsAway(owner.Base) || owner.GetCultisys<Xian>().wakan<3)return false;
        Actor flower = null;
        int limit = 48;
        foreach (var plant in Finder.getUnitsFromChunk(insect.current_tile, 1, 6))
        {
            if (limit-- == 0) break;
            if (plant.asset != Actors.Plant || !Close(insect, plant, 5) || PlantHarvest.Kind(plant) is not { } kind ||
                PlantHarvest.Need(plant, kind) <= 0) continue;
            plant.data.get("cw.pollinated", out int pollen, 0);
            if (flower == null) { if (pollen == 0) flower = plant; continue; }
            if (plant == flower || PlantHarvest.Kind(flower)?.Shape != kind.Shape) continue;
            if (!commit) return true;
            if (!WakanResourceService.TrySpend(owner, 3)) return false;
            flower.data.get("cw.strain", out int a, 0);
            plant.data.get("cw.strain", out int b, 0);
            int strain = Cross(a, b, rank);
            flower.data.set("cw.pollinated", strain);
            PlantHarvest.Feed(flower, PlantHarvest.Kind(flower), .12f);
            page.Care.Flowers++;
            page.Effective++;
            Received(owner, page, insect, strain, 3, PracticeArt.Pollinate);
            if(pollenRoute==null)ResultArt.Show(PracticeArt.Pollen,flower,insect);
            else pollenRoute(plant.current_position,flower.current_position);
            return true;
        }
        return false;
    }

    /// <summary>人物志只读当前虫与本人的传粉记录。</summary>
    /// <param name="owner">亲自行艺的人。</param>
    /// <param name="key">当前手艺的功法编号。</param>
    internal override string Describe(ActorExtend owner, string key)
    {
        var book = ArtCourse.Read(owner, key)?.Care;
        return book == null || Charge(owner, book) is not { } bug ? "待遇无主灵虫" :
            bug.getName() + " · 授粉" + book.Flowers + "次 · 留幼" + book.Broods + "次";
    }
}
