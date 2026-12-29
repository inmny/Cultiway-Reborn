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
    /// <summary>个人、已学招式、共享世界总览和本阶扮演。</summary>
    private int tab, offset;
    /// <summary>已锁定高阶身份的按钮只触发一次相应操作。</summary>
    private bool rite;
    /// <summary>按下时核对刚才看到的药瓶，避免其他人取走成品后改扣主材。</summary>
    private PotionItem displayedBottle;
    /// <summary>这一次交仓操作明确指定的随身实物。</summary>
    private PotionItem shownItem;
    private Pathway selected;
    private int shownRank;
    private float refreshAt;

    /// <summary>刷新时跟随当前人物，切换种族时不沿用上一人的译名。</summary>
    private string T(string key) => PotionNames.Text(actor, key);

    /// <summary>仅创建一次控件，切换人物时刷新绑定。</summary>
    public static void Setup(CreatureInfoPage page)
    {
        var view = page.gameObject.AddComponent<PotionPage>();
        var root = UiLayout.Create(page.transform, "Potions", false, 240, 200, UiTheme.Current.Metrics.SpacingMd);
        view.summary = UiElements.CreateText(root.transform, "Summary", "", 240, 100, 8, TextAnchor.UpperLeft);
        var metrics = UiTheme.Current.Metrics;
        var pages = UiLayout.Create(root.transform, "Tabs", true, 240, metrics.ControlMedium, metrics.SpacingMd);
        UiElements.CreateButton(pages.transform, "Personal", view.T("Personal"), 48, metrics.ControlMedium, () => view.Open(0));
        UiElements.CreateButton(pages.transform, "Acting", view.T("Acting"), 48, metrics.ControlMedium, () => view.Open(3));
        UiElements.CreateButton(pages.transform, "Skills", view.T("Skills"), 48, metrics.ControlMedium, () => view.Open(1));
        UiElements.CreateButton(pages.transform, "Atlas", view.T("Atlas"), 68, metrics.ControlMedium, () => view.Open(2));
        var row = UiLayout.Create(root.transform, "Supplies", true, 240, metrics.ControlMedium, metrics.SpacingMd);
        view.choose = UiElements.CreateButton(row.transform, "Path", "", 116, metrics.ControlMedium, view.Cycle);
        view.deposit = UiElements.CreateIconTextButton(row.transform, "Deposit", PotionDropRenderSystem.Crystal,
            view.T("Deposit"), 112, metrics.ControlMedium, view.Store);
        row = UiLayout.Create(root.transform, "Medicine", true, 240, metrics.ControlMedium, metrics.SpacingMd);
        view.brew = UiElements.CreateIconTextButton(row.transform, "Brew", PotionDropRenderSystem.Flask,
            view.T("Brew"), 92, metrics.ControlMedium, view.Prepare);
        view.grant = UiElements.CreateButton(row.transform, "Grant", "", 136, metrics.ControlMedium, view.Give);
    }

    /// <summary>同一人的刷新保留未确认的选择。</summary>
    public static void Show(CreatureInfoPage page, Actor actor)
    {
        var view = page.GetComponent<PotionPage>();
        if (view.identity != actor.id) { view.selected = Pathway.Life; view.tab = view.offset = 0; }
        view.actor = actor;
        view.identity = actor.id;
        view.Refresh();
    }

    private bool Bound => actor?.data != null && !actor.isRekt() && actor.id == identity;

    private void Update()
    {
        if (actor != null && Time.unscaledTime >= refreshAt) Refresh();
    }

    /// <summary>再次点能力可翻页。</summary>
    private void Open(int page)
    {
        offset = page == 1 && tab == 1 ? offset + 4 : 0;
        tab = page;
        Refresh();
    }

    private void Cycle()
    {
        if (tab == 1) offset += 4;
        else if (Bound && !PotionWorld.Has(actor)) selected = (Pathway)(((int)selected + 1) % 6);
        Refresh();
    }

    /// <summary>同时展示本人背包和本城仓库能够支付的总量。</summary>
    private string Supply(PotionSupply item) => string.Format(T("Supply"),
        AssetManager.resources.get(item.Resource).getTranslatedName(), item.Available(actor), item.Count);

    private void Give()
    {
        if (Bound && rite)
        {
            if (PotionWorld.Get(actor)?.Rank == shownRank + 1) PotionRites.Begin(actor);
        }
        else if (Bound && displayedBottle == PotionWorld.Book.Ready(actor.id, actor.city?.id ?? 0, selected, shownRank))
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
        bool wild = p?.Wild == true;
        grant.gameObject.SetActive(!wild);
        brew.gameObject.SetActive(!wild);
        deposit.gameObject.SetActive(!wild);
        if (wild)
        {
            rite = false;
            shownItem = displayedBottle = null;
            ShowWild(p);
            return;
        }
        if (p != null) selected = p.Path;
        shownRank = (p?.Rank ?? 10) - 1;
        string block = PotionWorld.Block(actor, selected, shownRank);
        string path = T(selected.ToString());
        choose.interactable = p == null || tab == 1;
        UiElements.SetButtonLabel(choose, path + "  " + T(p == null ? "Choose" : "Fixed"));
        var book = PotionWorld.Book;
        long city = actor.city?.id ?? 0;
        rite = p != null && p.Rank <= 1;
        displayedBottle = rite ? null : book.Ready(actor.id, city, selected, shownRank);
        shownItem = rite ? null : book.Held(actor.id, selected, shownRank, true) ?? book.Held(actor.id, selected, shownRank, false);
        if (shownItem == null && book.Packs.TryGetValue(actor.id, out var bag)) shownItem = bag[0];
        deposit.interactable = shownItem != null && city > 0 && PotionWorld.Present(actor);
        brew.interactable = shownRank >= PotionLedger.Last && PotionWorld.CanBrew(actor, selected, shownRank);
        grant.interactable = block == null;
        string drug = shownRank < PotionLedger.Last ? "" : T(selected.ToString() + shownRank + ".Name");
        UiElements.SetButtonLabel(grant, shownRank < PotionLedger.Last ? T("Limit") :
            string.Format(T(displayedBottle == null ? "Grant" : "Drink"), shownRank, drug));
        string text = p == null ? T("Start") : string.Format(T("State"), p.Rank,
            T(selected.ToString() + p.Rank + ".Name"), p.Digestion, (int)p.Balance(PotionWorld.Now), p.Capacity);
        if (p == null) text += "\n" + string.Format(T("Potential"), PotionAffinity.Strength(actor)) +
            "\n" + T(selected + "9") + "  " + T(selected + "9.Help");
        else
        {
            string skill = selected.ToString() + p.Rank;
            if (p.Pillar) text += "  " + T(selected + ".Pillar");
            if (!p.Divine) text += "\n" + string.Format(T("Role"), T(skill),
                p.Day == (int)Cultiway.Core.WorldCalendar.Today ? p.Actions : 0, p.ActionGain);
            text += "\n" + T(skill + ".Help");
            if (p.Reserve.Count > 0) text += "\n" + string.Format(T("Reserve"), string.Join("、", p.Reserve.ConvertAll(i => i.Key % 10)));
            if (rite)
            {
                Pathway target = p.Divine ? p.Partner : p.Path;
                int need = System.Math.Max(0, (p.Divine ? 1 : 2) - book.Available(identity, city, target, 1));
                int unique = book.Available(identity, city, target, 0);
                if (!p.Divine) text += "\n" + T(p.Path + ".Rite") + " " + p.Progress + "/" + p.Goal;
                if (p.Active && p.Path == Pathway.Miracle) text += " · " + T("Seal");
                if (!p.Active && !p.Pillar) text += "\n" + T(target + "0") + " · " + string.Format(T("Needed"), need, unique);
                if (p.Digestion < 100) text += "\n" + T("Missing");
                grant.interactable = !p.Active && !p.Pillar && p.Digestion == 100 && need == 0 && unique == 1;
                UiElements.SetButtonLabel(grant, T(p.Pillar ? "Pillar" : p.Active ? "Active" : p.Divine ? "Merge" : "Ascend"));
            }
        }
        if (drug.Length > 0)
        {
            var (first, second) = PotionFormula.For(actor, selected, shownRank);
            int stock = PotionWorld.Book.Stock(actor.city?.id ?? 0, selected, shownRank);
            text += "\n" + string.Format(T("Stock"), drug, stock);
            if (displayedBottle != null) text += "  " + T(displayedBottle == shownItem ? "Held" : "Shelf") + displayedBottle.Serial;
            else if (!book.HasMaterial(actor.id, city, selected, shownRank)) text += "\n" + T(shownRank < 7 ? "StockHigh" : selected + ".Source");
            text += "\n" + Supply(first) + "  " + Supply(second) + "  " +
                    T(PotionFormula.HasWater(actor) ? "Water" : "Dry");
        }
        if (shownItem != null)
        {
            var name = T(((Pathway)(shownItem.Key / 10)).ToString() + shownItem.Key % 10 + (shownItem.Key % 10 == 0 ? "" : ".Name"));
            text += "\n" + string.Format(T("Pack"), name, T(shownItem.Bottled ? "Bottle" : "Material"), shownItem.Serial);
        }
        if (!rite && block != "Limit") text += "\n" + T(block ?? (displayedBottle == null ? "Available" : "DrinkHint"));
        if (tab != 0)
        {
            grant.interactable = brew.interactable = deposit.interactable = false;
            choose.interactable = tab == 1;
            if (tab == 1)
            {
                int first = p?.First ?? 9, last = p?.Rank ?? 9;
                if (last + offset > first) offset = 0;
                UiElements.SetButtonLabel(choose, T("Cycle") + " " + (offset / 4 + 1) + "/" + ((first - last) / 4 + 1));
                text = p?.First < 9 ? string.Format(T("First"), first) : path;
                for (int r = last + offset; r <= first && r < last + offset + 4; r++)
                {
                    string key = selected.ToString() + r;
                    text += "\n" + r + " " + T(key + ".Name") + " · " + T(key) +
                            (p == null ? "" : "  (" + PotionAbilities.Cost(p, r) + ")") + "\n" + T(key + ".Help");
                }
            }
            else text = tab == 3 ? Acting(p) : Atlas(book);
        }
        summary.text = text;
    }

    /// <summary>吞噬者只展示真实入体份数及能力，不显示居民调制与晋升操作。</summary>
    private void ShowWild(Drinker p)
    {
        choose.interactable = tab == 1;
        string path = T(p.Path.ToString());
        UiElements.SetButtonLabel(choose, path);
        if (tab == 2) { summary.text = Atlas(PotionWorld.Book); return; }
        if (tab == 1)
        {
            var keys = new System.Collections.Generic.List<int>(p.Skills());
            if (offset >= keys.Count) offset = 0;
            UiElements.SetButtonLabel(choose, T("Cycle") + " " + (offset / 4 + 1) + "/" + ((keys.Count + 3) / 4));
            string text = T("Skills");
            for (int i = offset; i < keys.Count && i < offset + 4; i++)
            {
                int code = keys[i], rank = code % 10;
                var origin = (Pathway)(code / 10);
                string skill = origin.ToString() + rank;
                int amount = 0;
                foreach (var item in p.Swallowed) if (item.Key == code) amount++;
                text += "\n" + T(origin.ToString()) + " " + rank + " " + T(skill + ".Name") +
                    " ×" + amount +
                    " · " + T(skill) + "\n" + T(skill + ".Help");
            }
            summary.text = text;
            return;
        }
        summary.text = string.Format(T("Wild"), path, p.Rank, T(p.Path.ToString() + p.Rank + ".Name"),
            (int)p.Balance(PotionWorld.Now), p.Capacity) + "\n" +
            string.Format(T("WildRisk"), p.Swallowed.Count, p.Foreign, p.Risk * 100) + "\n" +
            T(p.FrenzyUntil > PotionWorld.Now ? "Frenzy" : "Calm") + "\n" + T("WildRule") + "\n" + T("WildBirth");
    }

    /// <summary>展示本阶扮演和最近一次结算，不触发选人、派工或模拟。</summary>
    private string Acting(Drinker p)
    {
        if (p == null) return T("ActFirst");
        if (p.Divine) return T("ActDivine");
        string key = p.Path.ToString() + p.Rank;
        var role = PotionActing.Role(p);
        int today = (int)Cultiway.Core.WorldCalendar.Today;
        string last = p.LastGain == 0 ? T("ActUnknown") :
            string.Format(T("ActLast"), T("Gain." + p.LastSource), p.LastGain);
        return string.Format(T("ActTitle"), T(key + ".Name"), p.Digestion, today == p.Day ? p.Actions : 0, Drinker.DailyLimit) +
               "\n" + string.Format(T("ActSkill"), T(key), p.ActionGain) + "\n" + T(key + ".Help") +
               "\n" + T(p.Path == Pathway.Chaos && p.Rank == 5 ? "Do.Gardener" : "Do." + role) +
               "\n" + string.Format(T("ActNatural"), p.NaturalDays, p.NaturalGain) +
               "\n" + last + "\n" + T("Act." + PotionActing.Status(actor, p));
    }

    /// <summary>总览只在打开时查看六件唯一性的归属，不按帧遍历全世界人口。</summary>
    private string Atlas(PotionLedger book)
    {
        string result = T("WorldTitle");
        for (int i = 0; i < 6; i++)
        {
            var path = (Pathway)i;
            int key = i * 10;
            book.Issued.TryGetValue(key + 1, out int count);
            string state = T(book.Issued.ContainsKey(key) ? "Unbound" : "Unseen");
            long owner = 0;
            foreach (var pair in book.People)
            {
                var p = pair.Value;
                if ((!p.Active && !p.Divine) || p.Path != path && !(p.Pillar && p.Partner == path)) continue;
                owner = pair.Key;
                // 道名与神权随当前页，具体神位称号随执掌者。
                state = p.Active ? T("Ritual") : PotionNames.Text(World.world.units.get(owner),
                    p.Pillar ? p.Path + ".Pillar" : p.Path + "0.Name");
                break;
            }
            if (owner == 0)
                foreach (var pair in book.Packs)
                    if (pair.Value.Exists(item => item.Key == key)) { owner = pair.Key; state = T("Holding"); break; }
            if (owner == 0 && book.Issued.ContainsKey(key))
            {
                foreach (var pair in book.Stores)
                    if (book.Stock(pair.Key, path, 0) > 0)
                    {
                        state += " " + (World.world.cities.get(pair.Key)?.data?.name ?? "#" + pair.Key);
                        break;
                    }
                foreach (var pair in book.Ground)
                    if ((uint)pair.Key < World.world.tiles_list.Length && pair.Value.Exists(item => item.Key == key))
                    {
                        var tile = World.world.tiles_list[pair.Key];
                        state += " (" + tile.x + ", " + tile.y + ")";
                        break;
                    }
            }
            result += "\n" + T(path.ToString()) + "  " + count + "/3  " + T(path + "0") + " · " + state;
            if (owner > 0) result += " " + (World.world.units.get(owner)?.data?.name ?? "#" + owner);
        }
        return result;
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
