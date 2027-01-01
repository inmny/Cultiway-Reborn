using Cultiway.Content.Organizations;

namespace Cultiway.Content.ExternalPotions;

internal sealed partial class PotionLedger
{
    /// <summary>同会护道由本人明确献材。只展示对方仍缺的异途径余件，不替捐赠者处置本途径和配对神权。</summary>
    /// <param name="society">双方当前共用的原始名册。</param>
    /// <param name="giver">准备拿出个人余件的成员。</param>
    /// <param name="recipient">已消化完毕、准备登神或融合的主持者。</param>
    internal PotionItem Support(PotionSociety society, Actor giver, Actor recipient)
    {
        if (!Cultiway.Const.GeneralSettings.EnableSkillSystems || this != PotionWorld.Book || society?.Group is not { } group || recipient?.id != group.Chief ||
            giver == null || giver != Registry.Person(giver.id) || recipient != Registry.Person(recipient.id) ||
            SocietyOf(giver.id) != society || SocietyOf(recipient.id) != society ||
            !Registry.Present(giver, group.Home) || !Registry.Present(recipient, group.Home) ||
            !PotionCongregation.CanMeet(giver, recipient) || !Packs.TryGetValue(giver.id, out var bag)) return null;
        var owner = People[giver.id];
        var candidate = People[recipient.id];
        if (candidate.Rank > 1 || candidate.Active || candidate.Pillar || candidate.Digestion < 100) return null;
        var path = candidate.Divine ? candidate.Partner : candidate.Path;
        if (owner.Retains(Key(path, 0))) return null;
        for (int rank = 0; rank <= 1; rank++)
        {
            int need = rank == 0 || candidate.Divine ? 1 : 2;
            if (Available(recipient.id, recipient.city?.id ?? 0, path, rank) >= need) continue;
            int key = Key(path, rank);
            var item = bag.Find(x => x.Key == key && x.Origin == 0 && !x.Keep && !x.Pending && !x.Bottled);
            if (item != null) return item;
        }
        return null;
    }

    /// <summary>确认时仍须是同一会、同一主持、同一原件。收件不自动开仪式，也不代签余下的材料。</summary>
    internal bool Sponsor(PotionSociety society, Actor giver, Actor recipient, PotionItem shown)
    {
        if (shown == null || Support(society, giver, recipient) != shown) return false;
        var before = PotionTitle.Read(recipient.id, People[recipient.id]);
        Remove(Packs, giver.id, shown);
        Bag(Packs, recipient.id).Add(shown);
        society.Report(giver.id, "SponsorRite", shown, recipient.id);
        PotionTitle.Announce(recipient, before);
        return true;
    }
}
