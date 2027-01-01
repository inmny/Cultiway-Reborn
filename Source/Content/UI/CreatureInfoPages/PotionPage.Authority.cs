using System.Collections.Generic;
using Cultiway.Content.ExternalPotions;
using Cultiway.Core;
using Cultiway.UI;
using Cultiway.UI.Prefab;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.Content.UI;

public sealed partial class PotionPage
{
    /// <summary>权柄页只允许本人选择容纳和确认这一笔交换。</summary>
    private GameObject authorityActions;
    private Button attune, swap, nextTrade;
    private (long peer, PotionItem give, PotionItem receive) authorityTrade;

    /// <summary>复用个人页的按钮尺寸，切换页面时整体隐藏。</summary>
    private void SetupAuthority(Transform root)
    {
        var m = UiTheme.Current.Metrics;
        authorityActions = UiLayout.Create(root, "AuthorityActions", true, 240, m.ControlMedium, m.SpacingMd);
        attune = UiElements.CreateButton(authorityActions.transform, "Attune", "", 86, m.ControlMedium, BeginAttuning);
        swap = UiElements.CreateButton(authorityActions.transform, "Swap", T("AuthorityTrade"), 80, m.ControlMedium, SwapAuthority);
        nextTrade = UiElements.CreateButton(authorityActions.transform, "Next", T("NextTrade"), 62, m.ControlMedium,
            () => { offset++; Refresh(); });
    }

    private bool AuthorityReady => Bound && tab == 5 && Cultiway.Const.GeneralSettings.EnableSkillSystems &&
        PotionWorld.Present(actor) && !actor.isBaby() && !actor.hasStatus("sleeping") && !actor.hasStatus("stunned") &&
        PotionWorld.Get(actor) is { } p && p.FrenzyUntil <= PotionWorld.TimeOf(actor);

    /// <summary>选择后由世界轮询推进，页面本身不改变进度。</summary>
    private void BeginAttuning()
    {
        if (AuthorityReady) PotionWorld.Book.Attune(identity, PotionWorld.Today(actor, PotionWorld.Get(actor)));
        Refresh();
    }

    /// <summary>点击时复查交易双方和原件，重算双方称号。</summary>
    private void SwapAuthority()
    {
        var (id, give, receive) = authorityTrade;
        var peer = id > 0 ? World.world.units.get(id) : null;
        if (AuthorityReady) PotionCongregation.Exchange(actor, peer, give, receive);
        Refresh();
    }

    /// <summary>展示真实进度、风险和当前能够完成的报价，不把借用的能力显示为真神位阶。</summary>
    private void ShowAuthority(Drinker p)
    {
        var book = PotionWorld.Book;
        authorityTrade = default;
        swap.interactable = nextTrade.interactable = false;
        attune.interactable = AuthorityReady && book.CanAttune(identity, p);
        UiElements.SetButtonLabel(attune, p?.BoundAuthority == true ? T("Attuned") :
            p?.Attuning == true ? string.Format(T("Attuning"), p.AuthorityProgress) : T("Attune"));
        if (p == null) { summary.text = T("NoAuthority") + "\n" + T("SeizeRule"); return; }
        string skill = p.Path + "0";
        string state = p.BoundAuthority ? T("Attuned") : p.Attuning ? string.Format(T("Attuning"), p.AuthorityProgress) :
            book.CanAttune(identity, p) ? T("Holding") : T("NoAuthority");
        string text = T(skill) + " · " + state + "\n" + T(skill + ".Help") +
            "\n" + string.Format(T("AuthorityRisk"), book.Instability(identity, p) * 100, PotionAbilities.Cost(p, 0));
        if (!p.Divine) text += "\n" + T("AttuneRule") + "\n" + T("PartialRule");
        text += "\n" + T("RetainRule");
        var path = p.Divine ? p.Partner : p.Path;
        foreach (var pair in book.Stores)
        {
            if (book.Stock(pair.Key, path, 0) == 0) continue;
            var city = World.world.cities.get(pair.Key);
            text += "\n" + string.Format(T("Treasury"), city?.data?.name ?? "#" + pair.Key, T(path + "0"),
                T(actor.kingdom != null && actor.kingdom == city?.kingdom ? "Domestic" : "Foreign"));
            break;
        }
        var held = new List<string>();
        bool extra = false;
        if (book.Packs.TryGetValue(identity, out var bag))
            foreach (var item in bag)
                if (item.Key % 10 == 0)
                {
                    held.Add(T((Pathway)(item.Key / 10) + "0"));
                    if (!p.Retains(item.Key)) extra = true;
                }
        if (held.Count != 0) text += "\n" + string.Format(T("AuthorityStock"), string.Join("、", held));
        int count = 0;
        if (extra && !p.Wild && AuthorityReady)
            foreach (long id in book.Packs.Keys)
            {
                var offer = book.AuthorityOffer(identity, id);
                if (offer.give == null || !PotionCongregation.CanMeet(actor, World.world.units.get(id))) continue;
                if (count == 0 || count == offset) authorityTrade = (id, offer.give, offer.receive);
                count++;
            }
        if (offset >= count) offset = 0;
        nextTrade.interactable = count > 1;
        swap.interactable = count > 0;
        if (count > 0)
        {
            var (id, give, receive) = authorityTrade;
            string key = ((Pathway)(receive.Key / 10)).ToString() + receive.Key % 10;
            string price = receive.Key % 10 == 0 ? T(key) : T(key + ".Name") + T(receive.Bottled ? "Bottle" : "Material");
            text += "\n" + string.Format(T("TradeDetail"), T((Pathway)(give.Key / 10) + "0"),
                World.world.units.get(id).getName(), price);
        }
        else text += "\n" + T(extra && !p.Wild ? "NoTrade" : "SeizeRule");
        summary.text = text;
    }
}
