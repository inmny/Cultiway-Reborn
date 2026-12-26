using Cultiway.Content.ExternalPotions;
using Cultiway.Content.Systems.Render;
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
    private Button choose, grant, brew, deposit;
    /// <summary>按下时核对刚才看到的药瓶，避免其他人取走成品后改扣主材。</summary>
    private PotionItem displayedBottle;
    /// <summary>这一次交仓操作明确指定的随身实物。</summary>
    private PotionItem shownItem;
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
        var metrics = UiTheme.Current.Metrics;
        var row = UiLayout.Create(root.transform, "Supplies", true, 240, metrics.ControlMedium, metrics.SpacingMd);
        view.choose = UiElements.CreateButton(row.transform, "Path", "", 116, metrics.ControlMedium, view.Cycle);
        view.deposit = UiElements.CreateIconTextButton(row.transform, "Deposit", PotionDropRenderSystem.Crystal,
            T("Deposit"), 112, metrics.ControlMedium, view.Store);
        row = UiLayout.Create(root.transform, "Medicine", true, 240, metrics.ControlMedium, metrics.SpacingMd);
        view.brew = UiElements.CreateIconTextButton(row.transform, "Brew", PotionDropRenderSystem.Flask,
            T("Brew"), 92, metrics.ControlMedium, view.Prepare);
        view.grant = UiElements.CreateButton(row.transform, "Grant", "", 136, metrics.ControlMedium, view.Give);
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
        if (Bound && displayedBottle == PotionWorld.Book.Ready(actor.id, actor.city?.id ?? 0, selected, shownRank))
            PotionWorld.Drink(actor, selected, shownRank, gift: true);
        Refresh();
    }

    /// <summary>只制药，不自动服下。</summary>
    private void Prepare()
    {
        if (Bound) PotionWorld.Brew(actor, selected, shownRank, keep: true);
        Refresh();
    }

    /// <summary>每次只交还当前展示的一件物品。</summary>
    private void Store()
    {
        if (Bound) PotionWorld.Deposit(actor, shownItem);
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
        var book = PotionWorld.Book;
        long city = actor.city?.id ?? 0;
        displayedBottle = book.Ready(actor.id, city, selected, shownRank);
        shownItem = book.Held(actor.id, selected, shownRank, true) ?? book.Held(actor.id, selected, shownRank, false);
        if (shownItem == null && book.Packs.TryGetValue(actor.id, out var bag)) shownItem = bag[0];
        deposit.interactable = shownItem != null && city > 0 && PotionWorld.Present(actor);
        brew.interactable = shownRank >= PotionLedger.Last && PotionWorld.CanBrew(actor, selected, shownRank);
        grant.interactable = block == null;
        string drug = shownRank < PotionLedger.Last ? "" : T(selected.ToString() + shownRank + ".Name");
        UiElements.SetButtonLabel(grant, shownRank < PotionLedger.Last ? T("Limit") :
            string.Format(T(displayedBottle == null ? "Grant" : "Drink"), shownRank, drug));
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
            if (displayedBottle != null) text += "  " + T(displayedBottle == shownItem ? "Held" : "Shelf") + displayedBottle.Serial;
            else if (!book.HasMaterial(actor.id, city, selected, shownRank)) text += "\n" + T(selected + ".Source");
            text += "\n" + Supply(first) + "  " + Supply(second) + "  " +
                    T(PotionFormula.HasWater(actor) ? "Water" : "Dry");
        }
        if (shownItem != null)
        {
            var name = T(((Pathway)(shownItem.Key / 10)).ToString() + shownItem.Key % 10 + ".Name");
            text += "\n" + string.Format(T("Pack"), name, T(shownItem.Bottled ? "Bottle" : "Material"), shownItem.Serial);
        }
        if (block != "Limit") text += "\n" + T(block ?? (displayedBottle == null ? "Available" : "DrinkHint"));
        summary.text = text;
    }

    /// <summary>换图时禁用过期操作。</summary>
    public void ClearWorldBinding()
    {
        actor = null;
        identity = 0;
        summary.text = "";
        shownItem = displayedBottle = null;
        choose.interactable = grant.interactable = brew.interactable = deposit.interactable = false;
    }
}
