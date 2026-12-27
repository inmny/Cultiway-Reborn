using Friflo.Engine.ECS;
using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Knowledge;
using Cultiway.Core;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Libraries;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>个人保存入会时的国家与届次。总部和公产只在国家存一份。</summary>
public struct Fellowship
{
    public long Nation;
    public int Generation, Merit;
    public long Reviewed;
}

/// <summary>由现有日程推动的职业组织。只有本国活跃成员在本地办理入会、迁驻与继任。</summary>
internal sealed partial class Society(string path)
{
    internal static readonly Society Academy = new(nameof(Magic)), Order = new(nameof(Knight));
    internal static readonly Society[] Schools = [Academy,Order];
    internal string Pattern => this==Academy?"Academy":"Order";
    internal bool Enrolled(ActorExtend actor,int generation)=>Roll(actor).Generation==generation;

    /// <summary>把王国旧档的本届公学和地方教习接到统一组织目录，旧储备仍按原用途核销。</summary>
    internal void Import(City city, Actor member=null)
    {
        var country=city.kingdom;
        int generation=Number(country,charter);
        if(generation<=0) return;
        Organizations.Registry.Current.National(city,path,generation,Key(country,seat),Key(country,head),
            Principal(city)?.Base.id??0,member);
    }

    internal static Society For(string field) => field == nameof(Magic) ? Academy : field == nameof(Knight) ? Order : null;

    private readonly string seat = "cw.seat." + path, head = "cw.head." + path, deputy = "cw.deputy." + path,
        charter = "cw.charter." + path, reserve = "cw.reserve." + path, focus = "cw.focus." + path;
    private readonly string label = "Cultiway.Society." + path;

    private static class Offices
    {
        internal static readonly SectRoleAsset Member = new() { permissionIds = [SectPermissions.ReadBasicScripture.id] };
        internal static readonly SectRoleAsset Tutor = new() { authority = 1, permissionIds =
            [SectPermissions.ReadBasicScripture.id, SectPermissions.TeachSectCultibook.id, SectPermissions.WriteScripture.id] };
        internal static readonly SectRoleAsset Chair = new() { authority = 2, permissionIds =
            [.. Tutor.permissionIds, SectPermissions.ManageSect.id] };
    }

    private ref Fellowship Roll(ActorExtend actor)
    {
        if (this == Academy) return ref actor.GetCultisys<Magic>().school;
        return ref actor.GetCultisys<Knight>().school;
    }

    private static long Key(Kingdom country, string name)
    {
        country.data.get(name, out long result, 0L);
        return result;
    }
    private static int Number(Kingdom country, string name)
    {
        country.data.get(name, out int result, 0);
        return result;
    }
    private City Seat(Kingdom country)
    {
        var id = Key(country, seat);
        if (id <= 0) return null;
        var city = World.world.cities.get(id);
        return city != null && city.isAlive() && city.kingdom == country ? city : null;
    }

    /// <summary>校验具体组织的届次。即使同属一个国家，学院权限也不能带进骑士团。</summary>
    internal SectRoleAsset Office(ActorExtend actor)
    {
        var country = actor?.Base?.kingdom;
        if (country?.data == null || Scholarship.RankIn(actor, path) < 0) return null;
        var roll = Roll(actor);
        if (roll.Nation <= 0 || roll.Nation != country.id || roll.Generation != Number(country, charter) || Seat(country) == null) return null;
        if (Key(country, head) == actor.Base.id) return Offices.Chair;
        return Scholarship.RankIn(actor, path) >= 2 && roll.Merit >= 2 ? Offices.Tutor : Offices.Member;
    }

    internal bool MayTeach(ActorExtend teacher, ActorExtend student) => teacher.Base.kingdom == student.Base.kingdom &&
        Office(teacher)?.HasPermission(SectPermissions.TeachSectCultibook) == true &&
        Office(student)?.HasPermission(SectPermissions.ReadBasicScripture) == true;

    private ActorExtend Candidate(Kingdom country, string key)
    {
        var id = Key(country, key);
        var actor = id > 0 ? World.world.units.get(id) : null;
        return actor?.kingdom == country && actor.isAlive() && actor.TryGetExtend(out var owner) &&
            Office(owner) != null ? owner : null;
    }

    /// <summary>最多每人每季一次。只检查两名职员和一个现有驻地，不遍历国民。</summary>
    internal void Visit(ActorExtend owner)
    {
        var actor = owner.Base;
        var country = actor.kingdom;
        if (country?.data == null || actor.city == null || actor.city.kingdom != country || actor.isBaby() || !actor.isAlive() ||
            ModClass.I.SubWorldManager.IsAway(actor)) return;
        int rank = Scholarship.RankIn(owner, path);
        if (rank < 0) return;
        var roll = Roll(owner);
        long quarter = Quarter;
        if (roll.Reviewed == quarter && roll.Nation == country.id && roll.Generation == Number(country, charter))
        {
            if (!Organizations.Registry.Current.Indexed(actor.id,path)) Import(actor.city,actor);
            return;
        }
        int generation = Number(country, charter);
        if (generation > 0 && Seat(country) == null)
        {
            country.data.set(seat, actor.city.id);
            country.data.set(reserve, 0);
        }
        var chief = Candidate(country, head);
        if (chief == null)
        {
            var next = Candidate(country, deputy);
            if (next == null && roll.Nation == country.id && roll.Generation == generation) next = owner;
            if (next == null)
            {
                if (rank < 2) return;
                next = owner;
                country.data.set(charter, ++generation);
                country.data.set(seat, actor.city.id);
                country.data.set(reserve, 0);
                country.data.set(focus, Scholarship.SourcesIncludingObjects(owner, false)
                    .FirstOrDefault(p => Scholarship.PathOf(p) == path)?.Title ?? "");
            }
            country.data.set(head, next.Base.id);
            country.data.set(deputy, 0L);
        }

        if (roll.Nation != country.id || roll.Generation != generation)
            roll = new Fellowship { Nation = country.id, Generation = generation };
        roll.Reviewed = quarter;
        Roll(owner) = roll;
        if (Seat(country) == actor.city) Register(actor.city, generation);
        if (actor.current_tile?.zone?.city == actor.city)
            Council(owner, quarter);

        Import(actor.city,actor);
        if (actor.id != Key(country, head))
        {
            var rival = Candidate(country, deputy);
            if (rival == null || roll.Merit + rank > Roll(rival).Merit + Scholarship.RankIn(rival, path))
                country.data.set(deputy, actor.id);
        }
    }

    /// <summary>真实授课、入藏和任务产生贡献。调动国家后不能动用原驻地公产。</summary>
    internal void Contribute(ActorExtend owner, int amount)
    {
        if (amount <= 0 || Office(owner) == null || ModClass.I.SubWorldManager.IsAway(owner.Base) || owner.Base.city?.kingdom != owner.Base.kingdom) return;
        ref var roll = ref Roll(owner);
        roll.Merit = Math.Min(10000, roll.Merit + amount);
        var country = owner.Base.kingdom;
        City local = owner.Base.city;
        if (Seat(country) == local)
            country.data.set(reserve, Math.Min(1000, Number(country, reserve) + amount));
        else if (owner.Base.current_tile?.zone?.city == local && roll.Merit >= 2 &&
                 Scholarship.RankIn(owner, path) >= 2)
            Found(owner, local, amount);
        else return;
        long quarter = Quarter;
        local.data.set(standing, Math.Min(1000, Support(local, quarter) + amount));
        local.data.set(review, quarter);
        Import(local,owner.Base);
    }

    /// <summary>用已有驻地和首席选出实际授课人，避免在城市月结再次扫描全体。</summary>
    internal Actor Instructor(City city)
    {
        var country = city.kingdom;
        if (country?.data == null) return null;
        var teacher = Seat(country) == city ? Candidate(country, head)?.Base : Principal(city)?.Base;
        return teacher?.current_tile?.zone?.city == city && !teacher.isBaby() &&
            !teacher.has_attack_target && !ModClass.I.SubWorldManager.IsAway(teacher) ? teacher : null;
    }

    /// <summary>参与本地公共工程的高阶成员可借用驻地储备。只补给已验明发生改变的工程。</summary>
    internal void Supply(ActorExtend owner)
    {
        var actor = owner.Base;
        if (Scholarship.RankIn(owner, path) < 6 || Office(owner) == null ||
            actor.current_tile?.zone?.city != actor.city || actor.getMana() >= actor.getMaxMana() ||
            ModClass.I.SubWorldManager.IsAway(actor) || !Spend(actor.city)) return;
        actor.restoreMana(Math.Max(1, actor.getMaxMana() / 20));
    }

    internal string Discipline => path;

    /// <summary>一份教学资源只由一堂课消费。</summary>
    internal bool Spend(City city)
    {
        var country = city?.kingdom;
        if (country?.data == null) return false;
        if (Seat(country) != city)
        {
            int stores = Local(city, reserve);
            if (stores <= 0 || Principal(city) == null) return false;
            city.data.set(reserve, stores - 1);
            return true;
        }
        int stock = Number(country, reserve);
        if (stock <= 0) return false;
        country.data.set(reserve, stock - 1);
        return true;
    }

    /// <summary>实际操练或冥想时消耗一份教学储备。本地已有藏书才会提供额外课程。</summary>
    internal void Lesson(ActorExtend owner)
    {
        var actor = owner.Base;
        var country = actor.kingdom;
        if (Office(owner) == null || actor.city?.kingdom != country || actor.current_tile?.zone?.city != actor.city ||
            ModClass.I.SubWorldManager.IsAway(actor)) return;
        if (!Spend(actor.city)) return;
        Scholarship.Credit(owner, path, 1);
        if (!Cultiway.Const.GeneralSettings.EnableCultibookSystems) return;
        foreach (long id in actor.city.getBooks().Take(8))
        {
            var book = World.world.books.get(id);
            if (book?.data == null || !(actor.hasTag("can_read_any_book") ||
                actor.hasLanguage() && actor.language.id == book.data.language_id)) continue;
            foreach (var page in Editions.Remaining(owner, book))
                if (Scholarship.PathOf(page) == path && Scholarship.Receive(owner, page, null, Knowledge.Lesson.Reading)) return;
        }
    }

    /// <summary>王国只在实际驻地且有可用教习和公产时支持当地兵役。</summary>
    internal bool Supports(Actor actor)
    {
        var country = actor.kingdom;
        if (country?.data == null || actor.city?.kingdom != country || ModClass.I.SubWorldManager.IsAway(actor)) return false;
        return actor.city == Seat(country) ? Number(country, reserve) > 0 && Candidate(country, head) != null :
            Local(actor.city, reserve) > 0 && Principal(actor.city) != null;
    }

    internal static void Vocation(ActorExtend owner, ICollection<CultisysDisplayLine> lines)
    {
        if (!owner.TryGetComponent(out Knight knight) || knight.confidence < 1 ||
            !KnightCombat.KnightTechniqueCatalog.TryGet(knight.signature, out var art)) return;
        foreach (var use in owner.E.GetRelations<MagicSpellKnowledgeRelation>())
        {
            if (use.SkillContainer.IsNull || use.Effective == 0) continue;
            lines.Add(new CultisysDisplayLine("Cultiway.Society.Vocation",
                string.Format("Cultiway.Society.VocationName".Localize(), Scholarship.SpellPage(use.SkillContainer).Title,
                    art.Style.ResolveName())));
            break;
        }
    }

    internal void Describe(ActorExtend owner, ICollection<CultisysDisplayLine> lines)
    {
        if (Office(owner) is not { } role) return;
        if (owner.Base.city is { } local && Principal(local) is { } chief)
            lines.Add(new CultisysDisplayLine("Cultiway.Society.Branch",
                $"{local.name} · {chief.Base.getName()} · {Support(local, Quarter)}"));
        var country = owner.Base.kingdom;
        country.data.get(focus, out string branch, "");
        lines.Add(new CultisysDisplayLine(label, $"{Seat(country).name} · {("Cultiway.Society.Role" + role.authority).Localize()} · {Roll(owner).Merit}"));
        if (!string.IsNullOrEmpty(branch)) lines.Add(new CultisysDisplayLine("Cultiway.Society.Focus", branch));
    }
}
