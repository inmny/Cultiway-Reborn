using Cultiway.Content.ExternalPotions;
using Cultiway.UI;
using Cultiway.UI.Prefab;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.Content.UI;

public sealed partial class PotionPage
{
    /// <summary>组织页使用单独的操作区，隐藏个人调制按钮。</summary>
    private GameObject societyActions, societyGoods;
    /// <summary>入会、自立、交换以及查看公仓。</summary>
    private Button join, found, trade;
    /// <summary>点击时重新核对展示的组织和实物。</summary>
    private PotionSociety displayedSociety, invitation;
    private PotionItem offered, blessing;
    /// <summary>只交换画面列出的两件余货。</summary>
    private (long Peer, PotionItem Pay, PotionItem Take) exchange;

    /// <summary>创建组织操作，使用现有的人物页尺寸。</summary>
    private void SetupSociety(Transform root)
    {
        var m = UiTheme.Current.Metrics;
        societyActions = UiLayout.Create(root, "SocietyActions", true, 240, m.ControlMedium, m.SpacingMd);
        societyGoods = UiLayout.Create(root, "SocietyGoods", true, 240, m.ControlMedium, m.SpacingMd);
        join = UiElements.CreateButton(societyActions.transform, "Join", "", 116, m.ControlMedium, JoinSociety);
        found = UiElements.CreateButton(societyActions.transform, "Found", "", 116, m.ControlMedium, FoundSociety);
        trade = UiElements.CreateButton(societyGoods.transform, "Trade", "", 100, m.ControlMedium, Exchange);
        UiElements.CreateButton(societyGoods.transform, "Directory", T("Directory"), 132, m.ControlMedium, OpenDirectory);
    }

    /// <summary>刷新中切换人物、离场或组织解散均不得操作旧组织。</summary>
    private bool CanAct => Bound && tab == 4 && Cultiway.Const.GeneralSettings.EnableSkillSystems &&
        PotionWorld.Present(actor) && actor.isSapient() && !actor.isBaby() &&
        PotionWorld.Book.SocietyOf(identity) == displayedSociety;

    private void FoundSociety()
    {
        if (CanAct && found.interactable) PotionCongregation.Found(actor);
        Refresh();
    }

    private void JoinSociety()
    {
        if (CanAct && invitation != null && invitation == PotionCongregation.Nearby(actor, PotionWorld.Get(actor)))
        {
            var book = PotionWorld.Book;
            if (displayedSociety?.Church == false && invitation.Church) book.Depart(identity);
            book.Join(identity, invitation);
        }
        Refresh();
    }

    private void Exchange()
    {
        if (CanAct && displayedSociety != null)
        {
            var book = PotionWorld.Book;
            if (!displayedSociety.Church) book.Barter(identity, exchange);
            else if (displayedSociety.Leader == identity) book.GrantChurch(identity, blessing);
            else book.Redeem(identity, offered);
        }
        Refresh();
    }

    private string ItemName(PotionItem item) => T(((Pathway)(item.Key / 10)).ToString() + item.Key % 10 + ".Name") +
        T(item.Bottled ? "Bottle" : "Material");

    /// <summary>保留本人相关的操作与报价，完整名册和公仓由非凡组织窗口显示。</summary>
    private void ShowSociety(Drinker p)
    {
        var book = PotionWorld.Book;
        var s = displayedSociety = book.SocietyOf(identity);
        invitation = s?.Church != true && p?.Wild != true ? PotionCongregation.Nearby(actor, p) : null;
        if (s != null && invitation?.Church != true) invitation = null;
        offered = blessing = null;
        exchange = default;
        bool leader = s?.Leader == identity;
        bool church = s?.Church == true;
        bool can = CanAct && p?.Wild != true;
        join.interactable = can && invitation != null;
        found.interactable = can && (!leader || !church && p?.Divine == true) && p?.Rank <= 2;
        trade.interactable = false;
        trade.gameObject.SetActive(s != null);
        if (societyActions.activeSelf)
        {
            UiElements.SetButtonLabel(join, T(invitation?.Church == true ? s != null ? "DisbandJoin" : "JoinChurch" : "JoinCircle"));
            UiElements.SetButtonLabel(found, T(p?.Divine == true ? "FoundChurch" : s != null && !leader ? "Separate" : "FoundCircle"));
        }
        if (s != null) UiElements.SetButtonLabel(trade, T(!church ? "Barter" : leader ? "BlessChurch" : "Redeem"));
        string text = p == null ? "" : string.Format(T("Pressure"), book.Instability(identity, p) * 100,
            T(p.FrenzyUntil > PotionWorld.TimeOf(actor) ? "Frenzy" : "Calm")) + "\n";
        if (s == null)
        {
            summary.text = text + T(p?.Wild == true ? "WildSociety" : "SocietyHint").Replace("\\n", "\n");
            return;
        }
        text += (s.FounderName ?? "#" + s.Founder) + " · " + T(church ? "Church" : "Circle") +
            "  " + T("Role." + s.Role(identity)) + "\n" + string.Format(T("Members"), s.Members.Count, s.Trades);
        text += "\n" + T("Role." + s.Role(s.Leader)) + " · " + (World.world.units.get(s.Leader)?.getName() ?? "#" + s.Leader);
        if (!church)
        {
            exchange = book.Match(identity);
            trade.interactable = can && exchange.Peer > 0;
            summary.text = text + "\n" + T("BarterHint").Replace("\\n", "\n") + "\n" +
                (exchange.Peer == 0 ? T("NoMatch") : string.Format(T("Match"), ItemName(exchange.Pay), ItemName(exchange.Take)));
            return;
        }
        text += "\n" + string.Format(T("Anchors"), s.Anchors, s.Members[identity], s.Vault.Count);
        if (leader)
        {
            blessing = book.Held(identity, p.Path, 1, false);
            trade.interactable = can && blessing != null;
            text += "\n" + T("BlessHint") + (blessing != null ? " #" + blessing.Serial : "");
        }
        else
        {
            offered = book.Offer(identity);
            int price = offered == null ? 0 : PotionSociety.Price(offered);
            trade.interactable = can && offered != null && s.Members[identity] >= price;
            text += "\n" + (offered == null ? T("RedeemHint") : string.Format(T("Offer"), ItemName(offered), price));
        }
        summary.text = text;
    }
}
