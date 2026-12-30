using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Crafting;

/// <summary>同一处民居、会馆或城中库房，随经营者所学开席。原坛始终在本城实物库存。</summary>
internal sealed partial class TableArt
{
    /// <summary>主界按脚下小范围查真实建筑，不远程开席。</summary>
    /// <param name="actor">现场人物。</param>
    private static Building Counter(Actor actor)
    {
        if (!actor.hasTrait(ActorTraits.KeepShop.id) || actor.city == null || actor.isInsideSomething() ||
            ModClass.I.SubWorldManager.IsAway(actor) || actor.current_tile?.zone?.city != actor.city) return null;
        var at = actor.current_tile;
        Building best = null;
        int nearest = 17;
        for (int x = -4; x <= 4; x++)
            for (int y = -4; y <= 4; y++)
            {
                int distance = x * x + y * y;
                if (distance >= nearest || World.world.GetTile(at.x + x, at.y + y)?.building is not { } site ||
                    site.current_tile?.zone?.city != actor.city || site.isUnderConstruction() || !site.isUsable() ||
                    site.current_tile.isOnFire() || !(site.asset.storage || site.asset == Buildings.Lodge ||
                    site.asset.type is "type_house" or "type_hall")) continue;
                best = site;
                nearest = distance;
            }
        return best;
    }

    /// <summary>只采购农户已收款的整批，不借用公库中别的委托、器材和珍藏。</summary>
    /// <param name="actor">现场人物。</param>
    private Entity FromMarket(Actor actor)
    {
        if (!Autonomy.SettlementStock.CanDeposit(actor.city, "gold", 1)) return default;
        foreach (var item in actor.city.GetExtend().GetItems())
            if (item.TryGetComponent(out Components.MaterialLot lot) && lot.ConsignedCity == actor.city.id &&
                lot.Form == "Whole" && lot.Units >= 20 && MaterialWorkshop.Available(item) && Free(item) &&
                item.GetComponent<Core.Components.ItemShape>().Type == recipe.Main) return item;
        return default;
    }

    /// <summary>满三坛先售后酿。店毁时原物留在城库，另一处店可接收旧坛，不重置酒龄。</summary>
    /// <param name="owner">亲自行艺的人。</param>
    /// <param name="page">本门实修记录。</param>
    /// <param name="key">当前手艺的功法编号。</param>
    /// <param name="site">当前经营场所。</param>
    /// <param name="commit">为假时只检查能否操作。</param>
    /// <param name="full">原址是否已存满三批。</param>
    private bool AtCounter(ActorExtend owner, ArtStudy page, string key, Building site, bool commit, out bool full)
    {
        Entity first = default;
        double oldest = double.MaxValue;
        int count = 0;
        double today = Today(owner.Base);
        foreach (var item in owner.Base.city.GetExtend().GetItems())
        {
            if (!item.TryGetComponent(out Serving batch) || batch.Method != key || batch.Venue != site.id) continue;
            count++;
        }
        foreach (var item in owner.Base.city.GetExtend().GetItems())
        {
            if (!item.TryGetComponent(out Serving batch) || batch.Method != key || !Free(item)) continue;
            if (batch.Venue != site.id)
            {
                if (batch.Venue <= 0 || World.world.buildings.get(batch.Venue)?.isUsable() == true) continue;
                if (count >= 3) continue;
                if (commit) item.GetComponent<Serving>().Venue = site.id;
                count++;
            }
            if (batch.Made >= oldest || today < recipe.Limit(batch) && (today < batch.Next ||
                !batch.Open && today - batch.Made < recipe.Maturity)) continue;
            first = item;
            oldest = batch.Made;
        }
        full = count >= 3;
        if (first.IsNull) return false;
        int sales = page.Sales;
        if (!Serve(owner, page, first, false, commit, site)) return false;
        if (commit && !first.IsNull && page.Sales > sales)
            Serve(owner, page, first, false, true, site, first.GetComponent<Serving>().LastGuest);
        return true;
    }
}
