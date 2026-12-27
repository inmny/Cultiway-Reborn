using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Knowledge;
using Cultiway.Core;
using Cultiway.Core.Knowledge;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Organizations;

internal sealed partial class Registry
{
    /// <summary>旧公学仍由原来的储备入口开课。独立驻地只登记有实际出勤和预算的导师。</summary>
    internal IEnumerable<(Society Discipline,Actor Tutor,int Slots,long Sponsor)> Courses(City town)
    {
        foreach(var g in Local(town.id))
        {
            if(g.Legacy!=null || g.Sect>=0 || !g.Living || (g.Rule.Goals&Purpose.Teach)==0 ||
                Society.For(g.Rule.Field) is not { } discipline) continue;
            foreach(var b in g.Sites)
            {
                if(b.Space!=0 || b.City!=town.id || b.Gold<1 || b.Work!=null) continue;
                var tutor=Person(b.Governor);
                if(!Present(tutor,b)||tutor.has_attack_target || !Allowed(g,b,tutor,Right.Teach))continue;
                yield return (discipline,tutor,Math.Min(b.Gold,b.Building>0?4:1),g.Id);
            }
        }
    }

    internal bool SchoolFee(long id,City town,Actor teacher)
    {
        var g=Get(id);
        var school=g?.Sites.Find(s=>s.Space==0 && s.City==town.id && s.Governor==teacher.id);
        if(school==null || school.Gold<=0 || !Allowed(g,school,teacher,Right.Teach)||!Present(teacher,school))return false;
        school.Gold--;
        school.Paid++;
        school.Lessons++;
        return true;
    }

    internal void Graduate(long id,City city,Actor teacher,Actor pupil)
    {
        var g=Get(id);
        var b=g?.Sites.Find(s=>s.City==city.id && s.Space==0);
        if(b==null || !Allowed(g,b,teacher,Right.Teach) || !Eligible(g.Rule,pupil) ||
            !Compatible(pupil,g.Rule) || g.Rule.State && g.Patron!=pupil.kingdom?.id || !Present(teacher,b))return;
        var m=Enroll(g,b,pupil,teacher.id);
        m.Courses=6;
        m.Qualification="启蒙结业";
        Log(g,null,pupil.getName()+" 结业");
    }

    /// <summary>只有正在资助这次研究的机构取得该次新作的授权。自由发表沿用魔网原规则。</summary>
    internal long Publisher(Actor author)
    {
        foreach(var g in Of(author))
            if(g.Rule.Restricted && g.Legacy==null && g.Sect<0 &&
                g.Sites.Any(b=>b.Work is { Kind:Purpose.Study } w && w.Executor==author.id && Present(author,b)))return g.Id;
        return 0;
    }

    internal bool Licensed(Actor reader,long group,string work,bool copy)
    {
        var g=Get(group);
        if(g?.Living!=true)return false;
        if(!copy && Contains(g,reader) && g.Awards?.Any(a=>a.Person==reader.id && !a.Revoked &&
            a.License==work && work!=null && g.At(a.Site) is { } site && Present(reader,site) &&
            (a.Until<=0 || Now(site)<a.Until))==true)return true;
        if(Contains(g,reader) && (g.Rule.Members&Right.Read)!=0)
            return !copy || g.Chief==reader.id || g.Sites.Any(s=>Present(reader,s)&&Allowed(g,s,reader,Right.Teach));
        if(copy)return false;
        return Relations(g).Any(d=>d.Alliance && d.From==g.Id && d.License==work && !d.Closed && d.Deadline>Now(g.At(d.Origin)) &&
            Contains(Get(d.To),reader));
    }

    /// <summary>登记现有书架上的教材。书籍挪走或焚毁后不能拿目录条目当作教材。</summary>
    internal bool Catalog(Association g,Lodge b,Actor curator,Book book)
    {
        if (!Allowed(g,b,curator,Right.Teach) || !Present(curator,b) || book?.data==null ||
            !Volume.Contents(book).Any() || b.Books.Contains(book.id) || b.Books.Count>=48 ||
            !Shelved(g,b,book.id))return false;
        b.Books.Add(book.id);
        Observe(curator.id,"Write",book.id.ToString());
        b.Focus=book.data.name;
        Log(g,null,"列入教材 · "+b.Focus);
        return true;
    }

    internal static bool Shelved(Association g,Lodge b,long book)=>b.Space==0 &&
        (Town(b.City)?.getBooks().Contains(book)==true || g.Sect>=0 &&
            WorldboxGame.I.Sects.get(g.Sect)?.Scriptures.BookIds.Contains(book)==true);
}
