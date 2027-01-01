using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Organizations;

namespace Cultiway.Content.ExternalPotions;

/// <summary>每个密会和教会只签一份组织章程。原件、贡献和仪式一直由原来的实物账结算。</summary>
internal sealed partial class PotionSociety
{
    /// <summary>组织总册的永久编号，与首领和宿主编号无关。</summary>
    public long Organization;

    /// <summary>抵挡另一份存档中相同编号的名册。</summary>
    internal Association Group => Registry.Current.Get(Organization) is { Living: true } g && g.Register == this ? g : null;
    /// <summary>创会时定下的全名。直接建立的教会没有前身。</summary>
    public string CircleName;
    /// <summary>改制沿用会号，直接建立的教会保留原本的称呼。</summary>
    internal string Title => string.IsNullOrWhiteSpace(CircleName)
        ? (FounderName ?? "#" + Founder) + " · " + PotionNames.Text(null, Church ? "Church" : "Circle")
        : Church ? CircleNames.Stem(CircleName) + PotionNames.Text(null, "Church") : CircleName;
    /// <summary>只有教会立同门止戈之誓。密会成员可以交换，教会信徒可以按贡献请领。</summary>
    internal Charter Rules => new()
    {
        Entry = Church ? Entry.Open : Entry.Sponsor, Exclusive = "extraordinary", Restricted = true,
        Sworn = Church, Goals = Church ? Purpose.Guard : Purpose.Trade,
        Members = Right.Read | (Church ? Right.Spend : Right.Sign)
    };

    /// <inheritdoc/>
    long IRegister.Head => Leader;
    /// <inheritdoc/>
    IReadOnlyDictionary<long, int> IRegister.Credits => Members;
    /// <inheritdoc/>
    bool IRegister.Admit(Actor actor) => PotionWorld.Book.Join(actor.id, this);
    /// <inheritdoc/>
    bool IRegister.Resign(Actor actor)
    {
        if (!PotionWorld.Present(actor) || Church && actor.id == Leader || PotionWorld.Book.SocietyOf(actor.id) != this)
            return false;
        PotionWorld.Book.Depart(actor.id);
        return true;
    }

    /// <summary>创立、旧名册首次登记及正常重读走同一路径。</summary>
    internal void Register(bool restoring)
    {
        if (!Church && string.IsNullOrWhiteSpace(CircleName))
        {
            var people = PotionWorld.Book.People;
            var founder = people.TryGetValue(Founder, out var original) ? original : people[Leader];
            CircleName = CircleNames.Generate(this, founder.Path);
        }
        Organization = Registry.Current.BindRoll(Organization, this, Title, Rules, Founder, HomeCity, Founded, restoring).Id;
    }

    /// <summary>两份世界资料都恢复完毕才建立联系，按原编号顺序登记尚无组织编号的旧名册。</summary>
    internal static void Restore()
    {
        foreach (var s in PotionWorld.Book.Societies.Values.OrderBy(s => s.Leader)) s.Register(true);
        Registry.Current.EndUnclaimed();
    }

    /// <summary>两人各自履约。同会双方只在沿革留一笔，跨会时各自登记。</summary>
    internal static void Contest(long first, long second, string action)
    {
        var book = PotionWorld.Book;
        Witness(first, action, second);
        Witness(second, action, first, book.SocietyOf(first) != book.SocietyOf(second));
    }

    /// <summary>成员在其他组织签署的约定，也可使用已经交割的凭据。</summary>
    internal static void RegisterActs() => Registry.Recognize("Contest", "StandDown", "Consecrate", "Fulfill",
        "Ascension", "Confluence", "Endow", "Contribute", "Redeem", "Barter", "SponsorRite", "ClaimRelic");

    /// <summary>一笔交易只报告实际取得的物品。大量日常交存不挤走神位沿革。</summary>
    internal void Report(long actor, string action, PotionItem item, long other = 0)
    {
        string key = PotionArts.FromCode(item.Key).Key;
        Registry.Observe(actor, action, key, other, space: 0);
        if (action is "Endow" or "SponsorRite" || action == "Redeem" && item.Key % 10 == 1)
            Registry.Current.Record(Group, actor, ProceedingText.Term(action) + " · " +
                PotionNames.Text(null, key + ".Name") + " #" + item.Serial);
    }

    /// <summary>只通知已经发生的转折。仪式进度、争夺对象由人物原账读取，重读不补播。</summary>
    internal static void Witness(long id, string action, long other = 0, bool record = true)
    {
        var book = PotionWorld.Book;
        if (!book.People.TryGetValue(id, out var p)) return;
        var actor = Registry.Person(id);
        var s = book.SocietyOf(id);
        long space = actor == null ? 0 : Registry.Where(actor);
        if (actor != null && (space == 0 || other == 0 || Registry.Person(other) is { } peer && Registry.Where(peer) == space))
            Registry.Observe(id, action, p.Path.ToString(), other, space: space);
        if (!record || s?.Group is not { } g) return;
        var rival = other == 0 ? "" : " · " + (Registry.Person(other)?.getName() ?? "#" + other);
        string who = actor?.getName() ?? "#" + id;
        Registry.Current.Record(g, id, who + " · " + ProceedingText.Term(action) + rival);
    }

    /// <summary>离会带走个人仪式，未完成的功绩不归下一任主持。</summary>
    internal void ReportExit(long id)
    {
        if (PotionWorld.Book.People.TryGetValue(id, out var p) && p.Active)
            Registry.Current.Record(Group, id, ProceedingText.Term("OathEnded") + " · " + p.DisplayProgress + "/" + p.Goal);
    }
}
