using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Core;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Autonomy;

/// <summary>家族沿用原氏族的人员、亲属和继任关系。家学需要在场的长辈亲授。</summary>
internal static class ClanLineage
{
    private const string Seat = "Cultiway.Lineage.Seat";
    private const string Holder = "Cultiway.Lineage.Holder";
    private const string Heritage = "Cultiway.Lineage.Book";
    private const string Month = "Cultiway.Lineage.Month";
    private const string Heir = "Cultiway.Lineage.Heir";

    /// <summary>原版首领暂时离界时，由仍在本地的成年成员代管。</summary>
    internal static Actor Steward(Clan clan)
    {
        var head = clan.getChief();
        if (Local(head, clan)) return head;
        Actor elder = null;
        foreach (var member in clan.units)
            if (Local(member, clan) && (elder == null || member.getAge() > elder.getAge())) elder = member;
        return elder;
    }

    private static bool Local(Actor actor, Clan clan) => actor != null && actor.data != null && actor.isAlive() &&
        actor.clan == clan && !actor.isBaby() && !ModClass.I.SubWorldManager.IsAway(actor);

    /// <summary>从原氏族资料读取上一轮真正确认的传人。</summary>
    internal static Actor Successor(Clan clan)
    {
        clan.data.get(Heir, out long id, 0);
        var next = id > 0 ? World.world.units.get(id) : null;
        return next != null && next.isAlive() && next.clan == clan && next != clan.getChief() ? next : null;
    }

    /// <summary>普通家庭有成年后代时可以立族，沿用原版扩族限制与原有氏族。</summary>
    internal static void Visit(Actor member)
    {
        if (member == null || member.isRekt() || !member.isAlive() || member.city == null || member.isBaby() ||
            member.has_attack_target || ModClass.I.SubWorldManager.IsAway(member)) return;
        long month = WorldCalendar.MonthIndex(World.world.getCurWorldTime());
        var clan = member.clan;
        if (clan == null && member.hasFamily() && member.getAge() >= 35)
        {
            member.data.get(Month, out long checkedAt, -1);
            if (checkedAt >= month) return;
            member.data.set(Month, month);
            foreach (var child in member.getChildren(false))
            {
                if (child == null || !child.isAlive() || child.hasClan() || child.city != member.city || child.isBaby()) continue;
                clan = World.world.clans.newClan(member, true);
                if (clan != null) HistoryFacts.Membership(member, "Family");
                break;
            }
        }
        if (clan == null || clan.data == null) return;
        clan.data.get(Month, out long last, -1);
        if (last >= month) return;
        clan.data.set(Month, month);
        clan.checkMembersForNewChief();
        Actor steward = Steward(clan);
        if (steward == null || steward.city == null) return;
        clan.data.get(Seat, out long seat, 0);
        if (seat == 0 || World.world.cities.get(seat)?.isAlive() != true) clan.data.set(Seat, steward.city.id);
        clan.data.get(Holder, out long former, 0);
        if (former != steward.id)
        {
            clan.data.set(Holder, steward.id);
            Testing.SimulationLab.Active?.Session.Add("lineage.succession");
        }
        var master = steward.GetExtend();
        var book = master.GetMainCultibook();
        if (book == null || master.GetMainCultibookMastery() < 40) return;
        clan.data.get(Heritage, out string tradition, "");
        if (string.IsNullOrEmpty(tradition)) clan.data.set(Heritage, book.id);
        else if (book.id != tradition) return;
        foreach (var relative in clan.units)
        {
            if (relative == steward || !Local(relative, clan) || relative.city != steward.city ||
                relative.getAge() >= steward.getAge() || relative.has_attack_target ||
                (relative.current_position - steward.current_position).sqrMagnitude > 64 ||
                !SkillTargetRelationResolver.IsFriendly(steward, relative)) continue;
            var student = relative.GetExtend();
            if (!student.HasCultisys<Xian>() || student.GetMaster(book) > 0 || student.GetMainCultibook() != null && PathSupport.Interest(student,book) <= 0) continue;
            if (!student.HasMaster() && !master.TryRecruit(student)) continue;
            if (student.GetMaster() != steward || !master.TeachCultibook(student, book)) continue;
            if (Successor(clan) == null) clan.data.set(Heir, relative.id);
            Testing.SimulationLab.Active?.Session.Add("lineage.taught");
            break;
        }
    }
}
