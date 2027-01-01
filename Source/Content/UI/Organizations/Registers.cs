using System.Linq;
using Cultiway.Content.ExternalPotions;
using Cultiway.Content.Organizations;
using Cultiway.UI;
using static Cultiway.Content.Organizations.Registry;

namespace Cultiway.Content.UI.Organizations;

public sealed partial class WindowAssociations
{
    /// <summary>沿用同一册页的标题、名册、驻地、财产和沿革。领域只给有不同职责的页签换题。</summary>
    private static string ChapterName(int index) => Current.Get(selected)?.Register is PotionSociety
        ? T(index switch { 5 => "Rite", 6 => "Succession", 7 => "Contest", 8 => "Support", _ => Pages[index] })
        : T(Pages[index]);

    /// <summary>从人物进入时以本人为主，从城镇进入时以主持为主。查看名册沿用原有的搜索与分页。</summary>
    private void ReadRoll(Association group, PotionSociety society)
    {
        var book = PotionWorld.Book;
        long subject = society.Members.ContainsKey(person) ? person : group.Chief;
        var chief = Person(group.Chief);
        var owner = Person(subject);
        book.People.TryGetValue(subject, out var member);
        var head = book.People[group.Chief];
        long candidate = member is { Rank: <= 1 } ? subject : group.Chief;
        var seeker = book.People[candidate];
        string Word(string key) => PotionNames.Text(null, key);
        string role = Word("Role." + society.Role(group.Chief));
        string siteName = group.Home.Name;
        detail.text = Word(society.Church ? "Church" : "Circle") + " · " + Word(head.Path.ToString());
        hint.text = note ?? group.Home.Last ?? group.Name;
        Key(0, T("DirectoryRoll"), () => WindowPotionSocieties.Open(subject));
        if (chief != null) Key(1, T("LeaderPage"), () =>
        {
            if (society.Group == group && group.Chief == chief.id && Person(group.Chief) == chief)
                WindowNewCreatureInfo.ShowChapter(chief, nameof(PotionPage));
        });
        Key(3, T("History"), () => Select(9));
        void Row(int i, string key, object text) => Line(i, T(key), text);
        switch (chapter)
        {
            case 0:
                Line(0, role, Name(group.Chief));
                Row(1, "Members", society.Members.Count);
                Row(2, "Sites", siteName);
                Row(3, "Exchanges", society.Trades);
                Row(4, "Faith", society.Anchors);
                Row(5, "Treasury", society.Vault.Count);
                Key(2, T("Rite"), () => Select(5));
                break;
            case 1:
                Row(0, "MemberName", Name(subject));
                Row(1, "Office", Word("Role." + society.Role(subject)));
                Row(2, "Contribution", society.Members[subject]);
                Row(3, "Path", member == null ? "—" : Word(member.Path.ToString()));
                Row(4, "Status", Present(owner, group.Home) ? T("AtHome") : T("Absent"));
                Row(5, "Members", society.Members.Count);
                if (subject != group.Chief) Key(2, T("Support"), () => Select(8));
                break;
            case 2:
                Row(0, "Rules", detail.text);
                Row(1, "Admission", T(society.Church ? "Citizen" : "Initiate"));
                Row(2, "Capacity", society.Church ? "—" : "32");
                Row(3, "Stewardship", T(society.Church ? "ChurchVault" : "Personal"));
                Row(4, "Peace", T(group.Rule.Sworn ? "Protected" : "Contend"));
                Row(5, "Succession", T(society.Church ? "ByDeity" : "ByRank"));
                break;
            case 3:
                Row(0, "Sites", siteName);
                Line(1, role, Name(group.Home.Governor));
                Row(2, "Status", Present(chief, group.Home) ? T("AtHome") : T("Absent"));
                Row(3, "Founded", group.Founded);
                Row(4, "Founder", society.FounderName);
                Row(5, "RegisterNumber", group.Id);
                break;
            case 4:
                Row(0, "Stewardship", T(society.Church ? "ChurchVault" : "Personal"));
                Row(1, "Treasury", society.Vault.Count);
                Row(2, "Endowed", society.Vault.Count(x => x.Key % 10 == 1));
                Row(3, "Contribution", society.Members[subject]);
                Row(4, "MemberName", Name(subject));
                Row(5, "Exchanges", society.Trades);
                break;
            case 5:
                Row(0, "Aspirant", Name(candidate));
                Row(1, "Path", Word(seeker.Path.ToString()));
                Row(2, "Office", PotionTitle.Read(candidate, seeker).Name(true));
                Row(3, "Requirement", Word(seeker.Path + (seeker.Pillar ? ".Pillar" : ".Rite")));
                Row(4, "Progress", seeker.Divine ? T("Ascended") : seeker.Active ?
                    seeker.DisplayProgress + "/" + seeker.Goal : T("AwaitOfferings"));
                Row(5, "Pledged", seeker.Pledged.Count);
                break;
            case 6:
                Row(0, "Founder", society.FounderName);
                Line(1, role, Name(group.Chief));
                Row(2, "Succession", T(society.Church ? "ByDeity" : "ByRank"));
                Row(3, "Successions", group.Successions);
                Row(4, "Reforms", group.Reforms);
                Row(5, "Faith", society.Anchors);
                break;
            case 7:
                long rival = PotionRivalry.Opponent(candidate);
                Row(0, "Aspirant", Name(candidate));
                Row(1, "Office", PotionTitle.Read(candidate, seeker).Name(true));
                Row(2, "Opponent", rival == 0 ? "—" : Name(rival));
                Row(3, "Peace", T(group.Rule.Sworn ? "Protected" : "Contend"));
                Row(4, "NeedSeal", book.Needed(candidate, seeker, 0));
                Row(5, "NeedFirst", book.Needed(candidate, seeker, 1));
                break;
            case 8:
                var offer = book.Support(society, owner, chief);
                offerPress.Bind((society, owner, chief, offer));
                Row(0, "Benefactor", subject == group.Chief ? T("FromMember") : Name(subject));
                Line(1, role, Name(group.Chief));
                Row(2, "Sites", siteName);
                Row(3, "NeedSeal", book.Needed(group.Chief, head, 0));
                Row(4, "NeedFirst", book.Needed(group.Chief, head, 1));
                Row(5, "Offering", offer == null ? "—" :
                    Word(((Pathway)(offer.Key / 10)).ToString() + offer.Key % 10 + ".Name") + " #" + offer.Serial);
                if (offer != null)
                    Key(2, T("GiveOne"), () => note = T(book.Sponsor(society, owner, chief, offer) ? "Given" : "OfferChanged"));
                else hint.text = note ?? T("SupportHint");
                break;
        }
    }
}
