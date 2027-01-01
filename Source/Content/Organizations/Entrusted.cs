using System.Collections.Generic;
using Cultiway.Core;
using System.Linq;

namespace Cultiway.Content.Organizations;

/// <summary>由原玩法保管的名册。组织总册保留稳定编号、沿革和驻地，不另存成员、积分或实物。</summary>
internal interface IRegister
{
    /// <summary>当前主持人的永久编号。</summary>
    long Head { get; }
    /// <summary>成员与可用贡献，包含暂离驻地和城册中的人。</summary>
    IReadOnlyDictionary<long, int> Credits { get; }
    /// <summary>按原规则办理入会。</summary>
    bool Admit(Actor actor);
    /// <summary>按原规则办理离任。</summary>
    bool Resign(Actor actor);
}

/// <summary>受托组织与自理组织共用索引、继任、历史和协同行动。原账的变动只更新涉及的成员。</summary>
internal sealed partial class Registry
{
    /// <summary>建立或重绑一份名册。读档时只恢复索引，已有组织的沿革与驻地不变。</summary>
    internal Association BindRoll(long id, IRegister source, string name, Charter charter, long founder, long city,
        double founded, bool restoring)
    {
        var g = Get(id);
        if (g is not { Living: true, Entrusted: true, Register: null })
        {
            g = Create(name, charter, null, Town(city), 0, true);
            g.Founder = founder;
            g.Founded = WorldCalendar.Year(founded);
        }
        g.Chief = g.Home.Governor = source.Head;
        g.Register = source;
        g.Name = name;
        g.Rule = charter.Copy();
        g.State = Standing.Active;
        foreach (long person in source.Credits.Keys) IndexMember(g, person);
        if (!restoring) Log(g, "UnionFounded", name, Person(g.Chief));
        return g;
    }

    /// <summary>原账损坏或整段缺失时，不把空壳当成普通组织重新招募。</summary>
    internal void EndUnclaimed()
    {
        foreach (var g in Groups.Values.Where(x => x.Entrusted && x.Living && x.Register == null))
            Close(g, 0);
    }

    /// <summary>两类名册使用同一个驻地和人物查询入口。</summary>
    private void IndexMember(Association g, long person)
    {
        g.Track(person);
        Add(byPerson, person, g.Id);
    }

    /// <summary>离任和解散都撤销人物反查，不留空的成员表。</summary>
    private void UnindexMember(Association g, long person)
    {
        g.Forget(person);
        if (!byPerson.TryGetValue(person, out var ids)) return;
        ids.Remove(g.Id);
        if (ids.Count == 0) byPerson.Remove(person);
    }

    /// <summary>任免、换身与改制共用一次变更。缺席的合法继承人保留职位，不强制唤醒。</summary>
    internal void ReviseRoll(Association g, long departed = 0, long joined = 0, bool replaced = false,
        Charter charter = null, string name = null)
    {
        if (!Bound(g)) return;
        if (departed > 0) UnindexMember(g, departed);
        if (joined > 0) IndexMember(g, joined);
        if (replaced && g.Founder == departed) g.Founder = joined;
        if (g.Chief != g.Register.Head)
            InstallChief(g, g.Register.Head, replaced);
        if (charter != null)
        {
            g.Rule = charter.Copy();
            g.Name = name;
            g.Reforms++;
            Log(g, "UnionReform", name, Person(g.Chief));
        }
        g.Revision++;
    }

    /// <summary>撤销组织登记。公仓清理由原账在同一次离任中完成。</summary>
    internal void RetireRoll(Association g)
    {
        if (!Bound(g)) return;
        while (g.Roster.Count > 0) UnindexMember(g, g.Roster[g.Roster.Count - 1]);
        g.Register = null;
        Close(g, 0);
    }

    /// <summary>检查旧档同号引用及已解散组织。</summary>
    internal bool Bound(Association g) => this == Current && g is { Living: true, Register: not null } && Get(g.Id) == g;

    /// <summary>从实际名册和当前章程读取身份。职权不跨组织、跨存档转借。</summary>
    internal Right Office(Association g, long id) =>
        Bound(g) && g.Register.Credits.ContainsKey(id) ? id == g.Chief ? Right.All : g.Rule.Members : Right.None;

    /// <summary>只记实际发生的事务，只有重要变化进入世界历史。</summary>
    internal void Record(Association g, long actor, string text, string fact = null)
    {
        if (!Bound(g) || !g.Positions.ContainsKey(actor)) return;
        g.Home.Last = text;
        Log(g, fact, text, Person(actor));
    }
}
