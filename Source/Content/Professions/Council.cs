using System;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Crafting;
using Cultiway.Content.Knowledge;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content;

/// <summary>地方教习、储备和声望归实际城市。各城在自己的季度评定中挑战总部，不全图排榜。</summary>
internal sealed partial class Society
{
    private readonly string standing = "cw.standing." + path, patron = "cw.patron." + path,
        review = "cw.review." + path, contest = "cw.contest." + path, legacy = "cw.legacy." + path;

    /// <summary>读取本地存量。</summary>
    private static int Local(City city, string key)
    {
        city.data.get(key, out int number, 0);
        return number;
    }

    /// <summary>跨国或重建后的旧组织没有任命权。占领者须先派出本国教习重新开课。</summary>
    private ActorExtend Principal(City city)
    {
        if (city?.kingdom?.data == null || !city.isAlive() || Seat(city.kingdom) == city) return null;
        city.data.get(patron, out long nation, 0);
        if (nation != city.kingdom.id || Local(city, charter) != Number(city.kingdom, charter)) return null;
        city.data.get(head, out long id, 0);
        var person = id > 0 ? World.world.units.get(id) : null;
        return person?.city == city && person.kingdom == city.kingdom && person.isAlive() &&
            person.TryGetExtend(out var owner) && Office(owner)?.HasPermission(SectPermissions.TeachSectCultibook) == true
            ? owner : null;
    }

    // 接任、复兴和建立分支在这里核对归属，防止新国沿用旧国任命或遗产额度。
    private void Register(City city, int generation)
    {
        city.data.get(patron, out long old, 0);
        if (old == city.kingdom.id && Local(city, charter) == generation) return;
        city.data.set(patron, city.kingdom.id);
        city.data.set(charter, generation);
        city.data.set(standing, 0);
        city.data.set(legacy, 0);
        city.data.set(reserve, Local(city, reserve) / 2);
        city.data.set(contest, 0L);
        city.data.set(head, 0L);
    }

    private static long Quarter => 1 + WorldCalendar.MonthIndex(World.world.getCurWorldTime()) / 3;

    // 季度之间按时间折减声望，只有授课或竞选时结算，不遍历各城。
    private int Support(City city, long quarter)
    {
        city.data.get(review, out long last, quarter);
        return (int)(Local(city, standing) * Math.Pow(.95, Math.Max(0, quarter - last)));
    }

    /// <summary>有实绩的本地教习才可开设分支。</summary>
    private void Found(ActorExtend owner, City city, int contribution)
    {
        Register(city, Roll(owner).Generation);
        var incumbent = Principal(city);
        if (incumbent == null || Roll(owner).Merit > Roll(incumbent).Merit)
            city.data.set(head, owner.Base.id);
        city.data.set(reserve, Math.Min(1000, Local(city, reserve) + contribution));
    }

    /// <summary>连续两个季度获得明显支持才能迁驻。原总部和当地实物留下，权限随新的首席变动。</summary>
    private void Council(ActorExtend owner, long quarter)
    {
        var city = owner.Base.city;
        var country = city.kingdom;
        City prior = Seat(country);
        if (prior == null) return;
        if (city == prior)
        {
            if (Key(country, head) == owner.Base.id && Scholarship.RankIn(owner, path) >= 9 &&
                Local(city, legacy) != Roll(owner).Generation && !ControllableUnit.isControllingUnit(owner.Base) &&
                Legacy(owner)) city.data.set(legacy, Roll(owner).Generation);
            return;
        }
        if (Principal(city)?.Base != owner.Base) return;
        var chief = Candidate(country, head);
        if (chief == null || chief.Base.city != prior || chief.Base == owner.Base) return;
        int support = Support(city, quarter);
        if (support < 6 || support < Support(prior, quarter) + 4 || Local(city, reserve) < 2)
        {
            city.data.set(contest, 0L);
            return;
        }
        city.data.get(contest, out long last, 0);
        city.data.set(contest, quarter);
        if (last <= 0 || quarter != last + 1) return;

        prior.data.set(patron, country.id);
        prior.data.set(charter, Roll(owner).Generation);
        prior.data.set(head, chief.Base.id);
        prior.data.set(reserve, Number(country, reserve));
        prior.data.set(contest, 0L);
        country.data.set(seat, city.id);
        country.data.set(head, owner.Base.id);
        country.data.set(deputy, chief.Base.id);
        country.data.set(reserve, Local(city, reserve) - 2);
        city.data.set(reserve, 0);
        city.data.set(head, 0L);
        city.data.set(contest, 0L);
        country.data.set(focus, Scholarship.SourcesIncludingObjects(owner, false)
            .FirstOrDefault(p => Scholarship.PathOf(p) == path)?.Title ?? "");
    }

    /// <summary>首席将本人已经布设的固定值守设施留给驻地。沿用移交时的储能、损耗和回收判定。</summary>
    internal bool Legacy(ActorExtend owner)
    {
        var actor = owner.Base;
        if (actor?.city == null || actor.kingdom?.data == null || actor.city != Seat(actor.kingdom) || actor.current_tile?.zone?.city != actor.city ||
            Office(owner)?.HasPermission(SectPermissions.ManageSect) != true || Scholarship.RankIn(owner, path) < 9 ||
            ModClass.I.SubWorldManager.IsAway(actor)) return false;
        foreach (var item in owner.GetItems().Take(32).ToArray())
        {
            if (!item.TryGetComponent(out InscribedDevice device) || device.Mobile || device.Owner != actor.id ||
                device.Nodes == null || device.Nodes.Length == 0 || device.Nodes.Any(node =>
                    World.world.GetTile(node.x, node.y)?.zone?.city != actor.city)) continue;
            // 只移交有独立供能条件的成品，不拆散正在使用的阵图。
            if (device.Pattern == null && InscribedDevices.Detach(owner, item, device.Revision)) return true;
        }
        return false;
    }
}
