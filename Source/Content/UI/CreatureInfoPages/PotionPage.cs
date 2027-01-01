using Cultiway.Content.ExternalPotions;
using Cultiway.Content.Systems.Render;
using Cultiway.UI;
using Cultiway.UI.Prefab;
using UnityEngine;
using UnityEngine.UI;

namespace Cultiway.Content.UI;

/// <summary>人物页直接查看灵性、消化、已得能力和下一瓶魔药的真实余量。</summary>
public sealed partial class PotionPage : MonoBehaviour, IWorldBoundCreatureInfoPage
{
    private Actor actor;
    private long identity;
    private Text summary;
    /// <summary>只在查看本人仪式时刷新，换人、读档和新增后代会使缓存失效。</summary>
    private Drinker familyOwner;
    /// <summary>下次统计在世人数的界面时刻。</summary>
    private float familyRefresh;
    /// <summary>上次统计时的出生进度。</summary>
    private int familyProgress;
    /// <summary>不包含仪式本人的在场与在册后代。</summary>
    private (int Living, int Eligible, int Married) familyCounts;
    private Button choose, grant, brew, deposit;
    /// <summary>当前页签与权柄交易的报价位置。</summary>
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
        var root = UiLayout.Create(page.transform, "Potions", false, 240, 200, 3);
        view.SetupReading(root.transform);
        var metrics = UiTheme.Current.Metrics;
        var row = UiLayout.Create(root.transform, "Supplies", true, 240, metrics.ControlMedium, metrics.SpacingMd);
        view.choose = UiElements.CreateButton(row.transform, "Path", "", 116, metrics.ControlMedium, view.Choose);
        view.deposit = UiElements.CreateIconTextButton(row.transform, "Deposit", PotionDropRenderSystem.Crystal,
            view.T("Deposit"), 112, metrics.ControlMedium, view.Store);
        row = UiLayout.Create(root.transform, "Medicine", true, 240, metrics.ControlMedium, metrics.SpacingMd);
        view.brew = UiElements.CreateIconTextButton(row.transform, "Brew", PotionDropRenderSystem.Flask,
            view.T("Brew"), 92, metrics.ControlMedium, view.Prepare);
        view.grant = UiElements.CreateButton(row.transform, "Grant", "", 136, metrics.ControlMedium, view.Give);
        view.SetupSociety(root.transform);
        view.SetupAuthority(root.transform);
    }

    /// <summary>同一人的刷新保留未确认的选择。</summary>
    public static void Show(CreatureInfoPage page, Actor actor)
    {
        var view = page.GetComponent<PotionPage>();
        if (view.identity != actor.id)
        {
            view.menu?.Clear();
            view.picked = null;
            view.selected = Pathway.Life;
            view.tab = view.offset = 0;
            view.resetScroll = true;
        }
        view.actor = actor;
        view.identity = actor.id;
        view.Refresh();
    }

    private bool Bound => actor?.data != null && !actor.isRekt() && actor.id == identity;

    private void Update()
    {
        if (actor != null && reading.gameObject.activeSelf && Time.unscaledTime >= refreshAt) Refresh();
    }

    private void Open(int page)
    {
        offset = 0;
        tab = page;
        resetScroll = true;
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
        if (!reading.gameObject.activeSelf) return;
        var p = PotionWorld.Get(actor);
        if (p != null) selected = p.Path;
        bool personal = tab == 0 && p?.Wild != true;
        choose.transform.parent.gameObject.SetActive(personal);
        grant.transform.parent.gameObject.SetActive(personal);
        authorityActions.SetActive(tab == 5);
        if (tab != 5) authorityTrade = default;
        societyActions.SetActive(tab == 4 && p?.Wild != true);
        societyGoods.SetActive(tab == 4);
        directory.SetActive(tab == 2);
        switch (tab)
        {
            case 1: summary.text = Skills(p); break;
            case 2: summary.text = Atlas(PotionWorld.Book); break;
            case 3: summary.text = p?.Wild == true ? T("WildRule") : Acting(p); break;
            case 4: ShowSociety(p); break;
            case 5: ShowAuthority(p); break;
            default: ShowPersonal(p); break;
        }
        int rows = personal ? 2 : (authorityActions.activeSelf || directory.activeSelf ? 1 :
            societyActions.activeSelf ? 2 : societyGoods.activeSelf ? 1 : 0);
        RefreshReading(p, rows);
    }

    private void ShowPersonal(Drinker p)
    {
        if (p?.Wild == true)
        {
            rite = false;
            shownItem = displayedBottle = null;
            ShowWild(p);
            return;
        }
        shownRank = (p?.Rank ?? 10) - 1;
        string block = PotionWorld.Block(actor, selected, shownRank);
        var book = PotionWorld.Book;
        long city = actor.city?.id ?? 0;
        rite = p != null && p.Rank <= 1;
        displayedBottle = rite ? null : book.Ready(actor.id, city, selected, shownRank);
        shownItem = rite ? null : book.Held(actor.id, selected, shownRank, true) ?? book.Held(actor.id, selected, shownRank, false);
        book.Packs.TryGetValue(actor.id, out var bag);
        if (picked != null && bag?.Contains(picked) != true) picked = null;
        shownItem = picked ?? shownItem ?? bag?.Find(i => i.Key % 10 != 0);
        int count = 0;
        if (bag != null) foreach (var item in bag) if (item.Key % 10 != 0) count++;
        choose.interactable = p == null || count > 0;
        UiElements.SetButtonLabel(choose, p == null ? T("ChoosePath") : string.Format(T("ChooseItem"), count));
        UiElements.SetButtonLabel(deposit, shownItem == null ? T("Deposit") : T("Deposit") + " #" + shownItem.Serial);
        deposit.interactable = shownItem != null && city > 0 && PotionWorld.Present(actor);
        brew.interactable = shownRank >= PotionLedger.Last && PotionWorld.CanBrew(actor, selected, shownRank);
        grant.interactable = block == null;
        string drug = shownRank < PotionLedger.Last ? "" : T(selected.ToString() + shownRank + ".Name");
        UiElements.SetButtonLabel(grant, shownRank < PotionLedger.Last ? T("Limit") :
            string.Format(T(displayedBottle == null ? "Grant" : "Drink"), shownRank, drug));
        string text = "";
        if (p == null) text = T("Start") + "\n" + T(selected + "9") + "  " + T(selected + "9.Help");
        else
        {
            string skill = selected.ToString() + p.Rank;
            if (p.Pillar) text += "  " + T(selected + ".Pillar");
            bool family = p.Active && p.Path == Pathway.Life && tab == 0;
            if (!p.Divine && !family) text += "\n" + string.Format(T("Role"), T(skill),
                p.Day == PotionWorld.Today(actor, p) ? p.Actions : 0, p.ActionGain);
            if (!family) text += "\n" + T(skill + ".Help");
            if (p.Reserve.Count > 0) text += "\n" + string.Format(T("Reserve"), string.Join("、", p.Reserve.ConvertAll(i => i.Key % 10)));
            if (rite)
            {
                Pathway target = p.Divine ? p.Partner : p.Path;
                int need = System.Math.Max(0, (p.Divine ? 1 : 2) - book.Available(identity, city, target, 1));
                int unique = book.Available(identity, city, target, 0);
                if (!p.Divine) text += "\n" + T(p.Path + ".Rite") + " " + p.DisplayProgress + "/" + p.Goal;
                if (family && book.Lines.TryGetValue(identity, out var line))
                {
                    if (familyOwner != p || familyProgress != p.Progress || Time.unscaledTime >= familyRefresh)
                    {
                        familyCounts = Autonomy.PopulationRegister.FamilyCounts(identity, line);
                        familyOwner = p;
                        familyProgress = p.Progress;
                        familyRefresh = Time.unscaledTime + 5;
                    }
                    int year = Core.WorldCalendar.Year(PotionWorld.TimeOf(actor));
                    text += "\n" + string.Format(T("LineCounts"), familyCounts.Living, familyCounts.Eligible,
                        familyCounts.Married) + "\n" + string.Format(T("LineBorn"), year,
                        p.BirthYear == year ? p.YearBirths : 0);
                }
                if (p.Active && p.Path == Pathway.Miracle) text += " · " + T("Seal");
                if (!p.Active && !p.Pillar) text += "\n" + T(target + "0") + " · " + string.Format(T("Needed"), need, unique);
                if (p.Digestion < 100) text += "\n" + T("Missing");
                grant.interactable = !p.Active && !p.Pillar && !p.Attuning && p.Digestion == 100 && need == 0 && unique == 1;
                UiElements.SetButtonLabel(grant, T(p.Pillar ? "Pillar" : p.Active ? "Active" : p.Divine ? "Merge" : "Ascend"));
            }
        }
        if (drug.Length > 0)
        {
            var (first, second) = PotionFormula.For(actor, selected, shownRank);
            int stock = PotionWorld.Book.Stock(actor.city?.id ?? 0, selected, shownRank);
            var held = book.Held(actor.id, selected, shownRank, false);
            string notes = text.Trim();
            text = "<b>" + string.Format(T("NextDose"), shownRank, drug) + "</b>\n" +
                string.Format(T("Stock"), drug, stock) + (held == null ? "" : "  " + T("OnHand") + held.Serial);
            if (displayedBottle != null) text += "\n" + T(displayedBottle == book.Held(identity, selected, shownRank, true)
                ? "Held" : "Shelf") + displayedBottle.Serial;
            else if (!book.HasMaterial(actor.id, city, selected, shownRank)) text += "\n" + T(shownRank < 7 ? "StockHigh" : selected + ".Source");
            text += "\n" + Supply(first) + "  " + Supply(second) + "  " +
                    T(PotionFormula.HasWater(actor) ? "Water" : "Dry") + "\n\n" + notes;
        }
        if (p?.Attuning == true || p is { BoundAuthority: true, Divine: false })
            text += "\n" + T("Authority") + " · " + T(p.Path + "0") + " " + p.AuthorityProgress + "%";
        if (shownItem != null)
        {
            var name = T(((Pathway)(shownItem.Key / 10)).ToString() + shownItem.Key % 10 + (shownItem.Key % 10 == 0 ? "" : ".Name"));
            text += "\n" + string.Format(T("Pack"), name, T(shownItem.Bottled ? "Bottle" : "Material"), shownItem.Serial);
        }
        if (!rite && block != "Limit") text = T(block ?? (displayedBottle == null ? "Available" : "DrinkHint")) + "\n" + text;
        summary.text = text.Trim();
    }

    /// <summary>完整列出已学能力，吞噬者按原件途径计数。</summary>
    private string Skills(Drinker p)
    {
        if (p == null) return T(selected + "9.Name") + " · " + T(selected + "9") + "\n" + T(selected + "9.Help");
        var text = new System.Text.StringBuilder();
        if (!p.Wild && p.First < 9) text.AppendLine(string.Format(T("First"), p.First));
        foreach (int code in p.Skills())
        {
            int rank = code % 10;
            var origin = (Pathway)(code / 10);
            string key = origin.ToString() + rank;
            if (text.Length > 0) text.AppendLine();
            text.Append("<b>").Append(rank == 0 && !p.Divine ? T("Authority") : rank + " " + T(key + ".Name"));
            if (p.Wild)
            {
                int count = 0;
                foreach (var item in p.Swallowed) if (item.Key == code) count++;
                text.Append(" ×").Append(count);
            }
            text.Append(" · ").Append(T(key)).Append("</b>  ").AppendLine(string.Format(T("CostSpirit"), PotionAbilities.Cost(p, rank)));
            text.AppendLine(T(key + ".Help"));
            text.Append(T(p.Mastery(rank) >= 100 ? "Mastered" : "AfterMastery"))
                .Append(' ').AppendLine(T(key + ".Extra"));
        }
        return text.ToString().TrimEnd();
    }

    private void ShowWild(Drinker p)
    {
        string path = T(p.Path.ToString());
        string state = p.AuthorityOnly
            ? string.Format(T("AwakenedAuthority"), path, T(p.Path + "0"), (int)p.Balance(PotionWorld.TimeOf(actor)), p.Capacity)
            : string.Format(T("Wild"), path, p.Rank, T(p.Path.ToString() + p.Rank + ".Name"),
                (int)p.Balance(PotionWorld.TimeOf(actor)), p.Capacity);
        summary.text = state + "\n" +
            string.Format(T("WildRisk"), p.Swallowed.Count, p.Foreign, PotionWorld.Book.Instability(identity, p) * 100) + "\n" +
            T(p.FrenzyUntil > PotionWorld.TimeOf(actor) ? "Frenzy" : "Calm") + "\n" + T("WildRule") + "\n" + T("WildBirth");
    }

    /// <summary>展示本阶扮演和最近一次结算，不触发选人、派工或模拟。</summary>
    private string Acting(Drinker p)
    {
        if (p == null) return T("ActFirst");
        if (p.Divine) return T("ActDivine");
        string key = p.Path.ToString() + p.Rank;
        var role = PotionActing.Role(p);
        int today = PotionWorld.Today(actor, p);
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
                    if (pair.Value.Exists(item => item.Key == key))
                    {
                        owner = pair.Key;
                        state = book.People.TryGetValue(owner, out var holder) && holder.Path == path &&
                            (holder.Attuning || holder.BoundAuthority) ? T("Authority") + " " + holder.AuthorityProgress + "%" : T("Holding");
                        break;
                    }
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
        menu?.Clear();
        picked = null;
        resetScroll = true;
        heading.text = leftText.text = rightText.text = "";
        familyOwner = null;
        actor = null;
        identity = 0;
        summary.text = "";
        shownItem = displayedBottle = null;
        displayedSociety = invitation = null;
        offered = blessing = null;
        exchange = default;
        authorityTrade = default;
        choose.interactable = grant.interactable = brew.interactable = deposit.interactable = false;
    }
}
