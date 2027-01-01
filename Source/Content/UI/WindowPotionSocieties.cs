using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.ExternalPotions;
using Cultiway.Core;
using Cultiway.UI;
using NeoModLoader.api;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.Content.UI;

/// <summary>非凡组织名录。左侧选择密会和教会，右侧查看主持人、名册和实物。</summary>
public sealed class WindowPotionSocieties : AbstractWideWindow<WindowPotionSocieties>
{
    internal const string Id = "Cultiway.UI.PotionSocieties";
    private static long requested;
    private PotionLedger book;
    private PotionSociety current;
    private InputField search, filter;
    private Text stats, origin, empty, hint;
    private Tab leader, members, goods;
    private readonly Tab[] kinds = new Tab[3];
    private readonly Page list = new(), detail = new();
    private readonly List<PotionSociety> matches = new();
    private readonly List<long> people = new();
    private readonly List<(long Owner, PotionItem Item)> items = new();
    private int kind;
    private bool inventory;
    private float refreshAt;

    private static string T(string key) => PotionNames.Text(null, key);
    private static string Person(long id) => World.world.units.get(id)?.getName() ?? "#" + id;
    private static string Name(PotionSociety s) => s.Title;

    internal static void Open(long member = 0)
    {
        requested = member;
        ScrollWindow.showWindow(Id);
    }

    /// <summary>复用固定行，翻页只改文字和对应的编号。</summary>
    private sealed class Page
    {
        internal readonly Tab[] Rows = new Tab[6];
        internal int Start;
        private Tab previous, next;
        private Text page;

        internal void Setup(Transform host, float x, float y, float w, float step, Action<int> select, Action refresh)
        {
            for (int i = 0; i < Rows.Length; i++)
            {
                int slot = i;
                Rows[i] = new Tab(host, "Row" + i, x, y + step * i, w, step - 2, null, () => select(Start + slot));
            }
            previous = new Tab(host, "Prev", x, 279, 57, 23, null, () => { Start -= Rows.Length; refresh(); });
            next = new Tab(host, "Next", x + w - 57, 279, 57, 23, null, () => { Start += Rows.Length; refresh(); });
            previous.Text.text = T("PrevPage");
            next.Text.text = T("NextPage");
            page = Label(host, "Count", x + 57, 279, w - 114, 23, 10, Style.Jade, TextAnchor.MiddleCenter);
        }

        internal void Bind(int count, Func<int, string> title, int selected = -1)
        {
            int size = Rows.Length;
            Start = Mathf.Clamp(Start, 0, Math.Max(0, count - 1) / size * size);
            previous.Select(false, Start > 0);
            next.Select(false, Start + size < count);
            page.text = count == 0 ? "—" : (Start / size + 1) + " / " + ((count + size - 1) / size);
            for (int i = 0; i < size; i++)
            {
                int index = Start + i;
                var row = Rows[i];
                row.Button.gameObject.SetActive(index < count);
                if (index >= count) continue;
                row.Text.text = title(index);
                row.Select(index == selected);
            }
        }
    }

    protected override void Init()
    {
        UiMapSheet.Management(UiWindowContext.Bind(BackgroundTransform));
        var host = Block(BackgroundTransform, "Societies", 0, 0, 566, 322, Color.clear).rectTransform;
        string[] names = { "AllKinds", "Circle", "Church" };
        for (int i = 0; i < kinds.Length; i++)
        {
            int index = i;
            kinds[i] = new Tab(host, names[i], 20 + i * 65, 21, 63, 25, null,
                () => { kind = index; list.Start = 0; RefreshList(); });
            kinds[i].Text.text = T(names[i]);
        }
        search = FindBox("FindSociety", 20, 51, 193);
        search.onValueChanged.AddListener(_ => { list.Start = 0; RefreshList(); });
        list.Setup(host, 20, 79, 193, 33, SelectSociety, RefreshList);
        empty = Label(host, "Empty", 20, 110, 193, 30, 11, Style.Muted, TextAnchor.MiddleCenter);
        leader = new Tab(host, "Leader", 229, 20, 310, 26, null, () => Inspect(current?.Leader ?? 0));
        origin = Label(host, "Origin", 229, 47, 310, 18, 10, Style.Jade, TextAnchor.MiddleCenter);
        stats = Label(host, "Stats", 229, 65, 310, 18, 10, Style.Ivory, TextAnchor.MiddleCenter);
        Rule(host, 229, 84, 310);
        members = new Tab(host, "Members", 229, 89, 76, 24, null, () => ShowItems(false));
        members.Text.text = T("Roster");
        goods = new Tab(host, "Goods", 308, 89, 84, 24, null, () => ShowItems(true));
        filter = FindBox("FindDetails", 396, 90, 143);
        filter.onValueChanged.AddListener(_ => { detail.Start = 0; RefreshDetails(); });
        detail.Setup(host, 229, 119, 310, 26, SelectRow, RefreshDetails);
        hint = Label(host, "Hint", 229, 163, 310, 40, 11, Style.Muted, TextAnchor.MiddleCenter);

        InputField FindBox(string key, float x, float y, float width)
        {
            var field = UiSearchField.Create(host, key, "", T(key), width, 22).Input;
            StyleSearch(field);
            Place((RectTransform)field.transform, x, y, width, 22);
            return field;
        }
    }

    public override void OnNormalEnable()
    {
        book = PotionWorld.Book;
        current = book.SocietyOf(requested);
        requested = 0;
        inventory = false;
        kind = list.Start = detail.Start = 0;
        search.SetTextWithoutNotify("");
        filter.SetTextWithoutNotify("");
        RefreshList(true);
    }

    public override void OnNormalDisable()
    {
        book = null;
        current = null;
        matches.Clear();
        people.Clear();
        items.Clear();
    }

    private void LateUpdate()
    {
        if (book == null) return;
        if (book != PotionWorld.Book) { GetComponent<ScrollWindow>().clickHide(); return; }
        if (Time.unscaledTime >= refreshAt) RefreshList();
    }

    private static bool Contains(string value, string query) => value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
    private void RefreshList() => RefreshList(false);

    private void RefreshList(bool locate)
    {
        if (book == null || book != PotionWorld.Book) return;
        refreshAt = Time.unscaledTime + 1;
        for (int i = 0; i < kinds.Length; i++) kinds[i].Select(kind == i);
        string query = search.text.Trim();
        matches.Clear();
        foreach (var s in book.Societies.Values)
        {
            if (kind != 0 && s.Church != (kind == 2)) continue;
            if (query.Length == 0 || Contains(Name(s), query) || Contains(s.FounderName ?? "", query) ||
                Contains(s.CircleName ?? "", query) || s.Members.Keys.Any(id => Contains(Person(id), query)))
                matches.Add(s);
        }
        matches.Sort((a, b) => a.Founder.CompareTo(b.Founder));
        int index = matches.IndexOf(current);
        if (locate && index >= 0) list.Start = index / list.Rows.Length * list.Rows.Length;
        if (index < list.Start || index >= list.Start + list.Rows.Length)
        {
            index = matches.Count == 0 ? -1 : Math.Min(list.Start, matches.Count - 1);
            FocusSociety(index < 0 ? null : matches[index]);
        }
        list.Bind(matches.Count, i => Name(matches[i]) + "  (" + matches[i].Members.Count + ")", index);
        empty.text = matches.Count == 0 ? T(query.Length == 0 ? "NoSocieties" : "NoResults") : "";
        RefreshDetails();
    }

    private void SelectSociety(int index)
    {
        if (index < 0 || index >= matches.Count) return;
        FocusSociety(matches[index]);
        RefreshList();
    }

    private void FocusSociety(PotionSociety s)
    {
        current = s;
        inventory = false;
        detail.Start = 0;
        filter.SetTextWithoutNotify("");
    }

    private void ShowItems(bool show)
    {
        if (inventory == show) return;
        inventory = show;
        detail.Start = 0;
        filter.SetTextWithoutNotify("");
        RefreshDetails();
    }

    private void RefreshDetails()
    {
        if (book == null || book != PotionWorld.Book) return;
        var s = current;
        people.Clear();
        items.Clear();
        leader.Select(false, s != null);
        members.Select(!inventory && s != null, s != null);
        goods.Select(inventory && s != null, s != null);
        goods.Text.text = T(s?.Church == false ? "SpareGoods" : "Vault");
        filter.interactable = s != null;
        if (s == null)
        {
            leader.Text.text = T("Directory");
            origin.text = stats.text = "";
            hint.text = T("FoundHint");
            detail.Bind(0, null);
            return;
        }
        leader.Text.text = T("Role." + s.Role(s.Leader)) + " · " + Person(s.Leader);
        string city = World.world.cities.get(s.HomeCity)?.data?.name ?? "—";
        origin.text = Name(s) + "  ·  " + string.Format(T("Origin"), WorldCalendar.Year(s.Founded), city);
        stats.text = string.Format(T("Members"), s.Members.Count, s.Trades) +
            (s.Church ? string.Format(T("VaultTotals"), s.Anchors, s.Vault.Count) : "");
        string query = filter.text.Trim();
        if (inventory)
        {
            if (s.Church)
            {
                foreach (var item in s.Vault) Add(0, item);
            }
            else
            {
                foreach (long id in s.Members.Keys)
                    if (book.Packs.TryGetValue(id, out var bag))
                        foreach (var item in bag)
                            if (PotionSociety.Transferable(item)) Add(id, item);
            }
            items.Sort((a, b) => a.Item.Key != b.Item.Key ? a.Item.Key.CompareTo(b.Item.Key) : a.Item.Serial.CompareTo(b.Item.Serial));
            detail.Bind(items.Count, i => ItemRow(items[i].Owner, items[i].Item));
        }
        else
        {
            foreach (long id in s.Members.Keys)
                if (query.Length == 0 || Contains(MemberRow(id), query)) people.Add(id);
            people.Sort((a, b) =>
            {
                if (a == b) return 0;
                if (a == s.Leader || b == s.Leader) return a == s.Leader ? -1 : 1;
                int order = s.Members[b].CompareTo(s.Members[a]);
                return order == 0 ? a.CompareTo(b) : order;
            });
            detail.Bind(people.Count, i => MemberRow(people[i]));
        }
        hint.text = items.Count + people.Count > 0 ? "" :
            T(query.Length > 0 || !inventory ? "NoResults" : s.Church ? "EmptyVault" : "EmptyGoods");

        void Add(long owner, PotionItem item)
        {
            if (query.Length == 0 || Contains(ItemRow(owner, item), query)) items.Add((owner, item));
        }
    }

    private string MemberRow(long id)
    {
        string text = T("Role." + current.Role(id)) + " · " + Person(id);
        if (book.People.TryGetValue(id, out var p))
        {
            var actor = World.world.units.get(id);
            text += "   " + T(p.Path.ToString()) + " " + p.Rank + " " +
                PotionNames.Text(actor, p.Path.ToString() + p.Rank + ".Name");
        }
        return current.Church ? text + "   " + string.Format(T("CostPoints"), current.Members[id]) : text;
    }

    private static string ItemRow(long owner, PotionItem item)
    {
        string path = ((Pathway)(item.Key / 10)).ToString();
        int rank = item.Key % 10;
        string price = owner > 0 ? Person(owner) : rank == 1 ? T("Blessed") :
            string.Format(T("CostPoints"), PotionSociety.Price(item));
        return T(path) + " " + rank + " " + PotionNames.Text(owner > 0 ? World.world.units.get(owner) : null,
            path + rank + ".Name") + T(item.Bottled ? "Bottle" : "Material") + " #" + item.Serial + "   ·   " + price;
    }

    private void SelectRow(int index)
    {
        if (index < 0) return;
        if (!inventory && index < people.Count) Inspect(people[index]);
        if (inventory && index < items.Count) Inspect(items[index].Owner);
    }

    private void Inspect(long id)
    {
        if (id <= 0 || book == null || book != PotionWorld.Book || current == null || book.SocietyOf(id) != current) return;
        var unit = World.world.units.get(id);
        if (unit == null || unit.id != id || !unit.isAlive()) return;
        WindowNewCreatureInfo.ShowChapter(unit, nameof(PotionPage));
    }
}
