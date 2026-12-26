using Cultiway.Content.ExternalPotions;
using Cultiway.UI;
using Cultiway.UI.Prefab;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.Content.UI;

/// <summary>人物页直接查看灵性、消化、已得能力和下一瓶魔药的真实余量。</summary>
public sealed class PotionPage : MonoBehaviour, IWorldBoundCreatureInfoPage
{
    private Actor actor;
    private long identity;
    private Text summary;
    private Button choose, grant;
    private Pathway selected;
    private int shownRank;
    private float refreshAt;

    private static string T(string key) => LocalizedTextManager.getText("Cultiway.Potion." + key);

    /// <summary>仅创建一次控件，切换人物时刷新绑定。</summary>
    public static void Setup(CreatureInfoPage page)
    {
        var view = page.gameObject.AddComponent<PotionPage>();
        var root = UiLayout.Create(page.transform, "Potions", false, 240, 200, UiTheme.Current.Metrics.SpacingMd);
        view.summary = UiElements.CreateText(root.transform, "Summary", "", 240, 112, 8, TextAnchor.UpperLeft);
        view.choose = UiElements.CreateIconTextButton(root.transform, "Path", UiIcons.Info, "", 185,
            UiTheme.Current.Metrics.ControlMedium, view.Cycle);
        view.grant = UiElements.CreateIconTextButton(root.transform, "Grant", UiIcons.Info, "", 185,
            UiTheme.Current.Metrics.ControlMedium, view.Give);
    }

    /// <summary>同一人的刷新保留未确认的选择。</summary>
    public static void Show(CreatureInfoPage page, Actor actor)
    {
        var view = page.GetComponent<PotionPage>();
        if (view.identity != actor.id) view.selected = Pathway.Life;
        view.actor = actor;
        view.identity = actor.id;
        view.Refresh();
    }

    private bool Bound => actor?.data != null && !actor.isRekt() && actor.id == identity;

    private void Update()
    {
        if (actor != null && Time.unscaledTime >= refreshAt) Refresh();
    }

    private void Cycle()
    {
        if (Bound && !PotionWorld.Has(actor)) selected = (Pathway)(((int)selected + 1) % 6);
        Refresh();
    }

    /// <summary>同时展示本人背包和本城仓库能够支付的总量。</summary>
    private string Supply(PotionSupply item) => string.Format(T("Supply"),
        AssetManager.resources.get(item.Resource).getTranslatedName(), item.Available(actor), item.Count);

    private void Give()
    {
        if (Bound) PotionWorld.Drink(actor, selected, shownRank, gift: true);
        Refresh();
    }

    private void Refresh()
    {
        refreshAt = Time.unscaledTime + 0.6f;
        if (!Bound) { ClearWorldBinding(); return; }
        var p = PotionWorld.Get(actor);
        if (p != null) selected = p.Path;
        shownRank = (p?.Rank ?? 10) - 1;
        string block = PotionWorld.Block(actor, selected, shownRank);
        string path = T(selected.ToString());
        choose.interactable = p == null;
        UiElements.SetButtonLabel(choose, path + "  " + T(p == null ? "Choose" : "Fixed"));
        grant.interactable = block == null;
        string drug = shownRank < PotionLedger.Last ? "" : T(selected.ToString() + shownRank + ".Name");
        UiElements.SetButtonLabel(grant, shownRank < PotionLedger.Last ? T("Limit") :
            string.Format(T("Grant"), shownRank, drug));
        string text = p == null ? T("Start") : string.Format(T("State"), p.Rank,
            T(selected.ToString() + p.Rank + ".Name"), p.Digestion, (int)p.Balance(PotionWorld.Now), p.Capacity);
        if (p == null) text += "\n" + T(selected + "9") + "  " + T(selected + "9.Help");
        else for (int rank = p.Rank; rank <= 9; rank++)
        {
            string key = selected.ToString() + rank;
            text += "\n" + T(key) + " · " + PotionAbilities.Cost(p, rank) + "  " + T(key + ".Help");
        }
        if (drug.Length > 0)
        {
            var (first, second) = PotionFormula.For(actor, selected, shownRank);
            int stock = PotionWorld.Book.Stock(actor.city?.id ?? 0, selected, shownRank);
            text += "\n" + string.Format(T("Stock"), drug, stock);
            if (stock == 0) text += "\n" + T(selected + ".Source");
            text += "\n" + Supply(first) + "  " + Supply(second) + "  " +
                    T(PotionFormula.HasWater(actor) ? "Water" : "Dry");
        }
        if (block != "Limit") text += "\n" + T(block ?? "Available");
        summary.text = text;
    }

    /// <summary>换图时禁用过期操作。</summary>
    public void ClearWorldBinding()
    {
        actor = null;
        identity = 0;
        summary.text = "";
        choose.interactable = grant.interactable = false;
    }
}
